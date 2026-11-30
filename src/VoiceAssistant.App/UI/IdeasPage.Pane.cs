using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using VoiceAssistant.Board;

namespace VoiceAssistant.App.UI;

/// <summary>
/// The side panel: one note in full (its text in a roomy editor on the note's own colour, its list, done, when it was
/// added, a reminder's time, copy and delete), or the voice phrases. It sits beside the board, which stays usable.
/// Edits are saved when you leave the editor or close the panel.
/// </summary>
internal sealed partial class IdeasPage
{
    private readonly Border _pane = new() { Visibility = Visibility.Collapsed, Width = 392 };
    private readonly Dictionary<BoardList, System.Windows.Controls.RadioButton> _paneLists = [];
    private FrameworkElement _noteView = null!;
    private FrameworkElement _phrasesView = null!;
    private System.Windows.Controls.TextBox _editor = null!;
    private Border _paper = null!;
    private Border _paneSwatch = null!;
    private TextBlock _paneList = null!;
    private TextBlock _paneAdded = null!;
    private System.Windows.Controls.CheckBox _paneDone = null!;
    private FrameworkElement _timeSection = null!;
    private TextBlock _paneDueIcon = null!;
    private TextBlock _paneDue = null!;
    private System.Windows.Controls.Button _paneSnooze = null!;
    private BoardInput _timeInput = null!;
    private TextBlock _timeHint = null!;

    // The note in the panel, and its text as last saved (to tell whether the editor changed it).
    private string? _openId;
    private string _openText = string.Empty;
    private bool _syncing;

    private void BuildPane()
    {
        _noteView = BuildNoteView();
        _phrasesView = BuildPhrasesView();
        var views = new Grid();
        views.Children.Add(_noteView);
        views.Children.Add(_phrasesView);
        _pane.Child = views;
        _pane.Background = Theme.Card;
        _pane.BorderBrush = Theme.Border;
        _pane.BorderThickness = new Thickness(1);
        _pane.CornerRadius = new CornerRadius(8);
        _pane.Padding = new Thickness(Ramp.S16, Ramp.S12, Ramp.S16, Ramp.S16);
        _pane.Margin = new Thickness(Ramp.S16, 0, 0, 0);
    }

