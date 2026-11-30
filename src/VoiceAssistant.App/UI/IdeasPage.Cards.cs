using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using VoiceAssistant.Board;
using WpfBrush = System.Windows.Media.Brush;

namespace VoiceAssistant.App.UI;

/// <summary>The notes themselves: sticky-note cards, their quick actions and menu, and undo.</summary>
internal sealed partial class IdeasPage
{
    private static readonly DropShadowEffect HoverShadow = Frozen(new DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Direction = 270, Opacity = 0.14 });

    /// <summary>A card shows a few lines, so its text is cut well past what fits; highlighting the rest would be wasted.</summary>
    private const int ExcerptLength = 800;

    // Every note's card, kept between redraws: a note that hasn't changed keeps its card and its layout, so a redraw
    // builds only what changed, and a search re-highlights text in place.
    private readonly Dictionary<string, NoteCard> _built = [];
    private System.Windows.Controls.ContextMenu? _cardMenu; // one right-click menu for every card, filled as it opens

    private readonly PendingUndo _pending = new();
    private Border _undoBar = null!;
    private TextBlock _undoText = null!;
    private Toast _undoToast = null!;
    private Border _noticeBar = null!;
    private TextBlock _noticeText = null!;
    private Toast _noticeToast = null!;

    /// <summary>Puts text on the clipboard (tests swap it, so they never touch the real one).</summary>
    internal Action<string> SetClipboard { get; set; } = System.Windows.Clipboard.SetText;

    /// <summary>The note's card: the one already built if the note hasn't changed (brought up to date), or a new one.</summary>
    private NoteCard CardFor(BoardItem item, DateTimeOffset now, bool shown, bool wasShown)
    {
        if (_built.TryGetValue(item.Id, out var card) && card.Item == item && card.Group == ReminderGroup(item, now))
        {
            if (!shown)
            {
                return card; // brought up to date when it shows again
            }

            if (!wasShown)
            {
                Hover(card, false); // it may have been hidden (by a search) while it was hovered
            }

            Select(card, item.Id == _openId);
            if (card.Query != _query)
            {
                card.Query = _query;
                FillCardText(card);
            }

            UpdateDue(card, now);
            return card;
        }

        card = Card(item, now);
        _built[item.Id] = card;
        return card;
    }

    /// <summary>Lets go of the cards of notes that are no longer on the board.</summary>
    private void ForgetGoneCards(IReadOnlyList<BoardItem> items)
    {
        var ids = items.Select(i => i.Id).ToHashSet();
        foreach (var id in _built.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _built.Remove(id);
        }
    }

    private NoteCard Card(BoardItem item, DateTimeOffset now)
    {
        var list = item.List;
        var paper = item.Done ? Theme.DoneCard : Theme.ListColours[list];
        var ink = item.Done ? Theme.Muted : Theme.ListInk[list];
        var card = new NoteCard(item) { Group = ReminderGroup(item, now), Query = _query };

        var check = new System.Windows.Controls.CheckBox { Style = Look("Board.Check"), IsChecked = item.Done, Focusable = false, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, Ramp.S8, 0), ToolTip = item.Done ? "Mark not done (Space)" : "Mark done (Space)" };
        AutomationProperties.SetName(check, item.Done ? "Mark not done" : "Mark done");
        check.Click += (_, _) => _board.SetDone(item.Id, check.IsChecked == true);

        // The text is cut to a few lines so a long note never takes over its list; “Read more” opens all of it.
        card.Text = new TextBlock
        {
            FontSize = Ramp.Body,
            LineHeight = Ramp.BodyLine,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = Ramp.BodyLine * (item.Done ? DoneClampLines : ClampLines),
            Foreground = item.Done ? Theme.Muted : Theme.Text,
            TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
        };
        var body = new StackPanel();
        body.Children.Add(card.Text);
        var more = new System.Windows.Controls.Button { Style = Look("Board.Link"), Content = "Read more", Focusable = false, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(-4, 2, 0, -2), Visibility = Visibility.Collapsed };
        more.Click += (_, _) => OpenNote(item.Id, focusEditor: false);
        body.Children.Add(more);
        card.ReadMore = more;
        FillCardText(card);
        card.Text.SizeChanged += (_, _) => UpdateReadMore(card);

        if (item.Due is { } due)
        {
            var meta = new WrapPanel { Margin = new Thickness(0, Ramp.S8, 0, -4) };
            meta.Children.Add(DueChip(item, due, now, ink, out var dueText));
            card.DueText = dueText;
            if (!item.Done && due <= now)
            {
                var snooze = new System.Windows.Controls.Button { Style = Look("Board.Button"), Foreground = ink, FontSize = Ramp.Caption, Padding = new Thickness(6, 2, 8, 3), Focusable = false, Margin = new Thickness(0, 0, 0, 4), VerticalAlignment = VerticalAlignment.Center };
                var label = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
                label.Children.Add(Icon(Glyphs.Clock, 11, ink, new Thickness(0, 1, 5, 0)));
                label.Children.Add(new TextBlock { Text = "Snooze 10 min" });
                snooze.Content = label;
                AutomationProperties.SetName(snooze, "Snooze 10 minutes");
                snooze.Click += (_, _) => _board.Snooze(item.Id, TimeSpan.FromMinutes(10));
                meta.Children.Add(snooze);
            }

            body.Children.Add(meta);
        }

        var row = new DockPanel();
        DockPanel.SetDock(check, Dock.Left);
        row.Children.Add(check);
        row.Children.Add(body);

        // Quick actions, shown on hover or keyboard focus (the keys work too: Ctrl+C, Delete, Shift+F10).
        var copy = CardAction(Glyphs.Copy, "Copy text (Ctrl+C)", ink);
        copy.Click += (_, _) => Copy(item);
        var delete = CardAction(Glyphs.Delete, "Delete (Del)", ink);
        delete.Click += (_, _) => Delete(item);
        var menuButton = CardAction(Glyphs.More, "More (Shift+F10)", ink);
        var actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Background = paper };
        actions.Children.Add(copy);
        actions.Children.Add(delete);
        actions.Children.Add(menuButton);
        var fade = new System.Windows.Shapes.Rectangle { Width = 14, Fill = Fade(paper) };
        var bar = new DockPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -6, -6, 0), Visibility = Visibility.Collapsed };
        DockPanel.SetDock(fade, Dock.Left);
        bar.Children.Add(fade);
        bar.Children.Add(new Border { Child = actions, Background = paper, CornerRadius = new CornerRadius(0, 6, 0, 6) });

        var press = new Border { Background = Theme.PressedOverlay, CornerRadius = new CornerRadius(7), Margin = new Thickness(-10), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        var content = new Grid();
        content.Children.Add(row);
        content.Children.Add(bar);
        content.Children.Add(press);

        card.Child = content;
        card.Background = paper;
        card.BorderBrush = RestEdge(item);
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(8);
        card.Padding = new Thickness(10);
        card.Margin = new Thickness(0, 0, 0, Ramp.S8);
        card.Focusable = true;
        card.FocusVisualStyle = Look("Board.FocusCard");
        card.Cursor = System.Windows.Input.Cursors.Hand;
        card.Actions = bar;
        card.PressLayer = press;
        AutomationProperties.SetName(card, CardName(item, now));
        AutomationProperties.SetHelpText(card, "Enter opens it. Space marks it done. Delete deletes it. Ctrl+Up and Ctrl+Down move it.");
        card.Open = () => OpenNote(item.Id, focusEditor: true);
        card.ToggleDone = () => _board.SetDone(item.Id, !item.Done);
        menuButton.Click += (_, _) => OpenMenu(card, menuButton);
        _cardMenu ??= NewMenu();
        card.ContextMenu = _cardMenu;
        card.ContextMenuOpening += (_, _) => FillMenu(_cardMenu, card.Item);
        card.MouseEnter += (_, _) => Hover(card, true);
        card.MouseLeave += (_, _) => Hover(card, card.IsKeyboardFocusWithin);
        card.IsKeyboardFocusWithinChanged += (_, _) => Hover(card, card.IsKeyboardFocusWithin || card.IsMouseOver);
        card.KeyDown += (_, e) => OnCardKey(card, e);
        WirePointer(card);
        if (item.Id == _openId)
        {
            Select(card, true);
        }

        return card;
    }

    private System.Windows.Controls.Button CardAction(string glyph, string name, WpfBrush ink)
    {
        var button = IconButton(glyph, name, 13, 26);
        button.Foreground = ink;
        button.Focusable = false;
        return button;
    }

    /// <summary>A reminder's time: red when overdue, accent when it's later today, quiet otherwise.</summary>
    private static Border DueChip(BoardItem item, DateTimeOffset due, DateTimeOffset now, WpfBrush ink, out TextBlock text)
    {
        var overdue = !item.Done && due <= now;
        var today = !item.Done && !overdue && due.Date == now.Date;
        var (fill, fore) = overdue ? (Theme.Danger, System.Windows.Media.Brushes.White)
            : today ? (Theme.Card, Theme.Accent)
            : item.Done ? (System.Windows.Media.Brushes.Transparent, Theme.Muted)
            : (Theme.ChipFill, ink);
        var label = DueLabel(due, now);
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        row.Children.Add(Icon(overdue ? Glyphs.Warning : Glyphs.Clock, 11, fore, new Thickness(0, 1, 5, 0)));
        text = new TextBlock { Text = label, FontSize = Ramp.Caption, Foreground = fore, FontWeight = overdue ? FontWeights.SemiBold : FontWeights.Normal };
        AutomationProperties.SetName(text, DueName(item, due, now, label));
        row.Children.Add(text);
        return new Border
        {
            Child = row,
            Background = fill,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(7, 2, 9, 3),
            Margin = new Thickness(0, 0, 6, 4),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = due.ToString("dddd d MMMM yyyy, h:mm tt", CultureInfo.InvariantCulture),
        };
    }

    private static string DueName(BoardItem item, DateTimeOffset due, DateTimeOffset now, string label) =>
        (!item.Done && due <= now ? "Overdue, was due " : "Due ") + LowerFirst(label);

    /// <summary>Brings a reminder's time label up to date as the clock moves on (“In 20 min” becomes “In 19 min”).</summary>
    private static void UpdateDue(NoteCard card, DateTimeOffset now)
    {
        if (card.Item.Due is not { } due || card.DueText is not { } text)
        {
            return;
        }

        var label = DueLabel(due, now);
        if (text.Text == label)
        {
            return;
        }

        text.Text = label;
        AutomationProperties.SetName(text, DueName(card.Item, due, now, label));
        AutomationProperties.SetName(card, CardName(card.Item, now));
    }

    private static string CardName(BoardItem item, DateTimeOffset now)
    {
        var name = item.Text;
        if (item.Due is { } due)
        {
            name += ". " + DueName(item, due, now, DueLabel(due, now));
        }

        return item.Done ? name + ". Done" : name;
    }

    private static WpfBrush RestEdge(BoardItem item) => item.Done ? Theme.DoneEdge : Theme.ListEdges[item.List];

    private static WpfBrush HoverEdge(BoardItem item) => item.Done ? Theme.Muted : Theme.ListInk[item.List];

    /// <summary>Hover (or keyboard focus): the quick actions show, the outline darkens and the note lifts a little.</summary>
    private void Hover(NoteCard card, bool on)
    {
        if (card.Actions is { } bar)
        {
            bar.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        card.Effect = on && !_dragging ? HoverShadow : null;
        if (card.Item.Id != _openId)
        {
            card.BorderBrush = on ? HoverEdge(card.Item) : RestEdge(card.Item);
        }
    }

    /// <summary>The note open in the panel has an accent outline.</summary>
    private void Select(NoteCard card, bool selected)
    {
        card.BorderBrush = selected ? Theme.Accent : card.IsMouseOver || card.IsKeyboardFocusWithin ? HoverEdge(card.Item) : RestEdge(card.Item);
        card.BorderThickness = new Thickness(selected ? 2 : 1);
        card.Padding = new Thickness(selected ? 9 : 10);
    }

    private void SelectOpenNote()
    {
        foreach (var card in _built.Values)
        {
            Select(card, card.Item.Id == _openId);
        }
    }

    /// <summary>
    /// The card's text: the start of the note (or, while searching, from a little before the first match), cut well
    /// past what the card can show, with the search words highlighted.
    /// </summary>
    private static void FillCardText(NoteCard card)
    {
        var shown = Snippet(card.Item.Text, card.Query);
        var excerpt = Excerpt(shown);
        card.Cut = excerpt.Length < shown.Length;
        card.Shown = excerpt;
        var words = Words(card.Query);

        // A card's first highlight turns its plain text into runs, which is slow while it's on the board (a couple of
        // milliseconds a note, so a long board stalls on the first search); taken off the card for that, it's quick.
        if (words.Length > 0 && !card.HasRuns && card.Parent is not null && card.Text.Parent is System.Windows.Controls.Panel body)
        {
            var at = body.Children.IndexOf(card.Text);
            body.Children.RemoveAt(at);
            card.HasRuns = FillText(card.Text, excerpt, words);
            body.Children.Insert(at, card.Text);
        }
        else
        {
            card.HasRuns |= FillText(card.Text, excerpt, words);
        }

        UpdateReadMore(card);
    }

    internal static string Excerpt(string text)
    {
        if (text.Length <= ExcerptLength)
        {
            return text;
        }

        var end = char.IsHighSurrogate(text[ExcerptLength - 1]) ? ExcerptLength - 1 : ExcerptLength;
        return text[..end];
    }

    /// <summary>“Read more” shows when the note has more than the card shows.</summary>
    private static void UpdateReadMore(NoteCard card) =>
        card.ReadMore.Visibility = card.Cut || IsClamped(card.Text, card.Shown) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The text with search words highlighted; true if that took runs (it has highlights).</summary>
    private static bool FillText(TextBlock block, string text, string[] words)
    {
        var hits = words.SelectMany(w => Hits(text, w)).OrderBy(h => h.Start).ToList();
        if (hits.Count == 0)
        {
            block.Text = text;
            return false;
        }

        block.Inlines.Clear();
        var at = 0;
        foreach (var (start, length) in hits)
        {
            if (start < at)
            {
                continue; // overlaps the previous hit
            }

            if (start > at)
            {
                block.Inlines.Add(new Run(text[at..start]));
            }

            block.Inlines.Add(new Run(text.Substring(start, length)) { Background = Theme.SearchMatch, FontWeight = FontWeights.SemiBold });
            at = start + length;
        }

        if (at < text.Length)
        {
            block.Inlines.Add(new Run(text[at..]));
        }

        return true;
    }

    private static IEnumerable<(int Start, int Length)> Hits(string text, string word)
    {
        // Ordinal, like the filter: a match is exactly as long as the word (culture rules can match a shorter
        // ligature or emoji sequence, which would throw here).
        for (var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(word, at + word.Length, StringComparison.OrdinalIgnoreCase))
        {
            yield return (at, word.Length);
        }
    }

    /// <summary>
    /// While searching, a long note whose first match is past what the card shows starts a little before the match
    /// (“… so it can say the sauce timer…”), so the match is always in view.
    /// </summary>
    internal static string Snippet(string text, string query)
    {
        var words = Words(query);
        if (words.Length == 0)
        {
            return text;
        }

        var first = words.Select(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase)).Where(i => i >= 0).DefaultIfEmpty(0).Min();
        if (first < 120)
        {
            return text;
        }

        var start = text.LastIndexOf(' ', first - 40) + 1;
        return "…" + text[start..];
    }

    /// <summary>Whether the text needs more lines than the card shows.</summary>
    private static bool IsClamped(TextBlock block, string text)
    {
        if (block.ActualWidth <= 0)
        {
            return false;
        }

        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            block.FlowDirection,
            new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch),
            block.FontSize,
            System.Windows.Media.Brushes.Black,
            VisualTreeHelper.GetDpi(block).PixelsPerDip)
        {
            MaxTextWidth = block.ActualWidth,
            LineHeight = block.LineHeight,
            // One line past what the card shows is enough to know; a long note isn't laid out to its end.
            MaxLineCount = (int)Math.Round(block.MaxHeight / block.LineHeight) + 1,
        };
        return formatted.Height > block.MaxHeight + 0.5;
    }

    private static LinearGradientBrush Fade(WpfBrush paper)
    {
        var colour = ((SolidColorBrush)paper).Color;
        var brush = new LinearGradientBrush(System.Windows.Media.Color.FromArgb(0, colour.R, colour.G, colour.B), colour, 0);
        brush.Freeze();
        return brush;
    }

    // ---- actions ----

    private void Copy(BoardItem item)
    {
        if (_openId == item.Id)
        {
            SaveEditor();
        }

        var text = _board.Items.FirstOrDefault(i => i.Id == item.Id)?.Text ?? item.Text;
        try
        {
            SetClipboard(text);
            ShowNotice("Copied");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            ShowNotice("Couldn't copy: another app is using the clipboard. Try again.");
        }
    }

    /// <summary>
    /// Deletes a note; “Undo” puts it back exactly where it was. <paramref name="fromPane"/>: the panel's Delete
    /// button, whose focus goes to the next note in the list (the panel closes).
    /// </summary>
    private void Delete(BoardItem item, bool fromPane = false)
    {
        var index = _columns[item.List].Cards.ToList().FindIndex(c => c.Item.Id == item.Id);
        var paneHadFocus = false;
        if (_openId == item.Id)
        {
            // The panel closes with its note. If you were typing in it, the focus goes to the list, not nowhere.
            paneHadFocus = _pane.IsKeyboardFocusWithin;
            ClosePane(focusCard: false);
        }

        if (_board.Items.FirstOrDefault(i => i.Id == item.Id) is not { } copy)
        {
            return;
        }

        _board.Remove(copy.Id);
        OfferUndo([copy], cleared: false);
        if (fromPane || paneHadFocus)
        {
            Dispatcher.BeginInvoke(() => FocusListAt(copy.List, index), DispatcherPriority.Input);
        }
    }

    private void ClearDone(BoardList list, bool keyboard)
    {
        var done = _board.Items.Where(i => i.List == list && i.Done).OrderByDescending(i => i.Created).ToList();
        if (done.Count == 0)
        {
            return;
        }

        if (_openId is not null && done.Any(i => i.Id == _openId))
        {
            ClosePane(focusCard: false);
        }

        _board.Remove(done.Select(i => i.Id));
        OfferUndo(done, cleared: true);
        if (keyboard)
        {
            Dispatcher.BeginInvoke(() => FocusListAt(list, 0), DispatcherPriority.Input);
        }
    }

    /// <summary>Focuses a list's note at a position (the nearest one), or its add box when it's empty.</summary>
    private void FocusListAt(BoardList list, int index)
    {
        var cards = _columns[list].Cards.ToList();
        if (cards.Count > 0)
        {
            FocusCard(cards[Math.Clamp(index, 0, cards.Count - 1)]);
        }
        else
        {
            _columns[list].Add.Focus();
        }
    }

    /// <summary>Moves an open note one place up or down its list (the keyboard way to reorder).</summary>
    private void Nudge(BoardItem item, int by)
    {
        if (item.Done || item.List == BoardList.Reminders)
        {
            return;
        }

        var siblings = BoardStore.Arrange(_board.Items.Where(i => i.List == item.List && !i.Done), item.List).ToList();
        var to = siblings.FindIndex(i => i.Id == item.Id) + by;
        if (to >= 0 && to < siblings.Count)
        {
            _board.Place(item.Id, item.List, to);
        }
    }

    // ---- menu ----

    private System.Windows.Controls.ContextMenu NewMenu()
    {
        var menu = new System.Windows.Controls.ContextMenu { Style = Look("Board.Menu") };
        menu.Opened += (_, _) => _menuOpen = true;
        menu.Closed += (_, _) => _menuOpen = false;
        return menu;
    }

    private void OpenMenu(NoteCard card, UIElement anchor)
    {
        var menu = MenuFor(card.Item);
        menu.PlacementTarget = anchor;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>A note's menu (the right-click menu, and the “More” button's).</summary>
    internal System.Windows.Controls.ContextMenu MenuFor(BoardItem item)
    {
        var menu = NewMenu();
        FillMenu(menu, item);
        return menu;
    }

    private void FillMenu(System.Windows.Controls.ContextMenu menu, BoardItem item)
    {
        item = _board.Items.FirstOrDefault(i => i.Id == item.Id) ?? item;
        menu.Items.Clear();
        menu.Items.Add(MenuEntry("Open", "Enter", Glyphs.Open, () => OpenNote(item.Id, focusEditor: true)));
        menu.Items.Add(MenuEntry("Copy text", "Ctrl+C", Glyphs.Copy, () => Copy(item)));
        menu.Items.Add(MenuEntry(item.Done ? "Mark not done" : "Mark done", "Space", Glyphs.Check, () => _board.SetDone(item.Id, !item.Done)));
        var move = MenuEntry("Move to", null, null, null);
        foreach (var list in Enum.GetValues<BoardList>().Where(l => l != item.List))
        {
            var swatch = Swatch(list, 12);
            swatch.Margin = new Thickness(0);
            move.Items.Add(MenuEntry(Theme.ListName(list), null, swatch, () => _board.Move(item.Id, list)));
        }

        menu.Items.Add(move);
        if (!item.Done && item.List != BoardList.Reminders)
        {
            var siblings = BoardStore.Arrange(_board.Items.Where(i => i.List == item.List && !i.Done), item.List).ToList();
            var at = siblings.FindIndex(i => i.Id == item.Id);
            var up = MenuEntry("Move up", "Ctrl+Up", null, () => _board.Place(item.Id, item.List, at - 1));
            up.IsEnabled = at > 0;
            var down = MenuEntry("Move down", "Ctrl+Down", null, () => _board.Place(item.Id, item.List, at + 1));
            down.IsEnabled = at >= 0 && at < siblings.Count - 1;
            menu.Items.Add(up);
            menu.Items.Add(down);
        }

        if (item.List == BoardList.Reminders && item.Due is not null && !item.Done)
        {
            menu.Items.Add(MenuEntry("Snooze 10 minutes", null, Glyphs.Clock, () => _board.Snooze(item.Id, TimeSpan.FromMinutes(10))));
        }

        menu.Items.Add(new Separator { Style = Look("Board.MenuSeparator") });
        menu.Items.Add(MenuEntry("Delete", "Del", Glyphs.Delete, () => Delete(item)));

        // The same as the list's “Clear” link (under its Done heading), for when that's out of reach.
        if (_showDone.IsChecked == true && _query.Length == 0 && _board.Items.Any(i => i.List == item.List && i.Done))
        {
            menu.Items.Add(MenuEntry("Clear done notes", null, null, () => ClearDone(item.List, keyboard: false)));
        }
    }

    private MenuItem MenuEntry(string header, string? keys, object? icon, Action? click)
    {
        var entry = new MenuItem { Header = header, InputGestureText = keys ?? string.Empty, Style = Look("Board.MenuItem") };
        entry.Icon = icon switch
        {
            string glyph => Icon(glyph, 14),
            UIElement element => element,
            _ => null,
        };
        if (click is not null)
        {
            entry.Click += (_, _) => click();
        }

        return entry;
    }

    // ---- undo bar and notices ----

    /// <summary>
    /// The floating bars at the bottom of the board: a short notice (“Copied”) above the undo bar (“Note deleted ·
    /// Undo”). They're separate, so a notice never takes the chance to undo away.
    /// </summary>
    private FrameworkElement BuildBars()
    {
        _undoText = new TextBlock { FontSize = Ramp.Control, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(Ramp.S4, 0, Ramp.S12, 0) };
        AutomationProperties.SetLiveSetting(_undoText, AutomationLiveSetting.Assertive);
        var undoContent = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        undoContent.Children.Add(Icon(Glyphs.Undo, 12, Theme.Accent, new Thickness(0, 1, 6, 0)));
        undoContent.Children.Add(new TextBlock { Text = "Undo", FontWeight = FontWeights.SemiBold });
        var undo = new System.Windows.Controls.Button { Style = Look("Board.Link"), Content = undoContent, Padding = new Thickness(Ramp.S8, Ramp.S4, 10, Ramp.S4), ToolTip = "Undo (Ctrl+Z)" };
        AutomationProperties.SetName(undo, "Undo");
        undo.Click += (_, _) => Undo();
        var dismiss = IconButton(Glyphs.Close, "Dismiss", 10, 26);
        dismiss.Margin = new Thickness(Ramp.S4, 0, 0, 0);
        dismiss.Click += (_, _) => HideUndo();
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        row.Children.Add(_undoText);
        row.Children.Add(undo);
        row.Children.Add(dismiss);
        _undoBar = Elevated(row, new Thickness(Ramp.S12, 5, 5, 5));
        _undoBar.Margin = new Thickness(0, Ramp.S8, 0, 0); // the gap under a notice
        _undoToast = new Toast(_undoBar, HideUndo);

        _noticeText = new TextBlock { FontSize = Ramp.Control, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(Ramp.S4, 0, Ramp.S4, 0) };
        AutomationProperties.SetLiveSetting(_noticeText, AutomationLiveSetting.Polite);
        _noticeBar = Elevated(_noticeText, new Thickness(Ramp.S12, 9, Ramp.S12, 9));
        _noticeToast = new Toast(_noticeBar, () => _noticeToast.Hide());

        var bars = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, Ramp.S16) };
        bars.Children.Add(_noticeBar);
        bars.Children.Add(_undoBar);
        return bars;
    }

    /// <summary>A white floating card with a soft shadow (the shadow is its own layer, so text stays crisp).</summary>
    private static Border Elevated(UIElement content, Thickness padding)
    {
        var shadow = new Border { Background = Theme.Card, CornerRadius = new CornerRadius(8), Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Direction = 270, Opacity = 0.16 } };
        var face = new Border { Child = content, Background = Theme.Card, BorderBrush = Theme.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = padding };
        var layers = new Grid();
        layers.Children.Add(shadow);
        layers.Children.Add(face);
        return new Border { Child = layers, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Visibility = Visibility.Collapsed };
    }

    /// <summary>
    /// Offers to put back notes just deleted or cleared. While the bar is up, more deletes join it (“3 notes deleted”),
    /// and one Undo brings them all back.
    /// </summary>
    private void OfferUndo(IReadOnlyList<BoardItem> notes, bool cleared)
    {
        _pending.Add(notes, cleared);
        _undoText.Text = _pending.Message;
        _undoToast.Show(TimeSpan.FromSeconds(6));
        Announce(_undoText);
    }

    /// <summary>A short message that goes by itself (and leaves any chance to undo alone).</summary>
    private void ShowNotice(string message)
    {
        _noticeText.Text = message;
        _noticeToast.Show(TimeSpan.FromSeconds(2.5));
        Announce(_noticeText);
    }

    private static void Announce(TextBlock text)
    {
        var peer = UIElementAutomationPeer.FromElement(text) ?? UIElementAutomationPeer.CreatePeerForElement(text);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void HideUndo()
    {
        _pending.Clear();
        if (_undoBar.IsKeyboardFocusWithin)
        {
            // Focus goes back to the board, not to the window around the page.
            FocusBoard();
        }

        _undoToast.Hide();
    }

    private void Undo()
    {
        if (_pending.IsEmpty)
        {
            return;
        }

        var notes = _pending.Notes.ToList();
        var note = _pending.Last;
        var keyboard = _undoBar.IsKeyboardFocusWithin;
        HideUndo();
        _board.Restore(notes);
        if (keyboard && note is not null)
        {
            // After the redraw, on the note that came back.
            Dispatcher.BeginInvoke(() =>
            {
                if (_cards.TryGetValue(note, out var card))
                {
                    FocusCard(card);
                }
            }, DispatcherPriority.Input);
        }
    }

    /// <summary>Keyboard focus to the first note on the board, or the first list's add box.</summary>
    private void FocusBoard()
    {
        if (_columns.Values.SelectMany(c => c.Cards).FirstOrDefault() is { } card)
        {
            FocusCard(card);
        }
        else
        {
            _columns[BoardList.Ideas].Add.Focus();
        }
    }

    private static T Frozen<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    /// <summary>A floating bar that fades in, then goes by itself after a while (not while it's pointed at or focused).</summary>
    private sealed class Toast
    {
        private readonly DispatcherTimer _timer = new();
        private bool _hiding;

        public Toast(Border bar, Action timedOut)
        {
            Bar = bar;
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                timedOut();
            };
            bar.MouseEnter += (_, _) => _timer.Stop();
            bar.MouseLeave += (_, _) => Restart();
            bar.IsKeyboardFocusWithinChanged += (_, _) => Restart();
        }

        public Border Bar { get; }

        public void Show(TimeSpan time)
        {
            if (Bar.Visibility == Visibility.Visible && _hiding)
            {
                // Fading out: a new message cancels the fade, so the bar doesn't vanish under it.
                Bar.BeginAnimation(UIElement.OpacityProperty, null);
                Bar.Opacity = 1;
            }
            else if (Bar.Visibility != Visibility.Visible)
            {
                Bar.Visibility = Visibility.Visible;
                Motion.FadeIn(Bar, 180, rise: 8);
            }

            _hiding = false;
            _timer.Interval = time;
            Restart();
        }

        public void Hide()
        {
            _timer.Stop();
            if (Bar.Visibility != Visibility.Visible || _hiding)
            {
                return;
            }

            _hiding = true;
            Motion.FadeOut(Bar, () =>
            {
                if (_hiding)
                {
                    _hiding = false;
                    Bar.Visibility = Visibility.Collapsed;
                }
            }, 120);
        }

        private void Restart()
        {
            _timer.Stop();
            if (Bar.Visibility == Visibility.Visible && !_hiding && !Bar.IsMouseOver && !Bar.IsKeyboardFocusWithin)
            {
                _timer.Start();
            }
        }
    }

    /// <summary>A sticky note on the board: opens on Enter or a click, ticks off with Space; drag it to move it.</summary>
    private sealed class NoteCard : Border
    {
        public NoteCard(BoardItem item)
        {
            Item = item;
            Tag = item; // the drag lab and the drop targets find notes by their item
        }

        public BoardItem Item { get; }

        /// <summary>Its reminder group (<see cref="ReminderGroup"/>) when drawn: its look changes when that does.</summary>
        public int Group { get; init; }

        /// <summary>The search its text is highlighted for.</summary>
        public string Query { get; set; } = string.Empty;

        public TextBlock Text { get; set; } = null!;

        /// <summary>The text the card shows: the start of the note (or a search snippet), cut to an excerpt.</summary>
        public string Shown { get; set; } = string.Empty;

        /// <summary>The excerpt leaves part of the note out.</summary>
        public bool Cut { get; set; }

        /// <summary>Its text has been highlighted (made of runs) at least once.</summary>
        public bool HasRuns { get; set; }

        public FrameworkElement ReadMore { get; set; } = null!;

        /// <summary>A reminder's time label, kept up to date by the clock.</summary>
        public TextBlock? DueText { get; set; }

        public Action? Open { get; set; }

        public Action? ToggleDone { get; set; }

        /// <summary>The copy / delete / more buttons in the top-right corner.</summary>
        public FrameworkElement? Actions { get; set; }

        /// <summary>Darkens the note while the mouse button is down on it.</summary>
        public Border? PressLayer { get; set; }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer(NoteCard owner) : FrameworkElementAutomationPeer(owner), IInvokeProvider, IToggleProvider
        {
            public ToggleState ToggleState => owner.Item.Done ? ToggleState.On : ToggleState.Off;

            public override object GetPattern(PatternInterface patternInterface) =>
                patternInterface is PatternInterface.Invoke or PatternInterface.Toggle ? this : base.GetPattern(patternInterface);

            public void Invoke() => owner.Open?.Invoke();

            public void Toggle() => owner.ToggleDone?.Invoke();

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

            protected override string GetClassNameCore() => nameof(NoteCard);

            protected override bool IsKeyboardFocusableCore() => true;
        }
    }
}
