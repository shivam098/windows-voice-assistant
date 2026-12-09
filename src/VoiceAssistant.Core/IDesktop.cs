namespace VoiceAssistant.Core;

/// <summary>A top-level window identity. Handle values can be reused by Windows, so the process ID is also compared.</summary>
public sealed record WindowRef(nint Handle, int ProcessId, string ProcessName, string Title)
{
    /// <summary>The desktop or the taskbar: like no app window at all, nothing there takes text except renaming an icon.</summary>
    public bool IsShell { get; init; }

    public bool SameWindow(WindowRef? other) => other is not null && other.Handle == Handle && other.ProcessId == ProcessId;
}

/// <summary>What became of typed text (see <see cref="IDesktop.TypeText"/>).</summary>
public enum TypeOutcome
{
    /// <summary>The app read the pasted text.</summary>
    Taken,

    /// <summary>Nothing read the pasted text in time, so it went nowhere.</summary>
    NotTaken,

    /// <summary>Can't tell: typed as keystrokes, or pasted without tracking because the clipboard couldn't be used that way.</summary>
    Unknown,
}

/// <param name="Waited">How long the app took to read the text (<see cref="TypeOutcome.Taken"/>), or how long it was given (<see cref="TypeOutcome.NotTaken"/>).</param>
public readonly record struct TypeResult(TypeOutcome Outcome, TimeSpan Waited = default)
{
    public static TypeResult Unknown => new(TypeOutcome.Unknown);
}

public sealed record DesktopResult(bool Success, string Message, WindowRef? Window = null)
{
    public static DesktopResult Ok(string message, WindowRef? window = null) => new(true, message, window);

    public static DesktopResult Fail(string message) => new(false, message);
}

public sealed record TextTargetResult(bool Success, string Message, bool? HasTrailingText = null, bool? FocusIsEditable = null);

/// <summary>
/// The focused control: its accessible name (“Search”, possibly empty), whether it takes text, and whether it is part of
/// a web page. In a browser anything outside the page is the browser's own address, search or find bar.
/// <see cref="AddressBar"/>: recognised as a browser's address bar by the control itself, in browsers the app doesn't
/// know too.
/// </summary>
public sealed record FocusInfo(string Name, bool Editable, bool InPage, bool AddressBar = false);

/// <summary>
/// The focused field's text before the cursor. <see cref="CaretKnown"/> is false when only the whole text could be read
/// (the cursor is then assumed to be at the end); <see cref="HasSelection"/> when text is selected (edits are refused,
/// since typing would replace the selection); <see cref="Editable"/> false for read-only text (pages, terminal output).
/// </summary>
public sealed record CaretText(string Before, bool CaretKnown, bool HasSelection = false, bool Editable = true);

public enum FieldCheck
{
    /// <summary>Positively confirmed not to be a password field.</summary>
    Safe,
    Password,

    /// <summary>The foreground window runs as administrator; Windows silently drops synthesized input to it.</summary>
    Elevated,

    /// <summary>Accessibility query failed or timed out; treat as unsafe.</summary>
    Unknown,

    /// <summary>
    /// Nothing that takes text has focus: the desktop, the taskbar, or a list, button or link. Ctrl+Win dictation files the
    /// dictation on the idea board instead of typing it.
    /// </summary>
    NotText,
}

/// <summary>Operating-system side effects. Implemented with Win32/UI Automation in the app; faked in tests.</summary>
public interface IDesktop
{
    WindowRef? GetForegroundWindow();

    /// <summary>
    /// Opens or activates the app. With <paramref name="newWindow"/>, an already-running app with
    /// <see cref="AppEntry.NewWindowKeys"/> gets a fresh window. A successful result with a null
    /// <see cref="DesktopResult.Window"/> means the launch was requested but the window couldn't be identified.
    /// </summary>
    Task<DesktopResult> OpenOrActivateAsync(AppEntry app, bool newWindow, CancellationToken cancellationToken);

    /// <summary>Verifies the focused control can receive text and, for profiles with a <see cref="AppEntry.TextArea"/>, focuses it.</summary>
    Task<TextTargetResult> PrepareTextTargetAsync(WindowRef window, AppEntry? profile, CancellationToken cancellationToken);

    /// <summary>Finds an edit box named like "search" in the window and focuses it.</summary>
    Task<TextTargetResult> FocusSearchBoxAsync(WindowRef window, CancellationToken cancellationToken);

    FieldCheck CheckFocusedField();

