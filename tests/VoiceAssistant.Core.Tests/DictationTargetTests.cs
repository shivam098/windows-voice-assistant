using VoiceAssistant.Board;
using VoiceAssistant.Core;

namespace VoiceAssistant.Core.Tests;

/// <summary>
/// Where dictated text goes (docs/specs/dictation.md, “Insertion”): Ctrl+Win dictation is typed only into the window where
/// it started, “Typed into …” names the app (never the window title), and text no app takes is kept, not lost.
/// </summary>
public class DictationTargetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 0, 8, 0, TimeSpan.FromHours(5.5));
    private static readonly WindowRef Notepad = new(10, 1, "Notepad", "Salary review.txt - Notepad");
    private static readonly WindowRef Chrome = new(20, 2, "chrome", "Bank statement - Google Chrome");
    private static readonly WindowRef Desktop = new(30, 3, "explorer", "Program Manager") { IsShell = true };
    private static readonly WindowRef Taskbar = new(31, 3, "explorer", string.Empty) { IsShell = true };

    private readonly DictationDesktop _desktop = new();
    private readonly BoardStore _board = new(null, () => Now);
    private readonly List<StatusUpdate> _statuses = [];
    private readonly List<string> _trace = [];
    private InteractionController _controller;

    public DictationTargetTests()
    {
        _controller = NewController(new ControllerOptions { WakeWordEnabled = false, PasteLastHotkey = "Alt+Shift+Z" });
    }

    private StatusUpdate Last => _statuses[^1];

    private Task Say(string text) => _controller.HandleTranscriptAsync(text, 0.9f);

    /// <summary>Ctrl+Win pressed: the host reads the window in front at that moment and passes it in.</summary>
    private void StartDictating() => _controller.BeginDictation(_desktop.Foreground);

    [Fact]
    public void Typed_into_names_the_apps_profile()
    {
        _controller.InsertDictation("Hello there.");
        Assert.Equal(["type:Hello there."], _desktop.Actions);
        Assert.Equal(StatusKind.Success, Last.Kind);
        Assert.Equal("Typed into Notepad.", Last.Message);
    }

    [Fact]
    public void Without_a_profile_typed_into_names_the_program()
    {
        _desktop.Foreground = Chrome;
        _controller.InsertDictation("Hello there.");
        Assert.Equal("Typed into Google Chrome.", Last.Message);
    }

    [Fact]
    public void Without_any_name_typed_into_names_the_process_never_the_title()
    {
        _desktop.Foreground = new WindowRef(40, 4, "acmewriter", "Layoff plan.docx - Acme Writer");
        _controller.InsertDictation("Hello there.");
        Assert.Equal("Typed into Acmewriter.", Last.Message);
        Assert.All(_statuses, s => Assert.DoesNotContain("Layoff", s.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Paste_last_says_where_it_typed()
    {
        _controller.InsertDictation("First draft.");
        _desktop.Foreground = Chrome;
        _controller.RepeatLastTranscript();
        Assert.Equal("type:First draft.", _desktop.Actions[^1]);
        Assert.Equal("Typed into Google Chrome.", Last.Message);
    }

    [Fact]
    public async Task Voice_typing_says_where_each_phrase_went()
    {
        await Say("Start typing.");
        await Say("Hello there.");
        Assert.Equal("type:Hello there.", _desktop.Actions[^1]);
        Assert.Equal("Typed into Notepad.", Last.Message);
    }

    [Fact]
    public void Log_lines_name_the_process_and_outcome_never_the_words_or_title()
    {
        _controller.InsertDictation("The merger closes on Friday.");
        Assert.Contains("dictation insert into notepad: taken in 12ms", _trace);
        Assert.All(_trace, t => Assert.DoesNotContain("merger", t, StringComparison.OrdinalIgnoreCase));
        Assert.All(_trace, t => Assert.DoesNotContain("Salary", t, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Dictation_is_typed_when_its_window_is_still_in_front()
    {
        StartDictating();
        _controller.InsertDictation("Hello there.");
        Assert.Equal(["type:Hello there."], _desktop.Actions);
        Assert.Null(_controller.UntypedText);
        Assert.Equal("Typed into Notepad.", Last.Message);
    }

    [Fact]
    public void The_start_window_is_the_one_given_when_the_keys_were_pressed()
    {
        // Ctrl+Win was pressed in Notepad; by the time the busy queue starts the recording, Chrome is in front.
        _desktop.Foreground = Chrome;
        _controller.BeginDictation(Notepad);
        _desktop.Foreground = Notepad;
        _controller.InsertDictation("Hello there.");
        Assert.Equal(["type:Hello there."], _desktop.Actions);
        Assert.Equal("Typed into Notepad.", Last.Message);
    }

    [Fact]
    public void Switching_windows_while_dictating_keeps_the_text_for_paste_last()
    {
        StartDictating();
        _desktop.Foreground = Chrome;
        _controller.InsertDictation("The quarterly numbers look fine.");

        Assert.Empty(_desktop.Actions);
        Assert.Empty(_board.Items);
        Assert.Equal("The quarterly numbers look fine.", _controller.UntypedText);
        Assert.Equal("The quarterly numbers look fine.", _controller.LastTranscript);
        Assert.Equal(StatusKind.Warning, Last.Kind);
        Assert.Equal("You switched windows, so I didn't type it. Press Alt+Shift+Z to paste it.", Last.Message);
        Assert.Contains("dictation insert into notepad: window changed (now chrome)", _trace);

        // “Paste last dictation” then types it where the cursor is now.
        _controller.RepeatLastTranscript();
        Assert.Equal(["type:The quarterly numbers look fine."], _desktop.Actions);
    }

    [Fact]
    public void Kept_dictation_is_added_to_earlier_text_that_was_not_typed()
    {
        StartDictating();
        _desktop.Foreground = Chrome;
        _controller.InsertDictation("First idea.");
        _desktop.Foreground = Notepad;
        StartDictating();
        _desktop.Foreground = Chrome;
        _controller.InsertDictation("Second idea.");

        Assert.Empty(_desktop.Actions);
        Assert.Equal("First idea. Second idea.", _controller.UntypedText);
        Assert.Equal("Second idea.", _controller.LastTranscript);
    }

    [Fact]
    public void Without_a_paste_last_hotkey_the_message_names_the_menu_item()
    {
        _controller = NewController(new ControllerOptions { WakeWordEnabled = false });
        StartDictating();
        _desktop.Foreground = Chrome;
        _controller.InsertDictation("Hello there.");
        Assert.Equal("You switched windows, so I didn't type it. Choose Paste last dictation in the tray menu to paste it.", Last.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Starting_with_no_app_window_saves_to_the_board_even_if_one_is_in_front_at_the_end(bool startOnDesktop)
    {
        // The 10 Dec 2026 incident: dictating a thought with nowhere to type, meant for the board.
        _desktop.Foreground = startOnDesktop ? Desktop : null;
        StartDictating();
        _desktop.Foreground = Notepad;
        _controller.InsertDictation("A voice game where kids guess animal sounds.");

        Assert.Empty(_desktop.Actions);
        var item = Assert.Single(_board.Items);
        Assert.Equal(BoardList.Ideas, item.List);
        Assert.Equal(StatusKind.Success, Last.Kind);
        Assert.StartsWith("No text box when you started, so I saved it. Added to Ideas", Last.Message, StringComparison.Ordinal);
        Assert.Equal("A voice game where kids guess animal sounds.", _controller.LastTranscript);
        Assert.Null(_controller.UntypedText);
        Assert.Contains("board add Ideas (no text box at start)", _trace);
    }

    [Fact]
    public void Without_a_board_starting_with_no_app_window_keeps_the_text_for_paste_last()
    {
        _controller.Board = null;
        _desktop.Foreground = null;
        StartDictating();
        _desktop.Foreground = Notepad;
        _controller.InsertDictation("Hello there.");

        Assert.Empty(_desktop.Actions);
        Assert.Equal("Hello there.", _controller.UntypedText);
        Assert.Equal("Hello there.", _controller.LastTranscript);
        Assert.StartsWith("You switched windows", Last.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Starting_and_finishing_with_nowhere_to_type_saves_to_the_board(bool startOnDesktop, bool finishOnTaskbar)
    {
        // No window is this app's own window or none at all; the desktop and the taskbar count as no window too.
        _desktop.Foreground = startOnDesktop ? Desktop : null;
        StartDictating();
        _desktop.Foreground = finishOnTaskbar ? Taskbar : null;
        _desktop.Field = FieldCheck.NotText;
        _controller.InsertDictation("A voice game where kids guess animal sounds.");

        var item = Assert.Single(_board.Items);
        Assert.Equal(BoardList.Ideas, item.List);
        Assert.StartsWith("No text box, so I saved it.", Last.Message, StringComparison.Ordinal);
        Assert.Empty(_desktop.Actions);
    }

    [Fact]
    public void Dictation_nothing_takes_is_saved_on_the_board()
    {
        _desktop.Outcome = TypeOutcome.NotTaken;
        StartDictating();
        _controller.InsertDictation("A voice game where kids guess animal sounds.");

        Assert.Equal(["type:A voice game where kids guess animal sounds."], _desktop.Actions);
        var item = Assert.Single(_board.Items);
        Assert.Equal(BoardList.Ideas, item.List);
        Assert.Equal("A voice game where kids guess animal sounds", item.Text);
        Assert.Equal(StatusKind.Success, Last.Kind);
        Assert.StartsWith("Nothing took the text, so I saved it. Added to Ideas", Last.Message, StringComparison.Ordinal);
        Assert.Equal("A voice game where kids guess animal sounds.", _controller.LastTranscript);
        Assert.Contains("dictation insert into notepad: not taken after 3000ms", _trace);
        Assert.Contains("board add Ideas (not taken)", _trace);
    }

    [Fact]
    public void Dictation_stops_at_the_first_line_nothing_takes_and_saves_all_of_it()
    {
        _desktop.Outcomes.Enqueue(TypeOutcome.Taken);
        _desktop.Outcomes.Enqueue(TypeOutcome.NotTaken);
        _controller.InsertDictation("First line new line second line new line third line");

        Assert.Equal(["type:First line", "keys:Enter", "type:Second line"], _desktop.Actions);
        Assert.Equal("First line Second line Third line", Assert.Single(_board.Items).Text);
        Assert.StartsWith("Only part of the text went in, so I saved all of it.", Last.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_board_dictation_nothing_takes_is_kept_for_paste_last()
    {
        _controller.Board = null;
        _desktop.Outcome = TypeOutcome.NotTaken;
        _controller.InsertDictation("Hello there.");

        Assert.Equal("Hello there.", _controller.UntypedText);
        Assert.Equal("Hello there.", _controller.LastTranscript);
        Assert.Equal(StatusKind.Warning, Last.Kind);
        Assert.EndsWith("Click in a text box, then press Alt+Shift+Z to paste it.", Last.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Paste_last_that_nothing_takes_says_so_and_files_nothing()
    {
        _controller.InsertDictation("Hello there.");
        _desktop.Outcome = TypeOutcome.NotTaken;
        _controller.RepeatLastTranscript();

        Assert.Empty(_board.Items);
        Assert.Equal(StatusKind.Warning, Last.Kind);
        Assert.Equal("Nothing took the text. Click in a text box and try again.", Last.Message);
        Assert.Equal("Hello there.", _controller.LastTranscript);
        Assert.Null(_controller.UntypedText);
    }

    [Fact]
    public async Task Voice_typing_that_nothing_takes_keeps_the_text_and_stops_typing()
    {
        await Say("Start typing.");
        _desktop.Outcome = TypeOutcome.NotTaken;
        await Say("Meet at noon.");

        Assert.Equal("Meet at noon.", _controller.UntypedText);
        Assert.Equal(InteractionMode.Command, _controller.Mode);
        Assert.Equal(StatusKind.Warning, Last.Kind);
        Assert.StartsWith("Nothing took the text, so I stopped typing.", Last.Message, StringComparison.Ordinal);
        Assert.Empty(_board.Items);
    }

    [Fact]
    public void A_paste_that_cannot_be_confirmed_is_reported_as_typed()
    {
        _desktop.Outcome = TypeOutcome.Unknown;
        _controller.InsertDictation("Hello there.");

        Assert.Empty(_board.Items);
        Assert.Equal("Typed into Notepad.", Last.Message);
        Assert.Contains("dictation insert into notepad: typed, not confirmed", _trace);
    }

    [Fact]
    public void Dictation_naming_a_list_is_filed_even_after_switching_windows()
    {
        StartDictating();
        _desktop.Foreground = Chrome;
        _controller.InsertDictation("Add to my ideas, a voice game for kids.");

        Assert.Equal("A voice game for kids", Assert.Single(_board.Items).Text);
        Assert.Empty(_desktop.Actions);
        Assert.Null(_controller.UntypedText);
        Assert.Equal(StatusKind.Success, Last.Kind);
    }

    [Fact]
    public void A_cancelled_dictation_forgets_its_window()
    {
        StartDictating();
        _controller.EndDictation();
        _desktop.Foreground = Chrome;
        _controller.InsertDictation("Hello there.");

        Assert.Equal(["type:Hello there."], _desktop.Actions);
        Assert.Equal("Typed into Google Chrome.", Last.Message);
    }

    [Fact]
    public void The_start_window_never_holds_back_paste_last_or_a_later_dictation()
    {
        _controller.InsertDictation("Hello there.");
        _desktop.Actions.Clear();

        // Alt+Shift+Z while a dictation records types where the cursor is.
        StartDictating();
        _desktop.Foreground = Chrome;
        _controller.RepeatLastTranscript();
        Assert.Equal(["type:Hello there."], _desktop.Actions);

        // That dictation is kept (its window changed); the next one isn't held to its window.
        _controller.InsertDictation("Second.");
        Assert.Equal(["type:Hello there."], _desktop.Actions);
        _controller.InsertDictation("Third.");
        Assert.Equal("type:Third.", _desktop.Actions[^1]);
    }

    [Fact]
    public async Task Voice_typing_is_not_held_to_the_dictation_window()
    {
        StartDictating();
        _desktop.Foreground = Chrome;
        await Say("Start typing.");
        await Say("Hello there.");
        Assert.Equal("type:Hello there.", _desktop.Actions[^1]);
    }

    private InteractionController NewController(ControllerOptions options)
    {
        var controller = new InteractionController(
            _desktop,
            new AppCatalog([new AppEntry { Name = "Notepad", Launch = "notepad.exe", ProcessNames = ["Notepad"], SubmitKeys = string.Empty, NewLineKeys = "Enter" }]),
            new CommandParser { BoardClock = () => Now },
            options)
        {
            Board = _board,
        };
        controller.Status += _statuses.Add;
        controller.Trace += _trace.Add;
        controller.SetListening(true);
        return controller;
    }

    private sealed class DictationDesktop : IDesktop
    {
        public List<string> Actions { get; } = [];

        public WindowRef? Foreground { get; set; } = Notepad;

        public FieldCheck Field { get; set; } = FieldCheck.Safe;

        /// <summary>What happens to each paste in turn; then <see cref="Outcome"/>.</summary>
        public Queue<TypeOutcome> Outcomes { get; } = new();

        public TypeOutcome Outcome { get; set; } = TypeOutcome.Taken;

        public WindowRef? GetForegroundWindow() => Foreground;

        public string? GetAppName(WindowRef window) => window.ProcessName == "chrome" ? "Google Chrome" : null;

        public Task<DesktopResult> OpenOrActivateAsync(AppEntry app, bool newWindow, CancellationToken cancellationToken) =>
            Task.FromResult(DesktopResult.Fail("no"));

        public Task<TextTargetResult> PrepareTextTargetAsync(WindowRef window, AppEntry? profile, CancellationToken cancellationToken) =>
            Task.FromResult(new TextTargetResult(true, string.Empty, false, true));

        public Task<TextTargetResult> FocusSearchBoxAsync(WindowRef window, CancellationToken cancellationToken) =>
            Task.FromResult(new TextTargetResult(false, "no"));

        public FieldCheck CheckFocusedField() => Field;

        public bool? FocusedTextEndsWithNonWhitespace() => false;

        public TypeResult TypeText(string text)
        {
            Actions.Add($"type:{text}");
            var outcome = Outcomes.Count > 0 ? Outcomes.Dequeue() : Outcome;
            return new TypeResult(outcome, TimeSpan.FromMilliseconds(outcome == TypeOutcome.NotTaken ? 3000 : 12));
        }

        public void PressKeys(string chord) => Actions.Add($"keys:{chord}");

        public void Backspace(int count) => Actions.Add($"backspace:{count}");
    }
}
