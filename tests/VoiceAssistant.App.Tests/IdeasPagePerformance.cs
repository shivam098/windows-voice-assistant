using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using VoiceAssistant.App.UI;
using VoiceAssistant.Board;
using Xunit.Abstractions;

namespace VoiceAssistant.App.Tests;

/// <summary>
/// How long the board takes to redraw at 100 and 500 notes and with one 20,000-character note, laid out offscreen at the
/// default window size. It prints the times and asserts nothing, so CI leaves it out; run it with
/// <c>dotnet test tests/VoiceAssistant.App.Tests -c Release --filter Category=Performance --logger "console;verbosity=detailed"</c>.
/// </summary>
public class IdeasPagePerformance(ITestOutputHelper output)
{
    static IdeasPagePerformance() => Motion.Suppressed = true;

    [Fact]
    [Trait("Category", "Performance")]
    public void Redraw_times()
    {
        var lines = new List<string>();
        Sta.Run(() =>
        {
            var size = PageRenderer.Default;
            foreach (var count in new[] { 100, 500 })
            {
                var now = BoardScenes.Now;
                var board = BoardScenes.Sized(count, now);
                IdeasPage page = null!;
                FrameworkElement host = null!;

                // The previous board's garbage is collected first, so collecting it isn't timed with this one.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                var build = Time(() => page = NewPage(board, () => now));
                var first = build + Time(() => host = PageRenderer.Host(page, size));
                var search = SearchBox(host);

                // Typing and then deleting a word: the time from a change of the search to the board laid out again.
                var typed = new List<double>();
                var split = new List<string>();
                foreach (var query in new[] { "v", "vo", "voi", "voic", "voice", "voic", "voi", "vo", "v", string.Empty })
                {
                    var redraw = Time(() =>
                    {
                        search.Text = query;
                        Flush(page);
                    });
                    var laid = Time(() => PageRenderer.Layout(host, size));
                    typed.Add(redraw + laid);
                    split.Add($"{redraw:0}+{laid:0}");
                }

                // The cost of a keystroke itself (before the board redraws).
                var keystroke = Time(() => search.Text = "v");
                Flush(page);
                search.Text = string.Empty;
                Flush(page);
                PageRenderer.Layout(host, size);

                var changed = new List<double>();
                foreach (var item in board.Items.Where(i => !i.Done).Take(5).ToList())
                {
                    changed.Add(Time(() =>
                    {
                        board.SetDone(item.Id, true);
                        Sta.DoEvents();
                        PageRenderer.Layout(host, size);
                    }));
                }

                var ticks = new List<double>();
                for (var k = 0; k < 5; k++)
                {
                    ticks.Add(Time(() =>
                    {
                        now = now.AddMinutes(1);
                        Tick(page);
                        Sta.DoEvents();
                        PageRenderer.Layout(host, size);
                    }));
                }

                // A note added by voice while another page shows: the board waits to draw until it shows again.
                page.DrawWhileHidden = false;
                var hidden = Time(() =>
                {
                    board.Add(BoardList.Ideas, "A note added while the board is hidden");
                    Sta.DoEvents();
                });

                lines.Add($"{count} notes: first draw {first:0} ms (building the cards {build:0} ms); a keystroke {keystroke:0.0} ms; search redraw median {Median(typed):0} ms (max {typed.Max():0}; each {string.Join(" ", split)}); a note ticked off median {Median(changed):0} ms; clock minute median {Median(ticks):0.0} ms; a change while hidden {hidden:0.0} ms");
            }

            {
                var now = BoardScenes.Now;
                var board = BoardScenes.Huge(now);
                var page = NewPage(board, () => now);
                var host = PageRenderer.Host(page, size);
                var search = SearchBox(host);
                var found = Time(() =>
                {
                    search.Text = "e";
                    Flush(page);
                    PageRenderer.Layout(host, size);
                });
                var cleared = Time(() =>
                {
                    search.Text = string.Empty;
                    Flush(page);
                    PageRenderer.Layout(host, size);
                });
                lines.Add($"one 20,000-character note: search “e” {found:0} ms; clearing it {cleared:0} ms");
            }
        });

        foreach (var line in lines)
        {
            output.WriteLine(line);
        }
    }

    private static IdeasPage NewPage(BoardStore board, Func<DateTimeOffset> clock) => new(board, clock) { DrawWhileHidden = true };

    /// <summary>Runs the search now (it otherwise waits for a pause in typing).</summary>
    private static void Flush(IdeasPage page) => page.FlushSearch();

    /// <summary>What the clock does.</summary>
    private static void Tick(IdeasPage page) => page.RefreshIfTimeMoved();

    private static System.Windows.Controls.TextBox SearchBox(DependencyObject root) =>
        PageRenderer.Descendants<System.Windows.Controls.TextBox>(root).First(b => AutomationProperties.GetName(b) == "Search notes");

    private static double Time(Action action)
    {
        var watch = Stopwatch.StartNew();
        action();
        return watch.Elapsed.TotalMilliseconds;
    }

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
    }
}