    /// <summary>True if the focused text field already ends in a non-space character (so dictation needs a leading space); null if unknown.</summary>
    bool? FocusedTextEndsWithNonWhitespace();

    /// <summary>
    /// Types the text at the cursor and says whether the app took it. Pasting can tell: <see cref="TypeOutcome.Taken"/>
    /// once the app reads the text, <see cref="TypeOutcome.NotTaken"/> if nothing reads it in time. Keystrokes can't
    /// (<see cref="TypeOutcome.Unknown"/>).
    /// </summary>
    TypeResult TypeText(string text);

    /// <summary>
    /// The app's own name for messages (“Google Chrome”, from the program file), or null if unknown. Never the window
    /// title: titles hold document names and email subjects.
    /// </summary>
    string? GetAppName(WindowRef window) => null;

    void PressKeys(string chord);

    void Backspace(int count);

    /// <summary>
    /// The focused text field's text before the cursor (at most the last few thousand characters), so spoken edits
    /// can find words and sentences. Null if the field's text can't be read.
    /// </summary>
    CaretText? ReadTextBeforeCaret() => null;

    /// <summary>Presses the chord <paramref name="count"/> times (arrow keys for edits).</summary>
    void PressKeysRepeated(string chord, int count)
    {
        for (var i = 0; i < count; i++)
        {
            PressKeys(chord);
        }
    }

    // Navigation (tabs, clicking by name, choosing a text box). Platforms that can't do one report it unsupported.

    /// <summary>The window's bounds in screen pixels, for “on the left / right” hints.</summary>
    ScreenRect? GetWindowRect(WindowRef window) => null;

    /// <summary>Named, enabled, visible elements the user could click (buttons, links, tabs, list/tree/menu items).</summary>
    Task<IReadOnlyList<UiElement>> ListClickableAsync(WindowRef window, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UiElement>>([]);

    /// <summary>Visible, enabled, non-password text boxes in the window.</summary>
    Task<IReadOnlyList<UiElement>> ListTextBoxesAsync(WindowRef window, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UiElement>>([]);

    /// <summary>Tabs of every open browser window, front-most window first, in tab-strip order.</summary>
    Task<IReadOnlyList<BrowserTab>> ListTabsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BrowserTab>>([]);

    /// <summary>Brings the tab's window to the front, selects the tab, and verifies it is the active tab.</summary>
    Task<DesktopResult> SelectTabAsync(BrowserTab tab, CancellationToken cancellationToken) =>
        Task.FromResult(DesktopResult.Fail("Switching tabs isn't supported here."));

    /// <summary>Activates the element: invoke / select / toggle / expand, falling back to a real click on its centre.</summary>
    Task<DesktopResult> ClickAsync(UiElement element, CancellationToken cancellationToken) =>
        Task.FromResult(DesktopResult.Fail("Clicking isn't supported here."));

    /// <summary>Focuses the text box and verifies the focus landed in it.</summary>
    Task<TextTargetResult> FocusTextBoxAsync(UiElement box, CancellationToken cancellationToken) =>
        Task.FromResult(new TextTargetResult(false, "Choosing a text box isn't supported here."));

    // The AI brain (docs/design/ai-brain.md): the open windows, bringing one to the front, opening web pages.

    /// <summary>Top-level app windows (not the assistant's own), front-most first.</summary>
    Task<IReadOnlyList<DesktopWindow>> ListWindowsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DesktopWindow>>([]);

    /// <summary>Restores the window if minimized, brings it to the front and verifies it is there.</summary>
    Task<DesktopResult> ActivateWindowAsync(WindowRef window, CancellationToken cancellationToken) =>
        Task.FromResult(DesktopResult.Fail("Switching windows isn't supported here."));

    /// <summary>Opens an http(s) page in the default browser; the result's window is the browser when it came to the front.</summary>
    Task<DesktopResult> OpenUrlAsync(Uri url, CancellationToken cancellationToken) =>
        Task.FromResult(DesktopResult.Fail("Opening web pages isn't supported here."));

    /// <summary>What has the keyboard focus in the front window, for the brain's typing and Enter checks; null if unknown.</summary>
    FocusInfo? DescribeFocus() => null;

    /// <summary>
    /// A window where text or keys run as a command (terminals, the Run box, launchers, File Explorer): the AI brain never
    /// types or presses keys there. Platforms add what they recognise beyond <see cref="BrainSafety.IsCommandWindow"/>.
    /// </summary>
    bool IsCommandWindow(WindowRef window) => BrainSafety.IsCommandWindow(window);
}