    private FrameworkElement BuildNoteView()
    {
        var view = new Grid();
        view.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        view.RowDefinitions.Add(new RowDefinition());
        view.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Header: the note's list, and close.
        var header = new DockPanel { Margin = new Thickness(0, 0, -6, Ramp.S4) };
        var close = IconButton(Glyphs.Close, "Close (Esc)", 12);
        close.Click += (_, _) => ClosePane();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        _paneSwatch = Swatch(BoardList.Ideas, 12);
        header.Children.Add(_paneSwatch);
        _paneList = new TextBlock { FontSize = Ramp.Subtitle, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(_paneList);
        view.Children.Add(header);

        // The note on its own colour, in a roomy editor (about 55 characters a line).
        _editor = new System.Windows.Controls.TextBox { Style = Look("Board.Editor"), TextWrapping = TextWrapping.Wrap, AcceptsReturn = false, FontSize = 15, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        TextBlock.SetLineHeight(_editor, 23);
        TextBlock.SetLineStackingStrategy(_editor, LineStackingStrategy.BlockLineHeight);
        AutomationProperties.SetName(_editor, "Note text");
        AutomationProperties.SetHelpText(_editor, "Changes are saved when you leave the text or close the panel. Enter saves and goes back to the note.");
        _editor.LostKeyboardFocus += (_, _) => SaveEditor();
        _editor.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                // Held (it opened this note from its card), Enter would bounce between the card and the editor.
                if (!e.IsRepeat)
                {
                    SaveEditor();
                    if (_openId is not null && _cards.TryGetValue(_openId, out var card))
                    {
                        FocusCard(card);
                    }
                }

                e.Handled = true;
            }
        };
        _paper = new Border { Child = _editor, CornerRadius = new CornerRadius(8), MinHeight = 120, Cursor = System.Windows.Input.Cursors.IBeam };
        _paper.MouseLeftButtonDown += (_, _) =>
        {
            _editor.Focus();
            _editor.CaretIndex = _editor.Text.Length;
        };
        _paper.IsKeyboardFocusWithinChanged += (_, _) => PaintPaper();
        PaintPaper();

        _paneAdded = new TextBlock { FontSize = Ramp.Caption, Foreground = Theme.Muted, Margin = new Thickness(0, 0, 0, Ramp.S12) };

        _paneDone = new System.Windows.Controls.CheckBox { Style = Look("Board.Check"), Content = "Done", Margin = new Thickness(0, Ramp.S16, 0, 0), HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        _paneDone.Click += (_, _) =>
        {
            if (_openId is not null)
            {
                SaveEditor();
                _board.SetDone(_openId, _paneDone.IsChecked == true);
            }
        };

        var chips = new WrapPanel { Margin = new Thickness(0, 0, -6, -6) };
        foreach (var list in Enum.GetValues<BoardList>())
        {
            var label = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            var swatch = Swatch(list, 10);
            swatch.Margin = new Thickness(0, 0, 7, 0);
            label.Children.Add(swatch);
            label.Children.Add(new TextBlock { Text = Theme.ListName(list), VerticalAlignment = VerticalAlignment.Center });
            var chip = new System.Windows.Controls.RadioButton { Style = Look("Board.Chip"), Content = label };
            AutomationProperties.SetName(chip, Theme.ListName(list));
            chip.Checked += (_, _) =>
            {
                if (!_syncing && _openId is not null)
                {
                    SaveEditor();
                    _board.Move(_openId, list);
                }
            };
            _paneLists[list] = chip;
            chips.Children.Add(chip);
        }

        // A reminder's time: shown as on its card, changed by typing it the way you'd say it.
        _paneDueIcon = Icon(Glyphs.Clock, 14, Theme.Text, new Thickness(0, 1, 8, 0));
        _paneDue = new TextBlock { FontSize = Ramp.Body, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        _paneSnooze = new System.Windows.Controls.Button { Style = Look("Board.Outline"), Content = Labelled(Glyphs.Clock, "Snooze 10 min"), Margin = new Thickness(Ramp.S12, 0, 0, 0), Padding = new Thickness(10, 4, 12, 4), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(_paneSnooze, "Snooze 10 minutes");
        _paneSnooze.Click += (_, _) =>
        {
            if (_openId is not null)
            {
                _board.Snooze(_openId, TimeSpan.FromMinutes(10));
            }
        };
        var dueRow = new DockPanel();
        DockPanel.SetDock(_paneDueIcon, Dock.Left);
        DockPanel.SetDock(_paneSnooze, Dock.Right);
        dueRow.Children.Add(_paneDueIcon);
        dueRow.Children.Add(_paneSnooze);
        dueRow.Children.Add(_paneDue);
        _timeInput = new BoardInput { Style = Look("Board.Input"), Glyph = Glyphs.Clock, Placeholder = "New time, like “tomorrow 5 pm”", Margin = new Thickness(0, Ramp.S8, 0, 0) };
        AutomationProperties.SetName(_timeInput, "Change the reminder time");
        AutomationProperties.SetHelpText(_timeInput, "Type a time the way you'd say it, like tomorrow 5 pm or in 2 hours, and press Enter.");
        _timeInput.TextChanged += (_, _) => PreviewTime();
        _timeInput.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                ApplyTime();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && _timeInput.Text.Length > 0)
            {
                _timeInput.Clear();
                e.Handled = true;
            }
        };
        _timeHint = new TextBlock { FontSize = Ramp.Caption, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 0, 0) };
        AutomationProperties.SetLiveSetting(_timeHint, AutomationLiveSetting.Polite);
        var time = new StackPanel { Margin = new Thickness(0, Ramp.S16, 0, 0) };
        time.Children.Add(FieldLabel("Reminder time"));
        time.Children.Add(dueRow);
        time.Children.Add(_timeInput);
        time.Children.Add(_timeHint);
        _timeSection = time;

        var details = new StackPanel();
        details.Children.Add(_paneDone);
        var listLabel = FieldLabel("List");
        listLabel.Margin = new Thickness(0, Ramp.S16, 0, Ramp.S8);
        details.Children.Add(listLabel);
        details.Children.Add(chips);
        details.Children.Add(_timeSection);

        // Text, then details. The paper grows with the note up to the room the details leave (then the editor
        // scrolls), so the details stay in view; on a short window the whole panel scrolls instead.
        var content = new Grid();
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.Children.Add(_paneAdded);
        Grid.SetRow(_paper, 1);
        content.Children.Add(_paper);
        Grid.SetRow(details, 2);
        content.Children.Add(details);
        var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(0, 0, -6, 0), Padding = new Thickness(0, 0, 6, 0) };
        // ActualHeight, not ViewportHeight: the viewport is only updated after this layout pass.
        void FitPaper() => _paper.MaxHeight = Math.Max(_paper.MinHeight, scroll.ActualHeight - _paneAdded.ActualHeight - _paneAdded.Margin.Bottom - details.ActualHeight);
        scroll.SizeChanged += (_, _) => FitPaper();
        details.SizeChanged += (_, _) => FitPaper();
        Grid.SetRow(scroll, 1);
        view.Children.Add(scroll);

