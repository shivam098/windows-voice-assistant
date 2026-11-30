using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VoiceAssistant.App.UI;
using VoiceAssistant.Board;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace VoiceAssistant.App.Tests;

/// <summary>
/// The idea board page, laid out offscreen at the window's default and minimum sizes with synthetic boards. Each test
/// saves PNGs of what it checks (renders/ in the test output, and the IDEA_BOARD_RENDERS folder when set).
/// </summary>
public class IdeasPageTests
{
    static IdeasPageTests() => Motion.Suppressed = true;

    [Fact]
    public void A_long_note_is_cut_short_and_the_rest_of_its_list_stays_in_view()
    {
        Sta.Run(() =>
        {
            foreach (var (size, name) in new[] { (PageRenderer.Default, "mixed-default"), (PageRenderer.Minimum, "mixed-minimum") })
            {
                var (_, host, _) = Show(BoardScenes.Mixed(BoardScenes.Now), size);
                PageRenderer.Save(host, name);

                var ideas = Notes(host, BoardList.Ideas).Where(n => !n.Item.Done).ToList();
                Assert.StartsWith("A voice-first recipe helper", ideas[0].Item.Text);
                Assert.InRange(ideas[0].Card.ActualHeight, 1, 170);
                var second = ideas[1].Card;
                var scroll = Ancestor<ScrollViewer>(second);
                var box = second.TransformToAncestor(scroll).TransformBounds(new Rect(second.RenderSize));
                Assert.True(box.Top >= 0 && box.Bottom <= scroll.ViewportHeight + 0.5, $"{name}: the second idea is at {box.Top:0}-{box.Bottom:0}, outside the list's {scroll.ViewportHeight:0} px view");
            }
        });
    }

    [Fact]
    public void Lists_with_notes_get_the_room_and_a_full_board_fits_the_default_window()
    {
        Sta.Run(() =>
        {
            // Only Ideas has notes (like a board that's just getting started).
            var (_, host, _) = Show(IdeasOnly(), PageRenderer.Default);
            PageRenderer.Save(host, "ideas-only-default");
            PageRenderer.Save(Show(IdeasOnly(), PageRenderer.Minimum).Host, "ideas-only-minimum");
            var widths = Enum.GetValues<BoardList>().Select(l => Column(host, l).ActualWidth).ToArray();
            Assert.All(widths[1..], w => Assert.True(widths[0] > w * 1.4, $"Ideas is {widths[0]:0} px, an empty list {w:0} px"));
            Assert.All(widths, w => Assert.True(w >= 184));

            var (_, full, _) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            Assert.Equal(0, BoardScroll(full).ScrollableWidth);
            Assert.All(Enum.GetValues<BoardList>(), l => Assert.True(Column(full, l).ActualWidth >= 216));

            // At the minimum size the board scrolls sideways rather than squeeze the lists.
            var (_, small, _) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Minimum);
            Assert.True(BoardScroll(small).ScrollableWidth > 0);
            Assert.All(Enum.GetValues<BoardList>(), l => Assert.True(Column(small, l).ActualWidth >= 216));
            BoardScroll(small).ScrollToRightEnd();
            PageRenderer.Save(small, "mixed-minimum-scrolled-right");
        });

