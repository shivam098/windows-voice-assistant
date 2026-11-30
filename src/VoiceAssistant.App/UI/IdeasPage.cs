using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VoiceAssistant.Board;
using WpfBrush = System.Windows.Media.Brush;

namespace VoiceAssistant.App.UI;

/// <summary>
/// The idea board: a column of sticky notes per list, side by side. Notes come from voice (“add to my ideas …”) or the
/// box at the top of each column. Click a note (or press Enter) to read and edit it in the side panel; tick it off, drag
/// it to reorder or to another list, search every list with Ctrl+F. Deleting can be undone.
/// </summary>
internal sealed partial class IdeasPage : UserControl
{
    // Space follows content: lists with notes share the width (never narrower than a readable note), empty lists take
    // a narrower column. When even the narrowest columns don't fit, the board scrolls sideways.
    private const double NotesMin = 216, NotesMax = 432, NotesWeight = 1;
    private const double EmptyMin = 184, EmptyMax = 264, EmptyWeight = 0.6;
    private const double ColumnInset = 6; // room for a column's outline (highlight, drop target)
    private const double ColumnGap = 4;
    private const int ClampLines = 5;
    private const int DoneClampLines = 2;

    private static readonly System.Windows.Media.FontFamily IconFont = new(Glyphs.Font);

