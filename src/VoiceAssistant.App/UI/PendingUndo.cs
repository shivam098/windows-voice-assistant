using VoiceAssistant.Board;

namespace VoiceAssistant.App.UI;

/// <summary>
/// The notes the undo bar would put back. Deletes and clears made while the bar is up join it, so one Undo brings back
/// everything removed since the bar appeared, not only the last note.
/// </summary>
internal sealed class PendingUndo
{
    private readonly List<BoardItem> _notes = [];
    private int _deleted;
    private int _cleared;

    /// <summary>Each note as it was just before it went (its id, place, time and text).</summary>
    public IReadOnlyList<BoardItem> Notes => _notes;

    /// <summary>The note to give focus to once they're back: the first of those removed last.</summary>
    public string? Last { get; private set; }

    public bool IsEmpty => _notes.Count == 0;

    /// <summary>What the bar says: “Note deleted”, “3 notes deleted”, “2 done notes cleared”.</summary>
    public string Message => (_deleted, _cleared) switch
    {
        (0, 0) => string.Empty,
        (1, 0) => "Note deleted",
        (_, 0) => $"{_deleted} notes deleted",
        (0, 1) => "1 done note cleared",
        (0, _) => $"{_cleared} done notes cleared",
        _ => $"{_deleted + _cleared} notes deleted",
    };

    /// <summary>Adds notes just deleted (or, with <paramref name="cleared"/>, done notes just cleared).</summary>
    public void Add(IReadOnlyList<BoardItem> notes, bool cleared)
    {
        foreach (var note in notes)
        {
            var at = _notes.FindIndex(n => n.Id == note.Id);
            if (at >= 0)
            {
                _notes[at] = note; // already counted
                continue;
            }

            _notes.Add(note);
            if (cleared)
            {
                _cleared++;
            }
            else
            {
                _deleted++;
            }
        }

        if (notes.Count > 0)
        {
            Last = notes[0].Id;
        }
    }

    public void Clear()
    {
        _notes.Clear();
        _deleted = 0;
        _cleared = 0;
        Last = null;
    }
}
