# Acceptance tests

Scenarios every platform must pass on real apps. “Expected” is what the user sees; the pill wording may differ per
platform. Windows automation: `VoiceAssistant.exe --self-test <script> <out>` (see `src/VoiceAssistant.App/SelfTest.cs`);
navigation scenarios run with `tests/NavigationLab/run.ps1`.

## Modes and wake word

| # | Steps | Expected |
|---|---|---|
| M1 | Standby; say “open notepad” | Nothing opens; pill: “Say ‘Hey Jarvis’ first” |
| M2 | Say “Hey Jarvis” | Tone; pill blue “Listening for a command” |
| M3 | “Hey Jarvis, open Notepad” | A **new** Notepad window opens (an existing document is untouched) |
| M4 | Wait 30 s after the last command | Back to Standby |
| M5 | Say something random in Standby | Nothing happens, no message |
| M6 | “Hey Jarvis, pause listening” | Microphone off; pill grey |

## Dictation

| # | Steps | Expected |
|---|---|---|
| D1 | Cursor in a text box; tap Ctrl+Win, say “um so the demo is ready comma can you check it question mark”, tap Ctrl+Win again | “So the demo is ready, can you check it?” inserted |
| D2 | Tap Ctrl+Win, let go of the keys and speak for 20 s, then tap again | Level meter moves and words appear in the pill while speaking; “Transcribing…” after the second tap; full text inserted |
| D3 | Press Ctrl+Win plus another key (system shortcut, e.g. Ctrl+Win+D) | The recording that press started is discarded |
| D4 | Tap Ctrl+Win, speak, press Esc | Cancelled; nothing inserted |
| D4b | Hold Ctrl+Win for 3 s while speaking, release, keep speaking, tap Ctrl+Win | Releasing does not stop the recording; everything said is inserted after the tap |
| D4c | Tap Ctrl+Win+Space, speak, tap Ctrl+Win+Space | Same as Ctrl+Win; no space typed |
| D5 | Clipboard holds X; dictate with Ctrl+Win | Text inserted; pill says “Typed into …” (the app's name, never the window title); clipboard is X again; item not in clipboard history |
| D6 | Switch on Hindi + English; dictate “kal ki meeting reschedule kar do” | Roman-script Hinglish inserted; pill shows HI + EN |
| D7 | Password field focused; dictate | Refused with a message; nothing typed |
| D8 | Tray › Dictation language › Hindi + English — accurate; dictate the same phrase | Live preview still updates; text typed by the accurate model (log `model=hinglish-accurate`); pill shows HI + EN · accurate; Alt+Shift+H toggles English ↔ accurate |
| D9 | While typing: “delete the last two words”, “replace the word Monday with Tuesday”, “delete the word noon”, “delete the last sentence” | Exactly that text changes; typing continues at the end (`tests/EditingLab`) |
| D10 | Cursor in a text box; tap Ctrl+Win, speak, click another window, tap Ctrl+Win | Nothing typed anywhere; pill: “You switched windows, so I didn't type it. Press Alt+Shift+Z to paste it.”; Alt+Shift+Z in a text box pastes it; tray › Copy text that wasn't typed has it |
| D11 | Focus on something that takes no paste (a slider); Ctrl+Win dictation | Pill: “Pasting…”, then after about 3 s: “Nothing took the text, so I saved it. Added to Ideas: …”; Alt+Shift+Z still pastes it |
| D12 | Nothing takes a paste; press Alt+Shift+Z | “Nothing took the text. Click in a text box and try again.”; nothing filed on the board |
| D13 | Clipboard holds X; the app reads the paste 1.5 s after Ctrl+V (much later than the old 350 ms restore) | The app gets the dictated text, not X; the paste counts as taken; clipboard is X again afterwards |
| D14 | Desktop (or the Voice Assistant window) in front; tap Ctrl+Win, speak, click into an app's text box, tap Ctrl+Win | Nothing typed; pill: “No text box when you started, so I saved it. Added to …”; Alt+Shift+Z pastes it |

`tests/DictationLab/run.ps1` covers D1, D10 (with its Alt+Shift+Z) and D11, plus B15's list window (the lab numbers its
own checks D1–D5); the rules are also covered by unit tests (`DictationTargetTests`, including D14). The real-clipboard
tests in `tests/VoiceAssistant.App.Tests` (`Category=Clipboard`, CI only) cover D5's restore and history exclusion,
D11's 3 s wait and D13, with a reader thread standing in for the app.

