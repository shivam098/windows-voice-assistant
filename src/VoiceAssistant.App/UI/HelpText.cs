namespace VoiceAssistant.App.UI;

/// <summary>Everything the user can say, grouped. Shown on the Help page (searchable) and kept in one place.</summary>
internal static class HelpText
{
    /// <summary>What to say to fill the idea board (also the board page's “Voice phrases” panel).</summary>
    public static readonly string[] BoardPhrases =
    [
        "Tap Ctrl+Win: “Add to my ideas, a voice game for kids”, tap again → filed on the board, not typed",
        "Ctrl+Win dictation with no text box in focus (desktop, a list) → saved on the board: a task with a time → Reminders, “I have to …” / “buy milk” → To-do, else Ideas",
        "“Add renew passport to my to-do list” · “Add to brainstorming, pricing ideas”",
        "“Hey Jarvis, remind me to call mom tomorrow at 5 pm” → a reminder pops up then",
        "“Hey Jarvis, note down that the demo needs subtitles” → Ideas",
        "“Hey Jarvis, show my ideas / reminders / to-do list / board”",
        "“Hey Jarvis, mark renew passport as done”",
        "Times: in 10 minutes · in an hour · tonight · tomorrow at 9 · on Friday at 10 am · next Monday",
    ];

    public static readonly IReadOnlyList<(string Title, string[] Lines)> Sections =
    [
        ("Dictate anywhere", [
            "Tap Ctrl+Win (press and let go) → recording starts; no need to hold the keys",
            "Speak: the pill shows your voice level and your words as you say them",
            "Tap Ctrl+Win again → “Transcribing…”, then the text is typed where your cursor is, and the pill says which app got it",
            "The text goes only to the window you started in: switched windows? Alt+Shift+Z pastes it where you are",
            "No text box (when you start or finish), or nothing took the text → it's saved on the idea board instead",
            "Ctrl+Win+Space works the same as Ctrl+Win",
            "Esc → cancel  ·  Alt+Shift+Z → paste the last dictation again",
            "Say “comma”, “question mark”, “new line”; “um/uh” are removed",
            "“…scratch that…” drops the phrase before it",
            "Alt+Shift+H → Hindi + English (typed in Roman letters); press again for English",
        ]),
        ("Idea board", [
            .. BoardPhrases,
            "On the Idea board page: Ctrl+F searches every list · click a note (or Enter) to read and edit it · Delete removes it and Undo brings it back",
        ]),
        ("Voice commands (start with “Hey Jarvis”)", [
            "“Open Notepad” · “Open Chrome” · “Open GitHub Copilot” · “Switch to Chrome”",
            "“Start typing” (Notepad: the document; Copilot: the message box)",
            "“Go to the search box” · “Go to the address bar” · “Search for weather in Bangalore”",
            "“Open instagram.com” · “Open github.com in a new tab” → opens the page in the browser you're using",
            "“New tab”, “Refresh”, “Copy”, “Paste”, “Undo”, “Save”",
            "“Go back” / “Previous page” · “Go forward” / “Next page” · “Go up” (File Explorer)",
            "“Press enter / tab / escape / down …”",
            "“Pause listening”",
        ]),
        ("While typing (red pill): pause briefly before each command", [
            "“Send” / “Search” · “Scratch that” · “Clear box” · “New line” · “Stop typing”",
            "“Delete the last 3 words / sentence / line / paragraph”",
            "“Delete the word very” · “Replace the word Monday with Tuesday”",
            "“Hey Jarvis, add to my ideas, …” files a note and typing carries on",
        ]),
        ("Navigate (after “Hey Jarvis”)", [
            "“Go to the first tab” · “Go to the YouTube tab”",
            "“Click New on the left” · “Click Library” · “Select Bibhash Morang” (chat lists)",
            "“Start typing in YouTube” · “Start typing in the message box”",
            "“Show numbers” → say a number · “Hide numbers”",
            "Delete / merge / sign out / pay → say “yes” to confirm",
        ]),
        ("Ask for anything: the AI brain (Settings › AI brain › Download, runs on this PC)", [
            "“Open the MrBeast video on YouTube” → switches to that window and clicks the video",
            "“Mute the video” · “Play the second video” · “Maximize this window”",
            "“What's the weather in Bangalore?” · “Find a pasta recipe on YouTube” → opens the results",
            "“Open Instagram in a new tab” → opens instagram.com in a new tab of the browser you're using",
            "“Reply thanks to Rahul on WhatsApp” → types it, then asks “Send it?” → say “yes”",
            "“How are you?” · “Tell me a joke” → answered on the pill",
            "Start each request with “Hey Jarvis” · it asks for “yes” before sending, deleting or closing anything · Esc stops it",
        ]),
    ];
}
