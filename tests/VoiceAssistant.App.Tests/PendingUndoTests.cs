using VoiceAssistant.App.UI;
using VoiceAssistant.Board;

namespace VoiceAssistant.App.Tests;

public class PendingUndoTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 14, 30, 0, TimeSpan.FromHours(5.5));

    [Fact]
    public void Says_what_one_undo_brings_back()
    {
        var pending = new PendingUndo();
        Assert.True(pending.IsEmpty);

        pending.Add([Note("a")], cleared: false);
        Assert.Equal("Note deleted", pending.Message);
        pending.Add([Note("b")], cleared: false);
        pending.Add([Note("c")], cleared: false);
        Assert.Equal("3 notes deleted", pending.Message);

        var cleared = new PendingUndo();
        cleared.Add([Note("d", done: true)], cleared: true);
        Assert.Equal("1 done note cleared", cleared.Message);
        cleared.Add([Note("e", done: true), Note("f", done: true)], cleared: true);
        Assert.Equal("3 done notes cleared", cleared.Message);

        // A clear and a delete together are all deleted notes.
        cleared.Add([Note("g")], cleared: false);
        Assert.Equal("4 notes deleted", cleared.Message);
    }

    [Fact]
    public void Keeps_every_note_once_and_the_last_to_focus()
    {
        var pending = new PendingUndo();
        var a = Note("a");
        pending.Add([a], cleared: false);
        pending.Add([Note("b", done: true), Note("c", done: true)], cleared: true);
        Assert.Equal("b", pending.Last);

        // The same note again (it can't normally go twice) is counted once, as it was last.
        var moved = a with { List = BoardList.Todo };
        pending.Add([moved], cleared: false);
        Assert.Equal(["a", "b", "c"], pending.Notes.Select(n => n.Id));
        Assert.Equal(moved, pending.Notes[0]);
        Assert.Equal("3 notes deleted", pending.Message);
        Assert.Equal("a", pending.Last);

        pending.Clear();
        Assert.True(pending.IsEmpty);
        Assert.Null(pending.Last);
        Assert.Equal(string.Empty, pending.Message);
    }

    private static BoardItem Note(string id, bool done = false) =>
        new() { Id = id, List = BoardList.Ideas, Text = "Note " + id, Created = At, Done = done };
}