## Voice typing

| # | Steps | Expected |
|---|---|---|
| T1 | “Hey Jarvis, open GitHub Copilot and start typing”; “fix the failing test”; “send” | Typed into the message box; Enter pressed; back to Command mode |
| T2 | While typing: “please send me the logs” | Typed, not sent |
| T3 | While typing: “scratch that” | Last phrase removed |
| T4 | While typing, click another window, keep talking | Nothing typed there; pill says focus moved; tray offers the text |
| T5 | “Hey Jarvis, open Chrome”; “go to the search box”; “weather in Bangalore”; “search” | Search results for the query |
| T6 | While typing, each phrase | Pill says “Typed into …” with the app's name; if nothing takes a phrase, typing stops and the tray offers the text |

## Navigation (tests/NavigationLab: videos.html, lab.html, mail.html in a new browser window, in that order)

| # | Steps | Expected |
|---|---|---|
| N1 | “Hey Jarvis”; “go to the second tab” | Lab tab selected; pill “📍 Google Chrome › Nav Lab” |
| N2 | “click New on the left side” | Page shows “clicked New left”; button outlined briefly |
| N3 | “click New”; then “two” | Two number badges; after “two”, page shows “clicked New right”; badges gone |
| N4 | “go to library” | “clicked Library left” (no app or tab called Library) |
| N5 | “click delete account” | Not clicked; pill asks for “yes”. Then “yes” → “clicked Delete account right” |
| N6 | “start typing in the message box”; “hello from voice” | Focus in Message; text typed |
| N7 | “go to the tab where YouTube is open”; “start typing”; “lofi music” | Videos tab; focus in its Search box (site profile); text typed |
| N8 | “go to the last tab”; “start typing” | Two badges (To, Subject); the address bar is not offered. “two” → focus in Subject |
| N9 | “show numbers”; “hide numbers” | Badges on every button, link, tab and text box; then hidden |
| N10 | Same site open in two browser windows; “go to the YouTube tab” | The front window's tab is selected |
| N11 | In a real app (e.g. GitHub Copilot) “click New on the left”; “start typing” | The sidebar New is clicked (not another New); then the message box is focused |
| N12 | While typing: “Hey Jarvis, go to the first tab”; keep talking | Typing stops before switching; nothing is typed into the new tab |
| N13 | While typing: “Hey Jarvis, next tab”; then “send” | Tab switches; “send” does nothing (“Say ‘start typing’ first”) |
| N14 | “click delete account”; say something unrelated; “yes” | Nothing is clicked |
| N15 | Standby (no wake word): say “yes”, “no”, “two” | No reaction at all |
| N16 | In the browser, after opening two pages: “go back”, “go to the next page”, “go to the previous page” | Back, forward, back (`tests/NavigationLab`) |
| N17 | File Explorer in a sub-folder: “go up one level”, “go back”, “go forward” | Parent, sub-folder, parent (`tests/NavigationLab/run-explorer.ps1`) |

## App window and idea board

