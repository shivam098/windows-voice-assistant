using VoiceAssistant.Board;

namespace VoiceAssistant.App.Tests;

/// <summary>Synthetic boards for the renders and layout checks (made-up notes only).</summary>
internal static class BoardScenes
{
    /// <summary>Monday 30 November 2026, 14:30 (+05:30).</summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 30, 14, 30, 0, TimeSpan.FromHours(5.5));

    /// <summary>About 150 words, as a long dictated idea would be.</summary>
    public const string LongIdea =
        "A voice-first recipe helper for the kitchen. You prop the laptop on the counter, say hey Jarvis, start the " +
        "pasta recipe, and it reads one step at a time, waiting until you say next or repeat that, so you never touch " +
        "the screen with floury hands. It could set timers by voice for each step, like boil the water for ten minutes, " +
        "and keep several running at once with names, so it can say the sauce timer is done while the pasta still has " +
        "four minutes. It should also convert amounts when you ask, for example how many grams is two cups of flour, and " +
        "scale the whole recipe for six people instead of four. Later it could keep a shopping list from the recipes you " +
        "plan for the week and send missing items to the to-do list, grouped by aisle, so the weekly shop takes half the time.";

    /// <summary>A realistic board: a long idea on top of Ideas, done notes, and reminders overdue, today and later.</summary>
    public static BoardStore Mixed(DateTimeOffset now)
    {
        var (board, at) = NewBoard(now);
        at(-5 * 24 * 60);
        board.Add(BoardList.Ideas, "Offline voice search for the photo library");
        at(-2 * 24 * 60);
        board.Add(BoardList.Ideas, "A voice game where kids guess animal sounds");
        at(-6 * 24 * 60);
        Done(board, board.Add(BoardList.Ideas, "Sticky note colours for each list"));
        at(-60);
        board.Add(BoardList.Ideas, LongIdea);

        at(-3 * 24 * 60);
        board.Add(BoardList.Brainstorm, "Names for the kitchen timer: Simmer, Ding, Pot Watch");
        at(-24 * 60);
        board.Add(BoardList.Brainstorm, "Pricing tiers: free, plus and family");

        at(-4 * 24 * 60);
        board.Add(BoardList.Todo, "Book a table for Friday dinner");
        Done(board, board.Add(BoardList.Todo, "Buy milk"));
        at(-2 * 24 * 60);
        board.Add(BoardList.Todo, "Reply to the design review comments");
        at(-3 * 60);
        board.Add(BoardList.Todo, "Renew passport");

        at(-2 * 24 * 60);
        board.Add(BoardList.Reminders, "Water the plants", Day(now, -1, 18));
        board.Add(BoardList.Reminders, "Buy a gift for Meera");
        at(-5 * 60);
        board.Add(BoardList.Reminders, "Call the bank about the new card", Day(now, 0, 11));
        board.Add(BoardList.Reminders, "Call mom", Day(now, 0, 17));
        board.Add(BoardList.Reminders, "Pay rent", Day(now, 1, 9));
        board.Add(BoardList.Reminders, "Team lunch with the design crew", Day(now, 2, 13));
        Done(board, board.Add(BoardList.Reminders, "Submit the expense report", Day(now, 0, 10)));
        at(-10);
        board.Add(BoardList.Reminders, "Stretch break", now.AddMinutes(20));
        return board;
    }

    /// <summary>Nothing on the board yet.</summary>
    public static BoardStore Empty(DateTimeOffset now) => new(null, () => now);

    /// <summary>46 notes: enough that every list scrolls.</summary>
    public static BoardStore Many(DateTimeOffset now)
    {
        var (board, at) = NewBoard(now);
        string[] subjects = ["voice game", "photo search", "kitchen timer", "reading list", "travel plan", "budget sheet", "garden log", "bike repair", "team offsite", "birthday plan"];
        string[] angles = ["for kids", "with offline mode", "that works by voice", "for the weekend", "with a weekly summary"];
        var n = 0;
        foreach (var (list, count) in new[] { (BoardList.Ideas, 20), (BoardList.Brainstorm, 8), (BoardList.Todo, 12), (BoardList.Reminders, 6) })
        {
            for (var k = 0; k < count; k++, n++)
            {
                at(-(n * 97));
                var text = $"{subjects[n % subjects.Length]} {angles[n % angles.Length]}";
                if (list == BoardList.Reminders)
                {
                    board.Add(list, text, now.AddHours((k * 7) - 10));
                }
                else
                {
                    var item = board.Add(list, k % 3 == 0 ? $"{text}, and a longer second thought so the note takes two or three lines" : text);
                    if (k % 5 == 4)
                    {
                        Done(board, item);
                    }
                }
            }
        }

        return board;
    }

    private static (BoardStore Board, Action<int> At) NewBoard(DateTimeOffset now)
    {
        var clock = now;
        var board = new BoardStore(null, () => clock);
        return (board, minutes => clock = now.AddMinutes(minutes));
    }

    private static void Done(BoardStore board, BoardItem item) => board.SetDone(item.Id, true);

    private static DateTimeOffset Day(DateTimeOffset now, int days, int hour) =>
        new DateTimeOffset(now.Year, now.Month, now.Day, hour, 0, 0, now.Offset).AddDays(days);
}