        // One list with notes, three empty: the full list gets the most room; on a wide window every column stops at
        // its widest (a readable measure) and the rest stays free; too narrow, every column keeps its minimum.
        (double, double, double)[] oneFull = [(216, 432, 1), (184, 264, 0.6), (184, 264, 0.6), (184, 264, 0.6)];
        var widths = IdeasPage.ColumnWidths(1000, oneFull);
        Assert.Equal(1000, widths.Sum(), 3);
        Assert.All(widths[1..], w => Assert.InRange(w, 184, widths[0] - 1));
        Assert.Equal([432, 264, 264, 264], IdeasPage.ColumnWidths(2000, oneFull));
        Assert.Equal([216, 216, 216], IdeasPage.ColumnWidths(500, [(216, 432, 1), (216, 432, 1), (216, 432, 1)]));
    }

    [Fact]
    public void Add_boxes_keep_their_names_and_Enter_adds_a_note()
    {
        Sta.Run(() =>
        {
            var (_, host, board) = Show(BoardScenes.Empty(BoardScenes.Now), PageRenderer.Default);
            PageRenderer.Save(host, "empty-default");
            var boxes = Named<System.Windows.Controls.TextBox>(host);
            foreach (var list in new[] { "Ideas", "Brainstorm", "To-do", "Reminders" })
            {
                Assert.Contains("Add to " + list, boxes.Keys);
            }

            Type(boxes["Add to Ideas"], "AppLab idea one");
            Type(boxes["Add to Reminders"], "AppLab stretch in 1 minute");
            Sta.DoEvents();
            Assert.Contains(board.Items, i => i is { List: BoardList.Ideas, Text: "AppLab idea one" });
            Assert.Contains(board.Items, i => i.List == BoardList.Reminders && i.Text == "AppLab stretch" && i.Due == BoardScenes.Now.AddMinutes(1));

            var (_, small, _) = Show(BoardScenes.Empty(BoardScenes.Now), PageRenderer.Minimum);
            PageRenderer.Save(small, "empty-minimum");

            // Typing a reminder says when it will pop up.
            var (_, typing, _) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            Named<System.Windows.Controls.TextBox>(typing)["Add to Reminders"].Text = "Call the plumber tomorrow 5 pm";
            PageRenderer.Save(typing, "add-reminder-preview");
            Assert.Contains(PageRenderer.Descendants<TextBlock>(typing), t => t.Text == "Pops up tomorrow 5:00 PM." && Shown(t));
        });
    }

    [Fact]
    public void Search_filters_every_list_and_says_when_nothing_matches()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            var search = Named<System.Windows.Controls.TextBox>(host)["Search notes"];

            // It waits for a pause in typing, then filters.
            search.Text = "timer";
            Sta.DoEvents();
            Assert.Equal(board.Items.Count, AllNotes(host).Count(n => Shown(n.Card)));
            Sta.Pump(400);
            PageRenderer.Save(host, "search-results");
            var found = AllNotes(host).Where(n => Shown(n.Card)).ToList();
            Assert.Equal(2, found.Count);
            Assert.All(found, n => Assert.Contains("timer", n.Item.Text, StringComparison.OrdinalIgnoreCase));

            // Highlighted in place: the text keeps its place on the card, above “Read more”.
            var idea = found.Single(n => n.Item.Text.StartsWith("A voice-first", StringComparison.Ordinal)).Card;
            var more = PageRenderer.Descendants<ButtonBase>(idea).Single(b => b.Content is "Read more");
            var body = (System.Windows.Controls.Panel)VisualTreeHelper.GetParent(more);
            Assert.Equal(1, body.Children.IndexOf(more));
            Assert.Contains(((TextBlock)body.Children[0]).Inlines, i => i is System.Windows.Documents.Run { Text: "timer", Background: not null });

            search.Text = "zebra crossing";
            page.FlushSearch();
            PageRenderer.Save(host, "search-none");
            Assert.Contains(PageRenderer.Descendants<TextBlock>(host), t => t.Text == "No notes match “zebra crossing”." && Shown(t));

            // Unusual text never breaks the search (culture-aware matching could match a ligature or an emoji
            // sequence shorter than the word typed).
            board.Add(BoardList.Ideas, "Improve the review work\uFB02ow");
            board.Add(BoardList.Ideas, "Happy birthday \u2764");
            Sta.DoEvents();
            foreach (var query in new[] { "workflow", "\u2764\uFE0F", "ow" })
            {
                search.Text = query;
                page.FlushSearch();
            }

            // A very long note: only an excerpt (more than a card can show) is highlighted, not all of it.
            board.Add(BoardList.Brainstorm, string.Join(' ', Enumerable.Repeat(BoardScenes.LongIdea, 30)));
            Sta.DoEvents();
            search.Text = "e";
            page.FlushSearch();
            Assert.InRange(PageRenderer.Descendants<TextBlock>(host).Max(t => t.Inlines.Count), 20, 400);

            Press(search, Key.Escape);
            Sta.DoEvents();
            Assert.Equal(string.Empty, search.Text);
            Assert.Equal(board.Items.Count, AllNotes(host).Count(n => Shown(n.Card)));
        });
    }

    [Fact]
    public void A_note_opens_in_the_panel_and_its_edits_are_kept()
    {
        Sta.Run(() =>
        {
            foreach (var (size, name) in new[] { (PageRenderer.Default, "panel-long-idea"), (PageRenderer.Minimum, "panel-long-idea-minimum") })
            {
                var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), size);
                var idea = board.Items.Single(i => i.Text.StartsWith("A voice-first", StringComparison.Ordinal));
                page.OpenNote(idea.Id, focusEditor: false);
                Sta.DoEvents();
                PageRenderer.Save(host, name);

                // The board makes room for the panel: it's cut off on the right (and fades there), and the note's list
                // is in full view.
                Assert.True(Shown(Fade(host, "RightFade")), $"{name}: no fade where the board is cut off");
                Assert.False(Shown(Fade(host, "LeftFade")));
                AssertListInView(host, BoardList.Ideas);

                var editor = Named<System.Windows.Controls.TextBox>(host)["Note text"];
                Assert.True(Shown(editor));
                Assert.Equal(idea.Text, editor.Text);
                if (size == PageRenderer.Default)
                {
                    // Room to read: the long note gets a tall editor, and its details (done, list) stay in view below.
                    Assert.True(editor.ActualHeight >= 250, $"the editor is {editor.ActualHeight:0} px tall");
                    var lists = Named<System.Windows.Controls.RadioButton>(host)["Reminders"];
                    var paneScroll = Ancestor<ScrollViewer>(lists);
                    Assert.True(lists.TransformToAncestor(paneScroll).TransformBounds(new Rect(lists.RenderSize)).Bottom <= paneScroll.ViewportHeight + 0.5);
                }

                editor.Text += " It could also read the recipe out loud";
                Press(editor, Key.Escape); // closes the panel, saving the text
                Sta.DoEvents();
                Assert.EndsWith("read the recipe out loud", board.Items.Single(i => i.Id == idea.Id).Text);
                Assert.False(Shown(editor));
            }
        });
    }

    [Fact]
    public void A_reminder_time_can_be_changed_the_way_you_say_it()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            var bank = board.Items.Single(i => i.Text == "Call the bank about the new card");
            page.OpenNote(bank.Id, focusEditor: false);
            Sta.DoEvents();
            PageRenderer.Save(host, "panel-reminder");
            AssertListInView(host, BoardList.Reminders);
            Assert.True(Shown(Fade(host, "LeftFade")));
            Assert.False(Shown(Fade(host, "RightFade")));

            var time = Named<System.Windows.Controls.TextBox>(host)["Change the reminder time"];
            time.Text = "tomorrow 5 pm";
            Sta.DoEvents();
            PageRenderer.Save(host, "panel-reminder-new-time");
            Press(time, Key.Enter);
            Sta.DoEvents();
            var moved = board.Items.Single(i => i.Id == bank.Id);
            Assert.Equal(new DateTimeOffset(2026, 12, 1, 17, 0, 0, BoardScenes.Now.Offset), moved.Due);
            Assert.False(moved.Notified);
        });
    }

    [Fact]
    public void Keys_open_tick_and_delete_a_note_and_undo_puts_it_back()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            Border Card(string text) => AllNotes(host).Single(n => n.Item.Text == text).Card;

            Press(Card("Renew passport"), Key.Space);
            Sta.DoEvents();
            Assert.True(board.Items.Single(i => i.Text == "Renew passport").Done);

            Press(Card("Renew passport"), Key.Enter);
            Sta.DoEvents();
            Assert.Equal("Renew passport", Named<System.Windows.Controls.TextBox>(host)["Note text"].Text);
            Press(Named<System.Windows.Controls.TextBox>(host)["Note text"], Key.Escape);
            Sta.DoEvents();

            var before = board.Items.Single(i => i.Text == "Book a table for Friday dinner");
            Press(Card(before.Text), Key.Delete);
            Sta.DoEvents();
            Assert.DoesNotContain(board.Items, i => i.Id == before.Id);
            PageRenderer.Save(host, "undo-bar");
            var undo = Named<System.Windows.Controls.Button>(host)["Undo"];
            Assert.True(Shown(undo));
            undo.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Sta.DoEvents();
            Assert.Equal(before, board.Items.Single(i => i.Id == before.Id));

            // The panel's Delete: the note goes, and the panel with it.
            page.OpenNote(before.Id, focusEditor: false);
            Sta.DoEvents();
            Named<System.Windows.Controls.Button>(host)["Delete note"].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Sta.DoEvents();
            Assert.DoesNotContain(board.Items, i => i.Id == before.Id);
            Assert.False(Shown(Named<System.Windows.Controls.TextBox>(host)["Note text"]));
            Assert.True(Shown(Bar(host, "Note deleted")));
        });
    }

    [Fact]
    public void A_held_key_acts_once_and_one_undo_brings_back_everything_removed_while_its_bar_is_up()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            Border Card(string text) => AllNotes(host).Single(n => n.Item.Text == text).Card;
            var renew = board.Items.Single(i => i.Text == "Renew passport");

            // Delete, held: the first press deletes; the repeats (on the next note, which now has the focus) don't.
            Press(Card("Renew passport"), Key.Delete);
            Sta.DoEvents();
            Press(Card("Reply to the design review comments"), Key.Delete, repeat: true);
            Press(Card("Reply to the design review comments"), Key.Delete, repeat: true);
            Sta.DoEvents();
            Assert.DoesNotContain(board.Items, i => i.Id == renew.Id);
            Assert.Contains(board.Items, i => i.Text == "Reply to the design review comments");

            // Space, held: one note ticked off, not the next.
            Press(Card("Reply to the design review comments"), Key.Space);
            Sta.DoEvents();
            Press(Card("Book a table for Friday dinner"), Key.Space, repeat: true);
            Sta.DoEvents();
            Assert.True(board.Items.Single(i => i.Text == "Reply to the design review comments").Done);
            Assert.False(board.Items.Single(i => i.Text == "Book a table for Friday dinner").Done);
            var expected = board.Items.Append(renew).OrderBy(i => i.Id).ToList();

            // More deletes and a clear while the bar is up join the same undo.
            Press(Card("Book a table for Friday dinner"), Key.Delete);
            Sta.DoEvents();
            Assert.True(Shown(Bar(host, "2 notes deleted")));
            Named<System.Windows.Controls.Button>(host)["Clear done notes in To-do"].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Sta.DoEvents();
            Assert.DoesNotContain(board.Items, i => i.List == BoardList.Todo);
            Assert.True(Shown(Bar(host, "4 notes deleted")));

            // Notices (a copy, or a copy that failed) never take the undo away.
            var copied = new List<string>();
            page.SetClipboard = copied.Add;
            ClickCardAction(Card("Pay rent"), "Copy text (Ctrl+C)");
            Assert.Equal(["Pay rent"], copied);
            Assert.True(Shown(Bar(host, "Copied")));
            page.SetClipboard = _ => throw new System.Runtime.InteropServices.ExternalException("in use");
            ClickCardAction(Card("Pay rent"), "Copy text (Ctrl+C)");
            Assert.True(Shown(Bar(host, "Couldn't copy: another app is using the clipboard. Try again.")));
            Assert.True(Shown(Bar(host, "4 notes deleted")));
            PageRenderer.Save(host, "undo-bar-with-notice");

            Named<System.Windows.Controls.Button>(host)["Undo"].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Sta.DoEvents();
            Assert.Equal(expected, board.Items.OrderBy(i => i.Id).ToList());
        });
    }

    [Fact]
    public void Done_notes_can_be_cleared_from_the_keyboard()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);

            // “Clear” is a Tab stop of its own, not inside a list of notes (one Tab stop, arrows inside).
            var clear = Named<System.Windows.Controls.Button>(host)["Clear done notes in To-do"];
            Assert.True(Shown(clear) && clear.Focusable && clear.IsTabStop);
            for (DependencyObject? node = clear; node is not null; node = VisualTreeHelper.GetParent(node))
            {
                Assert.NotEqual(KeyboardNavigationMode.Once, KeyboardNavigation.GetTabNavigation(node));
            }

            // And in the menu of every note in a list with done notes.
            static bool Offers(System.Windows.Controls.ContextMenu menu) => menu.Items.OfType<MenuItem>().Any(m => (string)m.Header == "Clear done notes");
            Assert.False(Offers(page.MenuFor(board.Items.Single(i => i.Text == "Pricing tiers: free, plus and family"))));
            var menu = page.MenuFor(board.Items.Single(i => i.Text == "Renew passport"));
            Assert.True(Offers(menu));
            menu.Items.OfType<MenuItem>().Single(m => (string)m.Header == "Clear done notes").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Sta.DoEvents();
            Assert.DoesNotContain(board.Items, i => i is { List: BoardList.Todo, Done: true });
            Assert.True(Shown(Bar(host, "1 done note cleared")));
        });
    }

    [Fact]
    public void The_panel_editor_keeps_its_cursor_when_the_note_is_saved()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            var mom = board.Items.Single(i => i.Text == "Call mom");
            page.OpenNote(mom.Id, focusEditor: false);
            Sta.DoEvents();
            var editor = Named<System.Windows.Controls.TextBox>(host)["Note text"];

            // Typed with a space at the end, then away (Alt+Tab): saved tidied, the editor left as it was.
            editor.Text = "Call mom and dad ";
            editor.CaretIndex = editor.Text.Length;
            editor.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, editor, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
            Sta.DoEvents();
            Assert.Equal("Call mom and dad", board.Items.Single(i => i.Id == mom.Id).Text);
            Assert.Equal("Call mom and dad ", editor.Text);
            Assert.Equal(editor.Text.Length, editor.CaretIndex);

            // Changed elsewhere (by voice) meanwhile: the new text, with the cursor and selection where they were.
            editor.Select(5, 3);
            board.SetText(mom.Id, "Call mom and dad tonight");
            Sta.DoEvents();
            Assert.Equal("Call mom and dad tonight", editor.Text);
            Assert.Equal((5, 3), (editor.SelectionStart, editor.SelectionLength));
        });
    }

    [Fact]
    public void A_reminder_time_that_has_passed_is_called_out()
    {
        Sta.Run(() =>
        {
            const string passed = "That time has passed, so it would pop up right away.";
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);

            // 14:30: “today 9 am” has gone.
            Named<System.Windows.Controls.TextBox>(host)["Add to Reminders"].Text = "Water the lawn today 9 am";
            var mom = board.Items.Single(i => i.Text == "Call mom");
            page.OpenNote(mom.Id, focusEditor: false);
            Sta.DoEvents();
            Named<System.Windows.Controls.TextBox>(host)["Change the reminder time"].Text = "today 9 am";
            PageRenderer.Save(host, "reminder-time-passed");
            var hints = PageRenderer.Descendants<TextBlock>(host).Where(t => t.Text == passed && Shown(t)).ToList();
            Assert.Equal(2, hints.Count);
            Assert.All(hints, h => Assert.Same(Theme.Danger, h.Foreground));

            // Still yours to set.
            Press(Named<System.Windows.Controls.TextBox>(host)["Change the reminder time"], Key.Enter);
            Sta.DoEvents();
            Assert.Equal(new DateTimeOffset(2026, 11, 30, 9, 0, 0, BoardScenes.Now.Offset), board.Items.Single(i => i.Id == mom.Id).Due);
        });
    }

    [Fact]
    public void The_board_fades_where_it_is_cut_off()
    {
        Sta.Run(() =>
        {
            var (_, wide, _) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            Assert.False(Shown(Fade(wide, "LeftFade")));
            Assert.False(Shown(Fade(wide, "RightFade")));

            var (_, host, _) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Minimum);
            var board = BoardScroll(host);
            Assert.False(Shown(Fade(host, "LeftFade")));
            Assert.True(Shown(Fade(host, "RightFade")));
            Assert.All(new[] { "LeftFade", "RightFade" }, f => Assert.False(Fade(host, f).IsHitTestVisible));

            board.ScrollToHorizontalOffset(board.ScrollableWidth / 2);
            PageRenderer.Save(host, "mixed-minimum-scrolled-middle");
            Assert.True(Shown(Fade(host, "LeftFade")));
            Assert.True(Shown(Fade(host, "RightFade")));

            board.ScrollToRightEnd();
            PageRenderer.Layout(host, PageRenderer.Minimum);
            Assert.True(Shown(Fade(host, "LeftFade")));
            Assert.False(Shown(Fade(host, "RightFade")));
        });
    }

    [Fact]
    public void The_clock_moves_reminder_times_on_without_redrawing_the_board()
    {
        Sta.Run(() =>
        {
            var now = BoardScenes.Now;
            var (page, host, _) = Show(BoardScenes.Mixed(now), PageRenderer.Default, () => now);
            var cards = AllNotes(host).Select(n => n.Card).ToList();
            Border Stretch() => AllNotes(host).Single(n => n.Item.Text == "Stretch break").Card;
            Assert.Contains(PageRenderer.Descendants<TextBlock>(Stretch()), t => t.Text == "In 20 min");

            now = now.AddMinutes(5);
            page.RefreshIfTimeMoved();
            Sta.DoEvents();
            Assert.Contains(PageRenderer.Descendants<TextBlock>(Stretch()), t => t.Text == "In 15 min");
            Assert.Equal(cards, AllNotes(host).Select(n => n.Card).ToList()); // the same cards: nothing was redrawn

            // Due now: it moves to Overdue (that redraws), and only its card is new.
            now = now.AddMinutes(16);
            page.RefreshIfTimeMoved();
            Sta.DoEvents();
            Assert.Contains(PageRenderer.Descendants<TextBlock>(Stretch()), t => t.Text == "Today 2:50 PM");
            Assert.DoesNotContain(Stretch(), cards);
            Assert.Equal(cards.Count - 1, AllNotes(host).Count(n => cards.Contains(n.Card)));
        });
    }

    [Fact]
    public void Every_button_has_a_name_a_screen_reader_can_say()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            void Check(string state)
            {
                PageRenderer.Layout(host, PageRenderer.Default);
                var buttons = PageRenderer.Descendants<ButtonBase>(host).Where(b => !IsUnder<System.Windows.Controls.Primitives.ScrollBar>(b)).ToList();
                Assert.NotEmpty(buttons);
                foreach (var button in buttons)
                {
                    var name = UIElementAutomationPeer.CreatePeerForElement(button).GetName();
                    Assert.False(string.IsNullOrWhiteSpace(name), $"{state}: a {button.GetType().Name} ({button.Content}) has no name");
                    Assert.False(name.Any(c => c is >= '\uE000' and <= '\uF8FF'), $"{state}: “{name}” is an icon glyph");
                }
            }

            Check("the board");

            // The panel on an overdue reminder (its snooze shows), the undo bar and a notice.
            page.OpenNote(board.Items.Single(i => i.Text == "Water the plants").Id, focusEditor: false);
            Press(AllNotes(host).Single(n => n.Item.Text == "Renew passport").Card, Key.Delete);
            Sta.DoEvents();
            ClickCardAction(AllNotes(host).Single(n => n.Item.Text == "Pay rent").Card, "Copy text (Ctrl+C)");
            Check("the panel");

            Named<System.Windows.Controls.Button>(host)["Voice phrases"].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Sta.DoEvents();
            Check("the voice phrases");
        });
    }

    [Fact]
    public void A_redraw_leaves_the_notes_that_did_not_change_in_place()
    {
        Sta.Run(() =>
        {
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            var renew = board.Items.Single(i => i.Text == "Renew passport");
            var cards = AllNotes(host).Where(n => n.Item.Id != renew.Id).Select(n => n.Card).ToList();

            // A card taken out of the board and put back loses its inherited font on the way (and its layout with it).
            var moved = new HashSet<Border>();
            var font = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(System.Windows.Documents.TextElement.FontFamilyProperty, typeof(Border));
            foreach (var card in cards)
            {
                font.AddValueChanged(card, (sender, _) => moved.Add((Border)sender!));
            }

            board.SetDone(renew.Id, true);
            Sta.DoEvents();
            var search = Named<System.Windows.Controls.TextBox>(host)["Search notes"];
            search.Text = "voice";
            page.FlushSearch();
            search.Text = string.Empty;
            board.Add(BoardList.Todo, "Water the lawn");
            Sta.DoEvents();
            PageRenderer.Layout(host, PageRenderer.Default);

            Assert.Empty(moved);
            var now = AllNotes(host).Select(n => n.Card).ToHashSet();
            Assert.All(cards, c => Assert.Contains(c, now));
        });
    }

    [Fact]
    public void Reconcile_moves_only_the_children_that_must_move()
    {
        Sta.Run(() =>
        {
            var panel = new WatchedPanel();
            var e = "abcde".ToDictionary(c => c, c => (UIElement)new Border { Name = c.ToString() });
            void To(string order, params string[] changes)
            {
                panel.Changes.Clear();
                IdeasPage.Reconcile(panel, order.Select(c => e[c]).ToList());
                Assert.Equal(order, string.Concat(panel.Children.Cast<FrameworkElement>().Select(c => c.Name)));
                Assert.Equal(changes, panel.Changes);
            }

            To("abcd", "+a", "+b", "+c", "+d");
            To("abcd");
            To("bcda", "-a", "+a"); // one note to the bottom: only it moves
            To("ebda", "-c", "+e");
            To("aebd", "-a", "+a");
            To("dcba", "-e", "-b", "-a", "+c", "+b", "+a");
        });
    }

    private sealed class WatchedPanel : StackPanel
    {
        public List<string> Changes { get; } = [];

        protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
        {
            base.OnVisualChildrenChanged(visualAdded, visualRemoved);
            if (visualRemoved is FrameworkElement removed)
            {
                Changes.Add("-" + removed.Name);
            }

            if (visualAdded is FrameworkElement added)
            {
                Changes.Add("+" + added.Name);
            }
        }
    }

    [Fact]
    public void Other_states_render()
    {
        Sta.Run(() =>
        {
            // Many notes: every list scrolls on its own.
            var (_, many, _) = Show(BoardScenes.Many(BoardScenes.Now), PageRenderer.Default);
            PageRenderer.Save(many, "many-default");
            Ancestor<ScrollViewer>(Notes(many, BoardList.Ideas)[0].Card).ScrollToVerticalOffset(420);
            PageRenderer.Save(many, "many-scrolled");

            // Dragging a note between two to-dos: the drop line and the list's outline; and a note under the pointer.
            var (page, host, board) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            page.ShowDropTarget(BoardList.Todo, 1);
            var hovered = AllNotes(host).Single(n => n.Item.Text == "Pricing tiers: free, plus and family").Card;
            hovered.RaiseEvent(new System.Windows.Input.MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
            PageRenderer.Save(host, "drag-and-hover");

            // The voice phrases panel.
            var (_, phrases, _) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Default);
            Named<System.Windows.Controls.Button>(phrases)["Voice phrases"].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Sta.DoEvents();
            PageRenderer.Save(phrases, "voice-phrases");

            // A note's menu (drawn on its own; menus open in a window of their own).
            var menu = page.MenuFor(board.Items.Single(i => i.Text == "Renew passport"));
            PageRenderer.SaveAlone(menu, "menu");

            // “Show my reminders” on a narrow window: the board scrolls to the list and outlines it.
            var (narrowPage, narrow, _) = Show(BoardScenes.Mixed(BoardScenes.Now), PageRenderer.Minimum);
            narrowPage.Highlight(BoardList.Reminders);
            PageRenderer.Layout(narrow, PageRenderer.Minimum);
            PageRenderer.Save(narrow, "show-my-reminders-minimum");
            var reminders = Column(narrow, BoardList.Reminders);
            var boardView = BoardScroll(narrow);
            var seen = reminders.TransformToAncestor(boardView).TransformBounds(new Rect(reminders.RenderSize));
            Assert.True(seen.Left >= -0.5 && seen.Right <= boardView.ViewportWidth + 0.5, $"Reminders is at {seen.Left:0}-{seen.Right:0} of {boardView.ViewportWidth:0}");
        });
    }

    [Fact]
    public void Secondary_text_is_readable_on_every_note_colour()
    {
        foreach (var list in Enum.GetValues<BoardList>())
        {
            var paper = Theme.ListColours[list];
            foreach (var (name, ink) in new[] { ("ink", Theme.ListInk[list]), ("muted", Theme.Muted), ("accent", Theme.Accent), ("text", Theme.Text) })
            {
                Assert.True(Contrast(ink, paper) >= 4.5, $"{name} on {list}: {Contrast(ink, paper):0.00}");
            }
        }

        foreach (var (name, fore, back) in new[]
        {
            ("overdue chip", System.Windows.Media.Brushes.White, Theme.Danger),
            ("danger on reminders", Theme.Danger, Theme.ListColours[BoardList.Reminders]),
            ("overdue jump", Theme.Danger, Theme.DangerSoft),
            ("warning", Theme.Warning, Theme.Background),
            ("passed time on the page", Theme.Danger, Theme.Background),
            ("passed time in the panel", Theme.Danger, Theme.Card),
            ("done note", Theme.Muted, Theme.DoneCard),
            ("muted on the page", Theme.Muted, Theme.Background),
            ("search match", Theme.Text, Theme.SearchMatch),
        })
        {
            Assert.True(Contrast(fore, back) >= 4.5, $"{name}: {Contrast(fore, back):0.00}");
        }
    }

    // ---- helpers ----

    private static (IdeasPage Page, FrameworkElement Host, BoardStore Board) Show(BoardStore board, Size size, Func<DateTimeOffset>? clock = null)
    {
        // Offscreen the page never counts as visible; and the tests never touch the real clipboard.
        var page = new IdeasPage(board, clock ?? (() => BoardScenes.Now)) { DrawWhileHidden = true, SetClipboard = _ => { } };
        return (page, PageRenderer.Host(page, size), board);
    }

    private static BoardStore IdeasOnly()
    {
        var now = BoardScenes.Now;
        var board = new BoardStore(null, () => now);
        board.Add(BoardList.Ideas, "Offline voice search for the photo library");
        board.Add(BoardList.Ideas, "A voice game where kids guess animal sounds");
        board.Add(BoardList.Ideas, BoardScenes.LongIdea);
        return board;
    }

    private static List<(Border Card, BoardItem Item)> AllNotes(DependencyObject root) =>
        PageRenderer.Descendants<Border>(root).Where(b => b.Tag is BoardItem).Select(b => (b, (BoardItem)b.Tag)).ToList();

    private static List<(Border Card, BoardItem Item)> Notes(DependencyObject root, BoardList list) =>
        AllNotes(root).Where(n => n.Item.List == list).ToList();

    /// <summary>A list's column: the border around its title, add box and notes.</summary>
    private static FrameworkElement Column(DependencyObject root, BoardList list) =>
        Ancestor<Border>(Named<System.Windows.Controls.TextBox>(root)["Add to " + Theme.ListName(list)]);

    private static ScrollViewer BoardScroll(DependencyObject root) =>
        PageRenderer.Descendants<ScrollViewer>(root).First(s => s.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled && s.HorizontalScrollBarVisibility == ScrollBarVisibility.Auto);

    private static Dictionary<string, T> Named<T>(DependencyObject root)
        where T : DependencyObject =>
        PageRenderer.Descendants<T>(root).Where(e => AutomationProperties.GetName(e) is { Length: > 0 }).GroupBy(AutomationProperties.GetName).ToDictionary(g => g.Key, g => g.First());

    private static T Ancestor<T>(DependencyObject node)
        where T : DependencyObject
    {
        for (var parent = VisualTreeHelper.GetParent(node); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is T match)
            {
                return match;
            }
        }

        throw new InvalidOperationException($"no {typeof(T).Name} above {node}");
    }

    /// <summary>Visible on the page (offscreen, IsVisible is always false, so the Visibility chain is checked).</summary>
    private static bool Shown(DependencyObject node)
    {
        for (var at = node; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is UIElement { Visibility: not Visibility.Visible })
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsUnder<T>(DependencyObject node)
        where T : DependencyObject
    {
        for (var parent = VisualTreeHelper.GetParent(node); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is T)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The message in a floating bar at the bottom of the board (“Note deleted”, “Copied”).</summary>
    private static TextBlock Bar(DependencyObject root, string message) =>
        PageRenderer.Descendants<TextBlock>(root).Single(t => t.Text == message);

    /// <summary>The soft edge drawn where the board is cut off (“LeftFade”, “RightFade”).</summary>
    private static System.Windows.Shapes.Rectangle Fade(DependencyObject root, string name) =>
        PageRenderer.Descendants<System.Windows.Shapes.Rectangle>(root).Single(r => r.Name == name);

    /// <summary>A list's whole column is in the board's view, and clear of the fade on a side where the board is cut off.</summary>
    private static void AssertListInView(DependencyObject root, BoardList list)
    {
        var column = Column(root, list);
        var board = BoardScroll(root);
        var box = column.TransformToAncestor(board).TransformBounds(new Rect(column.RenderSize));
        Assert.True(box.Left >= -0.5 && box.Right <= board.ViewportWidth + 0.5, $"{list} is at {box.Left:0}-{box.Right:0} of {board.ViewportWidth:0}");
        var fade = Fade(root, "LeftFade").Width;
        Assert.True(!Shown(Fade(root, "LeftFade")) || box.Left >= fade - 0.5, $"{list} starts at {box.Left:0}, under the left fade");
        Assert.True(!Shown(Fade(root, "RightFade")) || box.Right <= board.ViewportWidth - fade + 0.5, $"{list} ends at {box.Right:0}, under the right fade");
    }

    /// <summary>Clicks one of a note's quick actions (shown on hover).</summary>
    private static void ClickCardAction(Border card, string name)
    {
        PageRenderer.Descendants<ButtonBase>(card).Single(b => AutomationProperties.GetName(b) == name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Sta.DoEvents();
    }

    private static void Type(System.Windows.Controls.TextBox box, string text)
    {
        box.Text = text;
        Press(box, Key.Enter);
    }

    /// <summary>
    /// A key press as the input system raises it: the tunnelling preview, then the bubbling event. With
    /// <paramref name="repeat"/>, the repeats Windows sends while a key is held down.
    /// </summary>
    private static void Press(UIElement target, Key key, bool repeat = false)
    {
        var source = new FakeSource();
        System.Windows.Input.KeyEventArgs Args(RoutedEvent routed)
        {
            var args = new System.Windows.Input.KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = routed };
            if (repeat)
            {
                // Only the input system sets it (internally).
                var set = typeof(System.Windows.Input.KeyEventArgs).GetMethod("SetRepeat", BindingFlags.Instance | BindingFlags.NonPublic);
                if (set is not null)
                {
                    set.Invoke(args, [true]);
                }
                else
                {
                    typeof(System.Windows.Input.KeyEventArgs).GetField("_isRepeat", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(args, true);
                }

                Assert.True(args.IsRepeat);
            }

            return args;
        }

        var preview = Args(Keyboard.PreviewKeyDownEvent);
        target.RaiseEvent(preview);
        if (!preview.Handled)
        {
            target.RaiseEvent(Args(Keyboard.KeyDownEvent));
        }
    }

    private static double Contrast(System.Windows.Media.Brush a, System.Windows.Media.Brush b)
    {
        static double Channel(byte v) => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : Math.Pow(((v / 255.0) + 0.055) / 1.055, 2.4);
        static double Luminance(System.Windows.Media.Color c) => (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));

        var (x, y) = (Luminance(((SolidColorBrush)a).Color), Luminance(((SolidColorBrush)b).Color));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>Key events need a presentation source; offscreen there is none, so this stands in.</summary>
    private sealed class FakeSource : PresentationSource
    {
        public override Visual RootVisual { get; set; } = null!;

        public override bool IsDisposed => false;

        protected override CompositionTarget GetCompositionTargetCore() => null!;
    }
}