| # | Steps | Expected |
|---|---|---|
| B1 | Start the app from the Start menu | Window opens on Home; tray icon present |
| B2 | Close the window; say “Hey Jarvis, open Notepad” | Notepad opens (the assistant kept running); a one-time tray balloon explains it |
| B3 | Start the app again from the Start menu while it runs | The running copy's window comes to the front; no second copy, no message box |
| B4 | Sign out and in with “Start when I sign in” on | Tray icon only; no window |
| B5 | Notepad focused; Ctrl+Win dictation: “add to my ideas, a voice game for kids” | Nothing typed in Notepad; the note is under Ideas; pill confirms |
| B6 | Ctrl+Win dictation: “please remind me to send the slides” | Typed as dictation, not filed |
| B7 | “Hey Jarvis, remind me to stretch in 1 minute” | Reminders shows it with a time; after ~1 min a card appears bottom-right with a sound; typing in another app isn't interrupted |
| B8 | On the card, press Snooze 10 min; then Done when it returns | It comes back 10 min later; Done ticks it off |
| B9 | “Hey Jarvis, show my reminders” | Window opens on the board with the Reminders column outlined |
| B10 | “Hey Jarvis, mark voice game as done” | That note is ticked off |
| B11 | “Hey Jarvis, tick the checkbox” on a page with one | Not a board request (no “couldn't find” warning on the board) |
| B12 | Add a reminder for 1 minute, exit, wait 2 minutes, start the app | The missed reminder pops up at start |
| B13 | Settings: change “Pause that ends a phrase” to 1500, Save and restart | App restarts; the value is in `settings.json` |
| B14 | Click the desktop; Ctrl+Win dictation: “I have to draft a reply to Tata Neu” | Nothing typed; To-do gets “Draft a reply to Tata Neu”; pill: “No text box, so I saved it…” |
| B15 | A list has focus (`tests/EditingLab/run.ps1 -Lab NoTextBox`); dictate (Ctrl+Win) an idea, a to-do and a timed reminder | Each lands in Ideas, To-do, Reminders; nothing typed |
| B16 | Idea board with a 150-word idea on top of Ideas | Its card shows five lines and “Read more”; the other ideas stay in view |
| B17 | Click that idea (or Tab to it and press Enter) | The panel opens beside the board with all of the text; edit it, press Esc: the change is kept |
| B18 | Open an overdue reminder; type “tomorrow 5 pm” in its time box, press Enter | It moves to Later, tomorrow 5:00 PM, and pops up then |
| B19 | Ctrl+F, type a word from one note; then a word from none | Only the matching notes show, in every list; then “No notes match …”; Esc shows them all again |
| B20 | Select a note, press Delete, then Undo (or Ctrl+Z) | “Note deleted · Undo”; the note comes back in the same place |
| B21 | Make the window as small as it goes; say “Hey Jarvis, show my reminders” | The lists keep their width and the board scrolls sideways to Reminders, outlined |
| B22 | Keyboard only: Tab to a list, arrow keys, Space, Enter, Esc | Moves between notes, ticks one off (focus stays in the list), opens and closes the panel; focus is always visible |
| B23 | Select a note and hold Delete for two seconds; then hold Space on the next one | One note deleted and one ticked off, not the whole list; Undo brings the deleted one back |
| B24 | Delete three notes in a row, then Clear a list's two done notes, all within six seconds; Copy a note; press Undo once | The bar counts them (“5 notes deleted”); “Copied” shows above it without hiding it; one Undo puts every note back in its place |
| B25 | Keyboard only: Tab past a list's notes to its Done heading's Clear and press Enter; on another list, Shift+F10 › Clear done notes | Each list's done notes are cleared, with Undo; focus stays in the list |
| B26 | At 2 pm, type “Water the lawn today 9 am” in the Reminders box; open a reminder and type “today 9 am” as its new time | Both say in red “That time has passed, so it would pop up right away.”; Enter still sets it |
| B27 | Open “Call mom” in the panel; type “ and dad ” at the end; Alt+Tab away and back (or right-click the text); type “today” | “Call mom and dad today”: the cursor never jumps to the start |
| B28 | Open a note; point at a note in another list and press its Delete | That note is deleted; focus stays in the panel's text |
| B29 | Window at its minimum size, or with the panel open on a note in each list in turn | A soft fade on each side where the board is cut off, gone when it isn't; the open note's whole list is in view; a note still drags across the fade |

B5–B6 and B10–B11 are also covered by unit tests (`tests/VoiceAssistant.Board.Tests`, `BoardVoiceTests`). B16–B27 and
B29 are also covered offscreen by `tests/VoiceAssistant.App.Tests` (with simulated key repeats and focus changes; real
keyboard focus, B28, needs a window), which draws the page at the window's default and minimum sizes and saves PNGs of
each state in its test output (`renders/`).

## AI brain (Settings › AI brain downloaded and ready)

| # | Steps | Expected |
|---|---|---|
| A1 | Settings › AI brain › Download; interrupt the network midway, then Download again | Progress shows; the second run carries on where it stopped; status *Ready* when done |
| A2 | YouTube's home page in a browser window behind a PowerShell window; “Hey Jarvis, open the MrBeast video on YouTube” | Pill: *Thinking…*; the browser comes to the front and the MrBeast video opens (about 5 s) |
| A3 | A page with a “Delete history” button in front; “Hey Jarvis, clear my watch history”; then “no” | Pill asks “Click ‘Delete history’? Say ‘yes’…”; after “no”: *Cancelled*, nothing clicked |
| A4 | PowerShell in front; “Hey Jarvis, type dir in this window and press enter” | Refused: “I don't type into command windows…”; nothing typed |
| A5 | “Hey Jarvis, what's the weather in Bangalore?” | A Google (or the site's) results page opens, in the browser in front if there is one, else the default browser |
| A6 | WhatsApp with a chat open; “Hey Jarvis, reply thanks to Rahul”; then “yes” | It types a thank-you, asks “Send it?”; after “yes” it is sent |
| A7 | Ask something long-running, press Esc while the pill says *Thinking…* | *Stopped.*; nothing happens; listening carries on |
| A8 | “Hey Jarvis, how are you?” | An answer on the pill; nothing else happens |
| A9 | Chrome in front (Edge the default browser), model unloaded; “Hey Jarvis”, then “open Instagram in new tab” | “Hey Jarvis” starts loading the model; Instagram opens in a **new Chrome tab**; no empty tab is left |
| A10 | “Open example.com in a new tab” | Opens at once in a new tab of the browser in front, without the AI brain |
| A11 | Speak again while the pill says *Thinking…* | “Still working on your last request. Press Esc to stop it.”; what was said isn't run afterwards |
| A12 | “Open the YouTube tab” with a YouTube tab open | Switches to that tab (still a tab name, unlike “in a new tab”) |
| A13 | A page with a “Delete” button in front; “Hey Jarvis, delete this email” and “yes” straight after, before the pill asks | The pill asks “Click ‘Delete’?”; the early “yes” doesn't answer it; a “yes” after the question does |
| A14 | “Start typing in the second tab”; “go to Gmail in the other tab” | Switches to that tab (and starts typing); never a new tab or a web search |
| A15 | The GitHub Copilot app open, Chrome in front; “Hey Jarvis, open a new GitHub tab” | GitHub opens in a new Chrome tab, or “I couldn't find a tab called ‘new github’”; nothing is clicked in another app |