    private readonly BoardStore _board;
    private readonly Func<DateTimeOffset> _now;
    private readonly Dictionary<BoardList, Column> _columns = [];
    private readonly Dictionary<string, NoteCard> _cards = [];
    private readonly StackPanel _row = new() { Orientation = System.Windows.Controls.Orientation.Horizontal };
    private readonly ScrollViewer _boardScroll;
    private readonly Grid _body = new();
    private readonly BoardInput _search;
    private readonly TextBlock _searchKeys;
    private readonly System.Windows.Controls.Button _clearSearch;
    private readonly System.Windows.Controls.CheckBox _showDone;
    private readonly System.Windows.Controls.Button _overdue;
    private readonly TextBlock _overdueText = new() { FontSize = Ramp.Control, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly System.Windows.Controls.Button _phrases;
    private readonly TextBlock _phrasesLabel;
    private readonly FrameworkElement _noMatches;
    private readonly TextBlock _noMatchesTitle = new() { FontSize = Ramp.Subtitle, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, Ramp.S12, 0, Ramp.S4) };
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(30) };

    // Where each note was last drawn, so only new or moved notes fade in (null before the first draw).
    private Dictionary<string, (BoardList List, bool Done)>? _drawn;
    private string _query = string.Empty;
    private string _timeState = string.Empty;
    private bool _menuOpen;

    public IdeasPage(BoardStore board, Func<DateTimeOffset>? clock = null)
    {
        _board = board;
        _now = clock ?? (() => DateTimeOffset.Now);
        Resources.MergedDictionaries.Add(BoardStyles.Create());
        Background = Theme.Background;

        var root = new Grid { Margin = new Thickness(Ramp.S24, Ramp.S24, Ramp.S24, Ramp.S16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());

        // Header: the title (with a jump to overdue reminders when there are any), search, show done, voice phrases.
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, Ramp.S16), LastChildFill = false };
        var title = Theme.Heading("Idea board");
        title.Margin = new Thickness(0, 0, Ramp.S12, 0);
        title.VerticalAlignment = VerticalAlignment.Center;
        var overdueContent = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        overdueContent.Children.Add(Icon(Glyphs.Warning, 12, Theme.Danger, new Thickness(0, 1, 6, 0)));
        overdueContent.Children.Add(_overdueText);
        _overdue = new System.Windows.Controls.Button
        {
            Style = Look("Board.Button"),
            Content = overdueContent,
            Foreground = Theme.Danger,
            Background = Theme.DangerSoft,
            Padding = new Thickness(Ramp.S8, Ramp.S4, 10, Ramp.S4),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            ToolTip = "Show the overdue reminders",
        };
        _overdue.Click += (_, _) => Highlight(BoardList.Reminders);
        var titleRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        titleRow.Children.Add(title);
        titleRow.Children.Add(_overdue);
        DockPanel.SetDock(titleRow, Dock.Left);
        header.Children.Add(titleRow);

        _searchKeys = new TextBlock { Text = "Ctrl+F", FontSize = Ramp.Caption, Foreground = Theme.Muted, Margin = new Thickness(0, 0, Ramp.S8, 0), VerticalAlignment = VerticalAlignment.Center };
        _clearSearch = IconButton(Glyphs.Close, "Clear search", 10, 26);
        _clearSearch.Click += (_, _) => ClearSearch(focusSearch: true);
        _search = new BoardInput { Style = Look("Board.Input"), Glyph = Glyphs.Search, Placeholder = "Search notes", Width = 240, Trailing = _searchKeys, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(_search, "Search notes");
        AutomationProperties.SetHelpText(_search, "Shows only the notes with these words, in every list. Ctrl+F comes here; Esc clears it.");
        _search.TextChanged += (_, _) => ApplySearch();
        _search.GotKeyboardFocus += (_, _) => UpdateSearchTrailing();
        _search.LostKeyboardFocus += (_, _) => UpdateSearchTrailing();
        _search.KeyDown += OnSearchKey;
        _search.PreviewKeyDown += OnSearchPreviewKey;
        _showDone = new System.Windows.Controls.CheckBox { Style = Look("Board.Check"), Content = "Show done", IsChecked = true, Margin = new Thickness(Ramp.S16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _showDone.Click += (_, _) => Refresh();
        _phrasesLabel = new TextBlock { Text = "Voice phrases", Margin = new Thickness(Ramp.S8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var phrasesContent = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        phrasesContent.Children.Add(Icon(Glyphs.Microphone, 14));
        phrasesContent.Children.Add(_phrasesLabel);
        _phrases = new System.Windows.Controls.Button { Style = Look("Board.Button"), Content = phrasesContent, Margin = new Thickness(Ramp.S8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "What to say to fill the board" };
        AutomationProperties.SetName(_phrases, "Voice phrases");
        _phrases.Click += (_, _) => TogglePhrases();
        var tools = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        tools.Children.Add(_search);
        tools.Children.Add(_showDone);
        tools.Children.Add(_phrases);
        DockPanel.SetDock(tools, Dock.Right);
        header.Children.Add(tools);
        root.Children.Add(header);

        // Body: the board (scrolls sideways when the columns don't fit), the side panel, the undo bar.
        _body.ColumnDefinitions.Add(new ColumnDefinition());
        _body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        foreach (var list in Enum.GetValues<BoardList>())
        {
            var column = BuildColumn(list);
            _columns[list] = column;
            _row.Children.Add(column.Root);
        }

        ((FrameworkElement)_row.Children[^1]).Margin = new Thickness(0);
        _boardScroll = new ScrollViewer
        {
            Content = _row,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Margin = new Thickness(-ColumnInset, -ColumnInset, -ColumnInset, 0),
        };
        _boardScroll.SizeChanged += (_, _) => LayoutColumns();
        _boardScroll.PreviewMouseWheel += OnBoardWheel;
        _body.Children.Add(_boardScroll);
        _noMatches = BuildNoMatches();
        _body.Children.Add(_noMatches);
        BuildPane();
        Grid.SetColumn(_pane, 1);
        _body.Children.Add(_pane);
        var bars = BuildBars();
        Grid.SetColumnSpan(bars, 2);
        _body.Children.Add(bars);
        Grid.SetRow(_body, 1);
        root.Children.Add(_body);
        Content = root;

        AllowDrop = true;
        // Tunnelling, so a column's add box (which refuses card drags) can't swallow them.
        PreviewDragOver += OnDragOver;
        PreviewDrop += OnDrop;
        PreviewKeyDown += OnPageKey;
        SizeChanged += (_, _) => Adapt();
        _board.Changed += () => Dispatcher.BeginInvoke(Refresh);
        _clock.Tick += (_, _) => RefreshIfTimeMoved();
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true)
            {
                RefreshIfTimeMoved();
                _clock.Start();
            }
            else
            {
                // Another page (or the tray): keep what was typed in the panel.
                _clock.Stop();
                SaveEditor();
            }
        };
        Refresh();
    }

    /// <summary>Scrolls to and briefly highlights a list (“show my reminders”): its outline glows, then fades back.</summary>
    public void Highlight(BoardList list)
    {
        if (_query.Length > 0)
        {
            ClearSearch(focusSearch: false);
        }

        var column = _columns[list];
        column.Scroll.ScrollToTop();
        column.Root.BringIntoView();
        var accent = ((SolidColorBrush)Theme.Accent).Color;
        var glow = Motion.Live(accent);
        column.Root.BorderBrush = glow;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Motion.ToColor(glow, System.Windows.Media.Color.FromArgb(0, accent.R, accent.G, accent.B), 900);
        };
        timer.Start();
    }

    /// <summary>Puts the cursor in the search box (Ctrl+F).</summary>
    public void FocusSearch()
    {
        _search.Focus();
        _search.SelectAll();
    }

    private Column BuildColumn(BoardList list)
    {
        var grid = new Grid();
        for (var r = 0; r < 3; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        grid.RowDefinitions.Add(new RowDefinition());

        // Title: the list's colour, its name and how many open notes it has.
        var title = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(2, 0, 2, Ramp.S8) };
        title.Children.Add(Swatch(list, 12));
        title.Children.Add(new TextBlock { Text = Theme.ListName(list), FontSize = Ramp.Subtitle, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center });
        var count = new TextBlock { FontSize = Ramp.Caption, Foreground = Theme.Muted, Margin = new Thickness(Ramp.S8, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(count);
        grid.Children.Add(title);

        var add = new BoardInput { Style = Look("Board.Input"), Glyph = Glyphs.Add, Placeholder = AddPlaceholder(list) };
        AutomationProperties.SetName(add, "Add to " + Theme.ListName(list));
        AutomationProperties.SetHelpText(add, list == BoardList.Reminders ? "Type a reminder with a time, like call mom tomorrow 5 pm, and press Enter." : "Type a note and press Enter.");
        add.KeyDown += (_, e) => OnAddKey(list, add, e);
        Grid.SetRow(add, 1);
        grid.Children.Add(add);

        TextBlock? preview = null;
        if (list == BoardList.Reminders)
        {
            // What the reminder being typed will do: when it pops up, or that it has no time yet.
            preview = new TextBlock { FontSize = Ramp.Caption, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 2, 0), Visibility = Visibility.Collapsed };
            AutomationProperties.SetLiveSetting(preview, AutomationLiveSetting.Polite);
            add.TextChanged += (_, _) => UpdateAddPreview(add, preview);
            add.GotKeyboardFocus += (_, _) => UpdateAddPreview(add, preview);
            add.LostKeyboardFocus += (_, _) => UpdateAddPreview(add, preview);
            Grid.SetRow(preview, 2);
            grid.Children.Add(preview);
        }

        var notes = new NoteList(Theme.ListName(list)) { Margin = new Thickness(0, Ramp.S12, 0, 0) };
        KeyboardNavigation.SetTabNavigation(notes, KeyboardNavigationMode.Once);
        KeyboardNavigation.SetDirectionalNavigation(notes, KeyboardNavigationMode.None);
        var scroll = new ScrollViewer { Content = notes, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        Motion.SmoothScroll(scroll);
        Grid.SetRow(scroll, 3);
        grid.Children.Add(scroll);

        var root = new Border
        {
            Child = grid,
            Width = NotesMin,
            Background = System.Windows.Media.Brushes.Transparent,
            BorderBrush = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(ColumnInset - 2),
            Margin = new Thickness(0, 0, ColumnGap, 0),
        };
        return new Column(list, root, notes, scroll, count, add, preview);
    }

    private static string AddPlaceholder(BoardList list) => list switch
    {
        BoardList.Ideas => "Add an idea",
        BoardList.Brainstorm => "Add a thought",
        BoardList.Todo => "Add a to-do",
        _ => "Add a reminder",
    };

    private void OnAddKey(BoardList list, BoardInput add, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape && add.Text.Length > 0)
        {
            add.Clear();
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Enter || add.Text.Trim().Length == 0)
        {
            return;
        }

        e.Handled = true;
        var text = add.Text.Trim();
        DateTimeOffset? due = null;
        if (list == BoardList.Reminders)
        {
            (text, due) = ReminderTime.Parse(text, _now());
        }

        if (text.Length > 0)
        {
            if (_query.Length > 0)
            {
                ClearSearch(focusSearch: false); // or the new note could be filtered out of sight
            }

            _board.Add(list, text, due);
        }

        add.Clear();
    }

    private void UpdateAddPreview(BoardInput add, TextBlock preview)
    {
        var text = add.Text.Trim();
        if (text.Length == 0)
        {
            preview.Text = "Include a time: “at 5 pm”, “tomorrow”, “in 2 hours”.";
            preview.Foreground = Theme.Muted;
            preview.Visibility = add.IsKeyboardFocused ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        var now = _now();
        var (_, due) = ReminderTime.Parse(text, now);
        (preview.Text, preview.Foreground) = due switch
        {
            null => ("No time yet, so it won't pop up.", Theme.Warning),
            { } passed when passed <= now => (PassedHint, Theme.Danger),
            { } d => ("Pops up " + LowerFirst(DueLabel(d, now)) + ".", Theme.Muted),
        };
        preview.Visibility = Visibility.Visible;
    }

    /// <summary>A time typed for a reminder that has already gone (“today 9 am” in the afternoon).</summary>
    private const string PassedHint = "That time has passed, so it would pop up right away.";

    /// <summary>Lays the columns out: lists with notes share the width, empty ones are narrower; too narrow scrolls.</summary>
    private void LayoutColumns()
    {
        var space = _boardScroll.ActualWidth;
        if (space <= 0)
        {
            return;
        }

        var lists = Enum.GetValues<BoardList>();
        var spec = lists.Select(l => _columns[l].HasNotes ? (NotesMin, NotesMax, NotesWeight) : (EmptyMin, EmptyMax, EmptyWeight)).ToArray();
        var widths = ColumnWidths(space - (ColumnGap * (lists.Length - 1)), spec);
        for (var k = 0; k < lists.Length; k++)
        {
            _columns[lists[k]].Root.Width = Math.Floor(widths[k]);
        }
    }

    /// <summary>
    /// Shares <paramref name="space"/> by weight, keeping each column within its minimum and maximum (a column held at
    /// a limit gives up its share to the others). If even the minimums don't fit, every column gets its minimum.
    /// </summary>
    internal static double[] ColumnWidths(double space, (double Min, double Max, double Weight)[] spec)
    {
        var widths = new double?[spec.Length];
        while (true)
        {
            var free = Enumerable.Range(0, spec.Length).Where(k => widths[k] is null).ToList();
            if (free.Count == 0)
            {
                break;
            }

            var left = space - widths.Sum(w => w ?? 0);
            var weight = free.Sum(k => spec[k].Weight);
            var under = free.Where(k => left * spec[k].Weight / weight < spec[k].Min).ToList();
            if (under.Count > 0)
            {
                under.ForEach(k => widths[k] = spec[k].Min);
                continue;
            }

            var over = free.Where(k => left * spec[k].Weight / weight > spec[k].Max).ToList();
            if (over.Count > 0)
            {
                over.ForEach(k => widths[k] = spec[k].Max);
                continue;
            }

            free.ForEach(k => widths[k] = left * spec[k].Weight / weight);
        }

        return widths.Select(w => w ?? 0).ToArray();
    }

    /// <summary>Narrow windows: a shorter search box and an icon-only phrases button, and a narrower panel.</summary>
    private void Adapt()
    {
        var narrow = ActualWidth < 820;
        _search.Width = narrow ? 184 : 240;
        _phrasesLabel.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        _pane.Width = Math.Clamp(Math.Round(ActualWidth * 0.42), 320, 420);
    }

    private void OnBoardWheel(object sender, MouseWheelEventArgs e)
    {
        // Shift + wheel scrolls the board sideways (when the columns don't fit).
        if (Keyboard.Modifiers != ModifierKeys.Shift || _boardScroll.ScrollableWidth <= 0)
        {
            return;
        }

        _boardScroll.ScrollToHorizontalOffset(_boardScroll.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void Refresh()
    {
        // Mid-drag the dragged card must stay where it is, and a click's card must still be there when the button
        // comes up; the drag's or click's end redraws.
        if (_dragging || _pressAt is not null)
        {
            _refreshPending = true;
            return;
        }

        var focused = FocusedNote();
        var items = _board.Items;
        var now = _now();
        var words = Words(_query);
        _cards.Clear();
        var shownAny = false;
        foreach (var (list, column) in _columns)
        {
            var inList = items.Where(i => i.List == list).ToList();
            var open = BoardStore.Arrange(inList.Where(i => !i.Done), list).Where(i => Matches(i, words)).ToList();
            // Search looks at done notes too, even when they are hidden.
            var done = _showDone.IsChecked == true || words.Length > 0
                ? inList.Where(i => i.Done && Matches(i, words)).OrderByDescending(i => i.Created).ToList()
                : [];
            column.Notes.Children.Clear();
            if (list == BoardList.Reminders)
            {
                foreach (var group in open.GroupBy(i => ReminderGroup(i, now)))
                {
                    column.Notes.Children.Add(GroupLabel(ReminderGroupNames[group.Key], group.Key == 0 ? Theme.Danger : Theme.Muted, column.Notes.Children.Count == 0));
                    foreach (var item in group)
                    {
                        Place(column, item, now);
                    }
                }
            }
            else
            {
                foreach (var item in open)
                {
                    Place(column, item, now);
                }
            }

            if (done.Count > 0)
            {
                column.Notes.Children.Add(DoneHeader(list, canClear: words.Length == 0, first: column.Notes.Children.Count == 0));
                foreach (var item in done)
                {
                    Place(column, item, now);
                }
            }

            column.HasNotes = open.Count + done.Count > 0;
            if (!column.HasNotes)
            {
                column.Notes.Children.Add(words.Length > 0 ? NoMatchHint() : EmptyHint(list));
            }

            var openCount = inList.Count(i => !i.Done);
            column.Count.Text = openCount == 0 ? string.Empty : openCount.ToString(CultureInfo.CurrentCulture);
            shownAny |= column.HasNotes;
        }

        var nothing = words.Length > 0 && !shownAny;
        _noMatchesTitle.Text = $"No notes match “{_query}”.";
        _noMatches.Visibility = nothing ? Visibility.Visible : Visibility.Collapsed;
        _boardScroll.Visibility = nothing ? Visibility.Collapsed : Visibility.Visible;

        _drawn = items.ToDictionary(i => i.Id, i => (i.List, i.Done));
        UpdateOverdue(items, now);
        _timeState = TimeState(items, now);
        LayoutColumns();
        SyncPane(items);
        RestoreFocus(focused);
    }

    private void Place(Column column, BoardItem item, DateTimeOffset now)
    {
        var card = Card(item, now);
        column.Notes.Children.Add(card);
        if (_drawn is not null && (!_drawn.TryGetValue(item.Id, out var was) || was != (item.List, item.Done)))
        {
            Motion.FadeIn(card, 260, rise: 6);
        }
    }

    private static readonly string[] ReminderGroupNames = ["Overdue", "Today", "Later", "No time"];

    /// <summary>0 overdue, 1 later today, 2 after today, 3 no time (the order <see cref="BoardStore.Arrange"/> gives).</summary>
    internal static int ReminderGroup(BoardItem item, DateTimeOffset now) =>
        item.Due is not { } due ? 3 : due <= now ? 0 : due.Date == now.Date ? 1 : 2;

    private static TextBlock GroupLabel(string text, WpfBrush brush, bool first) => new()
    {
        Text = text,
        FontSize = Ramp.Caption,
        FontWeight = FontWeights.SemiBold,
        Foreground = brush,
        Margin = new Thickness(2, first ? 0 : Ramp.S12, 0, 6),
    };

    private FrameworkElement DoneHeader(BoardList list, bool canClear, bool first)
    {
        var header = new DockPanel { Margin = new Thickness(2, first ? 0 : Ramp.S12, 0, 6), LastChildFill = false };
        var label = GroupLabel("Done", Theme.Muted, first: true);
        label.Margin = new Thickness(0);
        label.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(label);
        if (canClear)
        {
            var clear = new System.Windows.Controls.Button { Style = Look("Board.Link"), Content = "Clear", FontSize = Ramp.Caption, Margin = new Thickness(0, -3, -2, -3), ToolTip = "Delete the ticked-off notes in this list (you can undo it)" };
            AutomationProperties.SetName(clear, $"Clear done notes in {Theme.ListName(list)}");
            clear.Click += (_, _) => ClearDone(list, keyboard: clear.IsKeyboardFocused);
            DockPanel.SetDock(clear, Dock.Right);
            header.Children.Add(clear);
        }

        return header;
    }

    /// <summary>An empty list says what to say to fill it (and works as a place to drop a note).</summary>
    private static FrameworkElement EmptyHint(BoardList list)
    {
        var (title, lead, phrase, tail) = list switch
        {
            BoardList.Ideas => ("Nothing here yet.", "Tap Ctrl+Win, say", "“Add to my ideas, a voice game for kids”", "and tap Ctrl+Win again."),
            BoardList.Brainstorm => ("Nothing here yet.", "Tap Ctrl+Win, say", "“Save to my brainstorm board: pricing ideas”", "and tap Ctrl+Win again."),
            BoardList.Todo => ("Nothing here yet.", "Tap Ctrl+Win, say", "“Add renew passport to my to-do list”", "and tap Ctrl+Win again."),
            _ => ("No reminders yet.", "Say", "“Hey Jarvis, remind me to call mom tomorrow at 5 pm”", "and it pops up then."),
        };
        var text = new StackPanel { Margin = new Thickness(14, Ramp.S12, 14, 14) };
        text.Children.Add(new TextBlock { Text = title, FontSize = Ramp.Body, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text });
        var leadRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, Ramp.S8, 0, 0) };
        leadRow.Children.Add(Icon(Glyphs.Microphone, 12, Theme.Muted, new Thickness(0, 1, 6, 0)));
        leadRow.Children.Add(new TextBlock { Text = lead, FontSize = Ramp.Caption, Foreground = Theme.Muted });
        text.Children.Add(leadRow);
        text.Children.Add(new TextBlock { Text = phrase, FontSize = Ramp.Control, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, Ramp.S4, 0, 0) });
        text.Children.Add(new TextBlock { Text = tail, FontSize = Ramp.Caption, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, Ramp.S4, 0, 0) });
        var outline = new System.Windows.Shapes.Rectangle
        {
            RadiusX = 8,
            RadiusY = 8,
            Stroke = Theme.ListInk[list],
            Opacity = 0.45,
            StrokeThickness = 1.2,
            StrokeDashArray = [4, 3],
            IsHitTestVisible = false,
        };
        var hint = new Grid();
        hint.Children.Add(outline);
        hint.Children.Add(text);
        return hint;
    }

    private static TextBlock NoMatchHint() => new() { Text = "No matches", FontSize = Ramp.Caption, Foreground = Theme.Muted, Margin = new Thickness(2, 0, 0, 0) };

    private FrameworkElement BuildNoMatches()
    {
        var stack = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(Ramp.S24, 72, Ramp.S24, 0), MaxWidth = 380, Visibility = Visibility.Collapsed };
        var icon = Icon(Glyphs.Search, 28, Theme.Muted);
        icon.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
        stack.Children.Add(icon);
        stack.Children.Add(_noMatchesTitle);
        stack.Children.Add(new TextBlock { Text = "Search looks at every list, done notes too. Try fewer words.", FontSize = Ramp.Control, Foreground = Theme.Muted, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
        var clear = new System.Windows.Controls.Button { Style = Look("Board.Outline"), Content = "Clear search", HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0, Ramp.S16, 0, 0) };
        clear.Click += (_, _) => ClearSearch(focusSearch: true);
        stack.Children.Add(clear);
        AutomationProperties.SetLiveSetting(_noMatchesTitle, AutomationLiveSetting.Polite);
        return stack;
    }

    // ---- search ----

    private void ApplySearch()
    {
        UpdateSearchTrailing();
        var query = _search.Text.Trim();
        if (query == _query)
        {
            return;
        }

        _query = query;
        foreach (var column in _columns.Values)
        {
            column.Scroll.ScrollToTop();
        }

        Refresh();
        if (_noMatches.IsVisible || _query.Length > 0)
        {
            var peer = UIElementAutomationPeer.FromElement(_noMatchesTitle) ?? UIElementAutomationPeer.CreatePeerForElement(_noMatchesTitle);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    private void ClearSearch(bool focusSearch)
    {
        _search.Clear();
        if (focusSearch)
        {
            _search.Focus();
        }
    }

    private void UpdateSearchTrailing() =>
        _search.Trailing = _search.Text.Length > 0 ? _clearSearch : _search.IsKeyboardFocused ? null : _searchKeys;

    private void OnSearchKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _search.Text.Length > 0)
        {
            ClearSearch(focusSearch: true);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = FocusFirstResult();
        }
    }

    /// <summary>Down from the search box goes into the results (the text box would take the key itself).</summary>
    private void OnSearchPreviewKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            e.Handled = FocusFirstResult();
        }
    }

    private bool FocusFirstResult()
    {
        if (_columns.Values.SelectMany(c => c.Cards).FirstOrDefault() is not { } first)
        {
            return false;
        }

        FocusCard(first);
        return true;
    }

    internal static string[] Words(string query) => query.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Every word of the search appears in the note (any order, any case).</summary>
    internal static bool Matches(BoardItem item, string[] words) =>
        words.All(w => item.Text.Contains(w, StringComparison.OrdinalIgnoreCase));

    // ---- keyboard ----

    private void OnPageKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (ctrl && e.Key == Key.F)
        {
            FocusSearch();
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.Z && !_pending.IsEmpty && !IsInside<TextBoxBase>(e.OriginalSource))
        {
            if (!e.IsRepeat)
            {
                Undo();
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // A text box with something typed in it clears itself first.
            if (e.OriginalSource is System.Windows.Controls.TextBox { Text.Length: > 0 } box && box != _editor)
            {
                return;
            }

            if (_pane.Visibility == Visibility.Visible)
            {
                ClosePane();
                e.Handled = true;
            }
            else if (_query.Length > 0)
            {
                ClearSearch(focusSearch: false);
                e.Handled = true;
            }
        }
    }

    private void OnCardKey(NoteCard card, System.Windows.Input.KeyEventArgs e)
    {
        if (e.OriginalSource != card)
        {
            return;
        }

        var item = card.Item;
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;

        // A key held down repeats. Each delete or tick moves the focus on to the next note, so a held Delete or Space
        // would run down the whole list: only the first press counts (moving with the arrows may repeat).
        if (e.IsRepeat && (e.Key is Key.Delete or Key.Space or Key.Enter || (ctrl && e.Key == Key.C)))
        {
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                OpenNote(item.Id, focusEditor: true);
                break;
            case Key.Space:
                _board.SetDone(item.Id, !item.Done);
                break;
            case Key.Delete:
                Delete(item);
                break;
            case Key.C when ctrl:
                Copy(item);
                break;
            case Key.Up when ctrl:
                Nudge(item, -1);
                break;
            case Key.Down when ctrl:
                Nudge(item, +1);
                break;
            case Key.Up or Key.Down or Key.Home or Key.End:
                FocusWithin(card, e.Key);
                break;
            case Key.Left or Key.Right:
                FocusAcross(card, e.Key == Key.Right);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void FocusWithin(NoteCard card, Key key)
    {
        var cards = _columns[card.Item.List].Cards.ToList();
        var at = cards.IndexOf(card);
        var to = key switch
        {
            Key.Up => at - 1,
            Key.Down => at + 1,
            Key.Home => 0,
            _ => cards.Count - 1,
        };
        if (to >= 0 && to < cards.Count)
        {
            FocusCard(cards[to]);
        }
    }

    private void FocusAcross(NoteCard card, bool right)
    {
        var lists = Enum.GetValues<BoardList>().ToList();
        var at = _columns[card.Item.List].Cards.ToList().IndexOf(card);
        for (var k = lists.IndexOf(card.Item.List) + (right ? 1 : -1); k >= 0 && k < lists.Count; k += right ? 1 : -1)
        {
            var cards = _columns[lists[k]].Cards.ToList();
            if (cards.Count > 0)
            {
                FocusCard(cards[Math.Min(at, cards.Count - 1)]);
                return;
            }
        }
    }

    private static void FocusCard(NoteCard card)
    {
        card.Focus();
        card.BringIntoView();
    }

    /// <summary>The note that has keyboard focus (and where it was), so a redraw can give focus back.</summary>
    private (string Id, BoardList List, int Index, bool Done)? FocusedNote()
    {
        for (var node = Keyboard.FocusedElement as DependencyObject; node is not null; node = node is Visual ? VisualTreeHelper.GetParent(node) : null)
        {
            if (node is NoteCard card && _cards.TryGetValue(card.Item.Id, out var shown) && shown == card)
            {
                return (card.Item.Id, card.Item.List, _columns[card.Item.List].Cards.ToList().IndexOf(card), card.Item.Done);
            }
        }

        return null;
    }

    private void RestoreFocus((string Id, BoardList List, int Index, bool Done)? was)
    {
        if (was is not { } f)
        {
            return;
        }

        // The same note if it's still shown in the same state (it may have moved list or place). A note just ticked
        // off (or deleted) leaves focus where it was, on the next note, so you can work down a list with the keys.
        var cards = _columns[f.List].Cards.ToList();
        UIElement target = _cards.TryGetValue(f.Id, out var same) && same.Item.Done == f.Done ? same
            : cards.Count > 0 ? cards[Math.Clamp(f.Index, 0, cards.Count - 1)]
            : _columns[f.List].Add;

        // A redraw of a note that didn't move (a time ticking over, a change elsewhere) mustn't scroll the list or the
        // board back to it: focusing brings it into view, so the scroll positions are put back afterwards.
        var stayed = target == same && same.Item.List == f.List && cards.IndexOf(same) == f.Index;
        var scroll = _columns[f.List].Scroll;
        var (down, across) = (scroll.VerticalOffset, _boardScroll.HorizontalOffset);
        if (!target.Focus())
        {
            Dispatcher.BeginInvoke(() => target.Focus(), DispatcherPriority.Input);
        }

        if (stayed)
        {
            Dispatcher.BeginInvoke(
                () =>
                {
                    scroll.ScrollToVerticalOffset(down);
                    _boardScroll.ScrollToHorizontalOffset(across);
                },
                DispatcherPriority.Loaded);
        }
        else
        {
            (target as FrameworkElement)?.BringIntoView();
        }
    }

    // ---- time ----

    private void UpdateOverdue(IReadOnlyList<BoardItem> items, DateTimeOffset now)
    {
        var count = items.Count(i => i.List == BoardList.Reminders && !i.Done && i.Due is { } due && due <= now);
        _overdue.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _overdueText.Text = count.ToString(CultureInfo.CurrentCulture) + " overdue";
        AutomationProperties.SetName(_overdue, count == 1 ? "1 reminder is overdue. Show it." : $"{count} reminders are overdue. Show them.");
    }

    /// <summary>What the clock changes on the board: which reminders are overdue, minutes left on soon ones, the day.</summary>
    private static string TimeState(IReadOnlyList<BoardItem> items, DateTimeOffset now) =>
        now.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + string.Concat(items
            .Where(i => i.Due is not null && !i.Done)
            .Select(i => i.Due!.Value - now)
            .Select(left => left <= TimeSpan.Zero ? "o" : left < TimeSpan.FromHours(1) ? ((int)left.TotalMinutes).ToString(CultureInfo.InvariantCulture) + "," : "l"));

    private void RefreshIfTimeMoved()
    {
        if (_dragging || _pressAt is not null || _menuOpen)
        {
            return;
        }

        if (TimeState(_board.Items, _now()) != _timeState)
        {
            Refresh();
        }
    }

    /// <summary>A reminder's time, as on its card: “In 20 min”, “Today 5:00 PM”, “Yesterday 6:00 PM”, “Wed 2 Dec 1:00 PM”.</summary>
    internal static string DueLabel(DateTimeOffset due, DateTimeOffset now)
    {
        if ((due.Date - now.Date).Days == -1)
        {
            return "Yesterday " + due.ToString("h:mm tt", CultureInfo.InvariantCulture);
        }

        var text = VoiceAssistant.Core.InteractionController.DescribeDue(due, now);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    private static string LowerFirst(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    // ---- small helpers ----

    private Style Look(string key) => (Style)FindResource(key);

    private static TextBlock Icon(string glyph, double size, WpfBrush? brush = null, Thickness? margin = null) => new()
    {
        Text = glyph,
        FontFamily = IconFont,
        FontSize = size,
        Foreground = brush ?? Theme.Text,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = margin ?? new Thickness(0),
    };

    /// <summary>A list's colour key: a dot in a deeper shade of the list's colour.</summary>
    private static Border Swatch(BoardList list, double size) => new()
    {
        Width = size,
        Height = size,
        CornerRadius = new CornerRadius(size / 2),
        Background = Theme.ListEdges[list],
        Margin = new Thickness(0, 0, Ramp.S8, 0),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private System.Windows.Controls.Button IconButton(string glyph, string name, double glyphSize = 14, double size = 30)
    {
        var button = new System.Windows.Controls.Button { Style = Look("Board.Icon"), Content = glyph, FontSize = glyphSize, Width = size, Height = size, ToolTip = name };
        AutomationProperties.SetName(button, name);
        return button;
    }

    private static bool IsInside<T>(object source)
        where T : DependencyObject
    {
        for (var node = source as DependencyObject; node is not null; node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
        {
            if (node is T)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>One list's column: title, add box and notes.</summary>
    private sealed class Column(BoardList list, Border root, NoteList notes, ScrollViewer scroll, TextBlock count, BoardInput add, TextBlock? preview)
    {
        public BoardList List { get; } = list;

        /// <summary>Outlined to highlight the list, or to show where a dragged note will land.</summary>
        public Border Root { get; } = root;

        public NoteList Notes { get; } = notes;

        public ScrollViewer Scroll { get; } = scroll;

        public TextBlock Count { get; } = count;

        public BoardInput Add { get; } = add;

        public TextBlock? Preview { get; } = preview;

        /// <summary>Notes are drawn in it (after the search), so it gets a full-width column.</summary>
        public bool HasNotes { get; set; }

        public IEnumerable<NoteCard> Cards => Notes.Children.OfType<NoteCard>();
    }

    /// <summary>A list's notes; screen readers hear a list of note items.</summary>
    private sealed class NoteList(string name) : StackPanel
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this, name);

        private sealed class Peer(NoteList owner, string name) : FrameworkElementAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;

            protected override string GetClassNameCore() => nameof(NoteList);

            protected override string GetNameCore() => name + " notes";

            protected override bool IsControlElementCore() => true;

            protected override bool IsContentElementCore() => true;
        }
    }
}