        var copy = new System.Windows.Controls.Button { Style = Look("Board.Outline"), Content = Labelled(Glyphs.Copy, "Copy text") };
        AutomationProperties.SetName(copy, "Copy text");
        copy.Click += (_, _) =>
        {
            if (OpenItem() is { } item)
            {
                Copy(item);
            }
        };
        var delete = new System.Windows.Controls.Button { Style = Look("Board.Button"), Content = Labelled(Glyphs.Delete, "Delete", Theme.Danger), Foreground = Theme.Danger, ToolTip = "Delete this note (you can undo it)" };
        AutomationProperties.SetName(delete, "Delete note");
        delete.Click += (_, _) =>
        {
            if (OpenItem() is { } item)
            {
                Delete(item, fromPane: true);
            }
        };
        var actions = new DockPanel { Margin = new Thickness(0, Ramp.S16, 0, 0), LastChildFill = false };
        DockPanel.SetDock(delete, Dock.Right);
        actions.Children.Add(copy);
        actions.Children.Add(delete);
        Grid.SetRow(actions, 2);
        view.Children.Add(actions);
        return view;
    }

    private FrameworkElement BuildPhrasesView()
    {
        var view = new DockPanel { Visibility = Visibility.Collapsed };
        var header = new DockPanel { Margin = new Thickness(0, 0, -6, Ramp.S8) };
        var close = IconButton(Glyphs.Close, "Close (Esc)", 12);
        close.Click += (_, _) => ClosePane();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(Icon(Glyphs.Microphone, 15, Theme.Text, new Thickness(0, 1, Ramp.S8, 0)));
        header.Children.Add(new TextBlock { Text = "Voice phrases", FontSize = Ramp.Subtitle, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(header, Dock.Top);
        view.Children.Add(header);

        var lines = new StackPanel();
        lines.Children.Add(new TextBlock { Text = "Tap Ctrl+Win, say one of these and tap Ctrl+Win again, or start with “Hey Jarvis”. Everything stays on this PC.", FontSize = Ramp.Control, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, Ramp.S16) });
        foreach (var line in HelpText.BoardPhrases)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, Ramp.S12) };
            var dot = new System.Windows.Shapes.Ellipse { Width = 5, Height = 5, Fill = Theme.Accent, Margin = new Thickness(0, 7, 10, 0), VerticalAlignment = VerticalAlignment.Top };
            DockPanel.SetDock(dot, Dock.Left);
            row.Children.Add(dot);
            row.Children.Add(new TextBlock { Text = line, FontSize = Ramp.Control, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap, LineHeight = 19, LineStackingStrategy = LineStackingStrategy.BlockLineHeight });
            lines.Children.Add(row);
        }

        lines.Children.Add(new TextBlock { Text = "Everything you can say is on the What you can say page.", FontSize = Ramp.Caption, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, Ramp.S4, 0, 0) });
        view.Children.Add(new ScrollViewer { Content = lines, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -6, 0), Padding = new Thickness(0, 0, 6, 0) });
        return view;
    }

    private static TextBlock FieldLabel(string text) => new()
    {
        Text = text,
        FontSize = Ramp.Caption,
        FontWeight = FontWeights.SemiBold,
        Foreground = Theme.Muted,
        Margin = new Thickness(0, 0, 0, Ramp.S8),
    };

    private static StackPanel Labelled(string glyph, string text, System.Windows.Media.Brush? brush = null)
    {
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        row.Children.Add(Icon(glyph, 13, brush ?? Theme.Text, new Thickness(0, 1, Ramp.S8, 0)));
        row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    /// <summary>Opens a note in the panel (switching from another note saves that one first).</summary>
    internal void OpenNote(string id, bool focusEditor)
    {
        if (_openId != id || _noteView.Visibility != Visibility.Visible || _pane.Visibility != Visibility.Visible)
        {
            SaveEditor();
            if (_board.Items.FirstOrDefault(i => i.Id == id) is not { } item)
            {
                return;
            }

            _openId = id;
            _openText = item.Text;
            _editor.Text = item.Text;
            _editor.ScrollToHome();
            _timeInput.Clear();
            _timeHint.Text = string.Empty;
            SyncPane(_board.Items);
            ShowPane(phrases: false);
            SelectOpenNote();
            // Once the board has made room for the panel: the note, and its whole list, in view.
            Dispatcher.BeginInvoke(
                () =>
                {
                    if (_cards.TryGetValue(id, out var card))
                    {
                        card.BringIntoView();
                        Reveal(_columns[card.Item.List]);
                    }
                },
                DispatcherPriority.Loaded);
        }

        if (focusEditor)
        {
            _editor.Focus();
            _editor.CaretIndex = _editor.Text.Length;
        }
    }

    /// <summary>Closes the panel, saving the note, and gives focus back to its card.</summary>
    internal void ClosePane(bool focusCard = true)
    {
        if (_pane.Visibility != Visibility.Visible)
        {
            return;
        }

        SaveEditor();
        var id = _openId;
        var phrases = _phrasesView.Visibility == Visibility.Visible;
        _openId = null;
        SelectOpenNote();
        _phrases.Background = System.Windows.Media.Brushes.Transparent;
        Motion.FadeOut(_pane, () => _pane.Visibility = Visibility.Collapsed, 120);
        if (!focusCard)
        {
            return;
        }

        if (phrases)
        {
            _phrases.Focus();
        }
        else if (id is not null && _cards.TryGetValue(id, out var card))
        {
            FocusCard(card);
        }
    }

    private void TogglePhrases()
    {
        if (_pane.Visibility == Visibility.Visible && _phrasesView.Visibility == Visibility.Visible)
        {
            ClosePane();
            return;
        }

        SaveEditor();
        _openId = null;
        SelectOpenNote();
        ShowPane(phrases: true);
    }

    private void ShowPane(bool phrases)
    {
        _noteView.Visibility = phrases ? Visibility.Collapsed : Visibility.Visible;
        _phrasesView.Visibility = phrases ? Visibility.Visible : Visibility.Collapsed;
        _phrases.Background = phrases ? Theme.AccentSoft : System.Windows.Media.Brushes.Transparent;
        if (_pane.Visibility == Visibility.Visible && _pane.Opacity >= 1)
        {
            return;
        }

        _pane.Visibility = Visibility.Visible;
        if (Motion.Enabled)
        {
            // Slides in from the right edge it belongs to.
            var move = new TranslateTransform(16, 0);
            _pane.RenderTransform = move;
            move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        Motion.FadeIn(_pane, 180);
    }

    private BoardItem? OpenItem() => _openId is null ? null : _board.Items.FirstOrDefault(i => i.Id == _openId);

    /// <summary>Saves the editor's text if it changed (an emptied editor keeps the old text).</summary>
    private void SaveEditor()
    {
        if (_openId is null)
        {
            return;
        }

        var text = _editor.Text.Trim();
        if (text.Length == 0 || BoardStore.Tidy(text) == _openText)
        {
            return;
        }

        _openText = BoardStore.Tidy(text);
        _board.SetText(_openId, text);
    }

    /// <summary>Shows the open note's current state (it may have been ticked, moved or snoozed elsewhere).</summary>
    private void SyncPane(IReadOnlyList<BoardItem> items)
    {
        if (_openId is null)
        {
            return;
        }

        if (items.FirstOrDefault(i => i.Id == _openId) is not { } item)
        {
            // Deleted by voice or elsewhere.
            _openId = null;
            _pane.Visibility = Visibility.Collapsed;
            return;
        }

        _syncing = true;
        var now = _now();
        _paneSwatch.Background = Theme.ListEdges[item.List];
        _paneList.Text = Theme.ListName(item.List);
        _paneAdded.Text = AddedLabel(item.Created, now);
        PaintPaper(item);
        _paneDone.IsChecked = item.Done;
        _paneLists[item.List].IsChecked = true;

        // Only when the note was changed elsewhere (by voice, say). The editor's own text, once saved, reads the same
        // tidied; putting the stored text back would move the cursor to the start under your typing.
        if (!_editor.IsKeyboardFocusWithin && BoardStore.Tidy(_editor.Text.Trim()) != item.Text)
        {
            var (start, length) = (_editor.SelectionStart, _editor.SelectionLength);
            _editor.Text = item.Text;
            start = Math.Min(start, _editor.Text.Length);
            _editor.Select(start, Math.Min(length, _editor.Text.Length - start));
        }

        _openText = item.Text;
        _timeSection.Visibility = item.List == BoardList.Reminders || item.Due is not null ? Visibility.Visible : Visibility.Collapsed;
        var overdue = item.Due is { } due && !item.Done && due <= now;
        _paneDue.Text = item.Due is { } d ? DueLabel(d, now) + (overdue ? " · overdue" : string.Empty) : "No time, so it won't pop up.";
        _paneDue.Foreground = overdue ? Theme.Danger : item.Due is null ? Theme.Muted : Theme.Text;
        _paneDueIcon.Text = overdue ? Glyphs.Warning : Glyphs.Clock;
        _paneDueIcon.Foreground = _paneDue.Foreground;
        _paneSnooze.Visibility = overdue ? Visibility.Visible : Visibility.Collapsed;
        _syncing = false;
    }

    /// <summary>The editor's paper takes the note's colour; it gets an accent outline while you type in it.</summary>
    private void PaintPaper(BoardItem? item = null)
    {
        item ??= OpenItem();
        var focused = _paper.IsKeyboardFocusWithin;
        _paper.Background = item is null ? Theme.Card : item.Done ? Theme.DoneCard : Theme.ListColours[item.List];
        _paper.BorderBrush = focused ? Theme.Accent : item is null ? Theme.Border : item.Done ? Theme.DoneEdge : Theme.ListEdges[item.List];
        _paper.BorderThickness = new Thickness(focused ? 2 : 1);
        _paper.Padding = focused ? new Thickness(13, 11, 3, 11) : new Thickness(14, 12, 4, 12);
    }

    private void PreviewTime()
    {
        var text = _timeInput.Text.Trim();
        if (text.Length == 0)
        {
            _timeHint.Text = string.Empty;
            return;
        }

        var now = _now();
        var (_, due) = ReminderTime.Parse(text, now);
        (_timeHint.Text, _timeHint.Foreground) = due switch
        {
            null => (string.Empty, Theme.Muted),
            { } passed when passed <= now => (PassedHint, Theme.Danger),
            { } d => ("Press Enter to set it for " + LowerFirst(DueLabel(d, now)) + ".", Theme.Muted),
        };
    }

    private void ApplyTime()
    {
        var text = _timeInput.Text.Trim();
        if (_openId is null || text.Length == 0)
        {
            return;
        }

        var now = _now();
        var (_, due) = ReminderTime.Parse(text, now);
        if (due is not { } d)
        {
            _timeHint.Text = "No time found in that. Try “tomorrow 5 pm” or “in 2 hours”.";
            _timeHint.Foreground = Theme.Danger;
            return;
        }

        _board.SetDue(_openId, d);
        _timeInput.Clear();
        _timeHint.Text = "Set for " + LowerFirst(DueLabel(d, now)) + ".";
        _timeHint.Foreground = Theme.Muted;
    }

    internal static string AddedLabel(DateTimeOffset created, DateTimeOffset now)
    {
        var time = created.ToString("h:mm tt", CultureInfo.InvariantCulture);
        return (now.Date - created.Date).Days switch
        {
            0 => "Added today, " + time,
            1 => "Added yesterday, " + time,
            _ when created.Year == now.Year => "Added " + created.ToString("ddd d MMM", CultureInfo.InvariantCulture) + ", " + time,
            _ => "Added " + created.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + ", " + time,
        };
    }
}