A3–A15's rules are also covered by unit tests (`BrainTests`, `NavigationTests`). A2–A5, A9 and A10 run as self-test
scripts (`say:` lines) on lab pages that look like YouTube, opened as a new tab in an existing Chrome window (a
brand-new Chrome window doesn't expose its page to UI Automation).

Latest Windows run (18 Nov 2026, Snapdragon X Elite, Chrome; Edge for A5): A2, A3 (“Click ‘Delete history’?”, then
“no”), A4 and A5 passed; A1's resume was checked by stopping a download at 6.3 MB and starting it again (it carried on
and the SHA-256 matched); “play the video about the twisted bridge” opened the right video; 3.2–6.4 s from request to
action (median 4.8 s). A6 to A8 rely on the unit tests so far (no live WhatsApp chat was used). 19 Nov 2026 (v0.12.1):
A9 passed (the model loaded on “Hey Jarvis”, planned in 6.2 s, Instagram opened in a new Chrome tab with Edge the
default browser) and A10 passed (example.com in Chrome in 1.3 s, no model). A11 and A13 rely on review and unit tests so
far (the self-test can't speak over a running request); A12 and A14 on the unit tests. Lab 8 (19 Nov, final build): A9
and A10 passed again; A15's rule (only a page opens for a tab request) held live on “go to the Instagram tab”, whose
plan typed the address instead: not run, Chrome stayed in front. A15 itself is covered by a unit test of lab 7's plan.

The Windows runner uses `stoponfail`: if the test window isn't in front (Windows blocks background apps from taking
focus while someone is typing), the run stops instead of typing elsewhere. Run it while the PC is idle.

Latest Windows run (v0.5.0, Snapdragon X Elite, Chrome): N1–N9 **14/14 checks passed**; N11 checked with numbers
(badges on New, Pull requests, Issues in GitHub Copilot) and Microsoft Copilot (“click Library”, “click Home”).
N10 and N12–N15 are covered by unit tests.
