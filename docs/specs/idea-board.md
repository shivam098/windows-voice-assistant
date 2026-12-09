# Idea board specification

A voice-first board of sticky notes in four lists: **Ideas**, **Brainstorm**, **To-do** and **Reminders**. Notes are
added by voice (Ctrl+Win dictation or “Hey Jarvis”) or typed in the app window. Reminders with a time pop up when they're
due.

The board is its own project, `src/VoiceAssistant.Board` (no Windows or UI code), so it can move to a separate
repository or app later. Its tests are `tests/VoiceAssistant.Board.Tests`.

## Lists

| List | Spoken names | Notes |
|---|---|---|
| Ideas | “ideas”, “idea list”, “idea board”, “board”, “notes” | Default for “note down …” |
| Brainstorm | “brainstorm”, “brainstorming”, “brainstorming list/board/ideas” | |
| To-do | “to-do”, “to do list”, “todos”, “tasks”, “task list” | |
| Reminders | “reminders”, “reminder list” | May carry a due time |

## Voice grammar

The grammar works on the transcript as spoken; the note keeps the speaker's words (first letter capitalised, trailing
period dropped).

### Explicit list requests: work everywhere

They name a list, so they must not be mistaken for dictation. With **Ctrl+Win dictation** these are filed on
the board **instead of being typed**; while voice typing they need the wake word (“Hey Jarvis, add to my ideas …”) and
typing carries on afterwards.

| Say | Result |
|---|---|
| “Add to my ideas, a voice game for kids” | Ideas: *A voice game for kids* |
| “Put this on my to-do list, renew passport” | To-do: *Renew passport* |
| “Add renew passport to my to-do list” | To-do: *Renew passport* |
| “Save to my brainstorm board: pricing ideas” | Brainstorm: *Pricing ideas* |
| “Add to my reminders, pay rent tomorrow” | Reminders: *Pay rent*, due tomorrow 9:00 |

Verbs: add, put, save, write, note, jot. Prepositions: to, in, into, on, onto, under. Optional “my”, “the”, “our”.
Leading filler is ignored: “and”, “also”, “so”, “um”, “okay”, “can you (please)” (“and add to my reminders, …”). With
Ctrl+Win dictation, “can / could / would / will you …” means you're asking someone else, so it is typed.

With Ctrl+Win dictation the list must also be clearly *yours*: “my” or “our” before it, or a name only the board uses (ideas,
brainstorm, reminders). So “put the agenda on the board”, “add these to the tasks” and “please add the action items to
the notes” are typed as dictation, while “put the agenda on my board” is filed.

### Wake-word requests (“Hey Jarvis, …”)

These are common in ordinary speech (“please remind me to send the slides” in a message to a colleague), so
Ctrl+Win dictation **must** type them; only a command (wake word, or command mode) may treat them as board requests.

| Say | Result |
|---|---|
| “Remind me to call mom tomorrow at 5 pm” / “Set a reminder to …” | Reminders: *Call mom*, due tomorrow 17:00 |
| “Note down that the demo needs subtitles” / “New idea, …” / “I have an idea, …” | Ideas |
| “Show my ideas / reminders / to-do list / brainstorming list” | Opens the window on that list |
| “Show my board” / “Open the idea board” | Opens the whole board |
| “Mark renew passport as done” / “Tick off renew passport” / “Cross pay rent off” | Ticks off the best-matching open note |

Rules:

- In command mode the board is checked **before** app and navigation commands, so “go to my ideas” opens the board
  rather than a browser tab called “ideas”.
- So it doesn't swallow commands meant for the app on screen, it **must not** match:
  - “tick the checkbox”, “complete the form”, “finish typing”, “mark this email as read” (marking done needs “done”
    after “mark”, or “off” with tick/check/cross);
  - “open notes”, “open tasks”, “go to to do” (they may name an app). Showing needs “my” or “the”, or a name only the
    board uses (ideas, brainstorm, reminders, “… list”).
- Ticking off picks the open note whose words cover at least 60 % of what was said (ignoring “the”, “my”, “to”, “a”,
  “an”, “and”); on a tie, the newest. Nothing matched → warning “I couldn't find …”, nothing changes.

### Reminder times

Found anywhere in a reminder and removed from its text. Times are local; a clock time that has passed today means
tomorrow.

| Phrase | Due |
|---|---|
| “in 10 minutes”, “in half an hour”, “in an hour”, “in 2 days”, “in a week” | Now plus that |
| “at 5:30 pm”, “5 pm”, “17:45”, “at noon”, “at midnight” | The next time that clock time comes (tomorrow if it has passed today) |
| “at 5” (no am/pm, no day) | The next 5 o'clock: 5 pm in the afternoon, 5 am tomorrow late at night |
| “tomorrow at 5”, “on Friday at 3” | An hour from 1 to 6 after a day means pm; 7 to 11 means am |
| “tonight”, “this evening”, “this afternoon”, “this morning” | Today 20:00, 18:00, 15:00, 9:00 |
| “in the morning / afternoon / evening”, “at night” | 9:00, 15:00, 18:00, 21:00 (tomorrow if passed); with a clock time, sets am/pm |
| “tomorrow”, “the day after tomorrow” | That day 9:00, or the given time |
| “on Friday”, “next Wednesday” | The next such weekday (a week ahead if it is today), 9:00 unless given |

A bare number needs “at” or am/pm, so “call 3 people” keeps its 3. A reminder without a time is still filed and never
pops up.

## Dictation with nowhere to type

When Ctrl+Win dictation ends and there's **no text box** to type into, the dictation is saved on the board instead of being
lost. The pill says “No text box, so I saved it. Added to …”.

The same happens when the text is pasted but **nothing takes it**: no app read the paste within 3 seconds (a focused
control that ignores Ctrl+V, an app that's hung). The pill says “Nothing took the text, so I saved it. Added to …”
(“Only part of the text went in, so I saved all of it.” when some lines went in first). The dictation is also kept for
“Paste last dictation”.

“No text box” is deliberately narrow, so dictation into apps with unusual text boxes (terminals, editors, spreadsheet
cells, web apps) is never diverted (if such an app doesn't take the paste, the rule above still keeps the text):

- no app window is in front, or the Voice Assistant window itself is;
- the desktop or the taskbar is in front, unless you're typing in it (renaming an icon is still typed);
- focus is on something that positively doesn't take text: a list or list item (files, chats), a tree, a button, a
  link, a menu, a tab, a checkbox. Anything else, including a focus that can't be checked, still gets the text.

Ctrl+Win dictation is typed only into the window where it started ([dictation.md](dictation.md#ctrlwin-dictation-only-into-the-window-where-it-started)).
Dictation started with no app window in front (none, the Voice Assistant window, the desktop or the taskbar) is saved on
the board even if an app window is in front when it ends: “No text box when you started, so I saved it. Added to …”.
Dictation started in an app window, with another window in front when it ends, isn't saved on the board: it's kept for
“Paste last dictation” and the pill says so.

Which list it goes to (only clear tasks become to-dos or reminders; everything else is kept word for word as an idea):

| Dictation | List | Note |
|---|---|---|
| Names a list or says “remind me / note down …” | As asked | Same grammar as above |
| A task: “I/we have to / need to / must / should / I've got to …”, “don't forget to …”, “remember to …”, “to-do: …”, or starts with an action verb (call, email, pay, buy, book, send, renew, review, …) | To-do | Lead-in removed: “Draft a reply to Tata Neu” |
| A task with a **future** time (“call the bank tomorrow at 11 am”) | Reminders | Time removed from the text |
| Anything else, even with a time in it (“the demo today went well”, “we met at 10”) | Ideas | As dictated |

Nothing is saved for dictation with no words (“new line” on its own). “Paste last dictation” (`Alt`+`Shift`+`Z`)
never files to the board.

With Ctrl+Win dictation into a text box, a request that starts “can / could / would / will you …” is always typed: it's
addressed to someone else.

## Storage

- One JSON file, `%APPDATA%\VoiceAssistant\board.json`. Saved after every change by writing a temporary file and
  renaming it, so a crash never leaves half a file.
- An unreadable file is kept as `board.json.unreadable-<time>` and a fresh board starts; notes are never silently lost.
- Item fields: id, list, text, created, due, done, notified.
- Notes stay on the device. Logs record only the list and whether it has a time (`board add Todo with time`), never
  the note text.

## App window

The Windows app has a window (Home, Idea board, Settings, What you can say). Closing it keeps the assistant running in
the tray; Exit is in the tray menu. Signing in starts it in the tray (`--background`); starting it again (Start menu)
opens the running copy's window.

The **Idea board** page shows the four lists side by side, each in its own colour (a dot by the list's name; the notes
are cards in that colour). The header has the title, a red “2 overdue” when reminders are overdue (it scrolls to
Reminders and outlines it), **Search notes**, **Show done** and **Voice phrases**.

- **Space follows the notes.** Lists with notes share the width; an empty list gets a narrower column that says what
  to say to fill it (“Tap Ctrl+Win, say “Add to my ideas, a voice game for kids” and tap Ctrl+Win again.”). A list with
  notes is never narrower than 216 px or wider than 432 px (a readable line), an empty one never narrower than 184 px.
  When the window is too narrow for all four (its minimum size, or with the note panel open), the board scrolls
  sideways: its scroll bar, Shift + mouse wheel, or dragging a note near its side. A side where the board is cut off
  fades softly into the page (only while it's cut off; it never takes a click or a drop), and opening a note scrolls
  its whole list into view, clear of the fade.
- **Add box** at the top of each list: a + icon and a placeholder (“Add an idea”); screen readers hear “Add to Ideas”,
  “Add to Brainstorm”, “Add to To-do” and “Add to Reminders”. Enter adds, Esc clears. The Reminders box understands the
  same times as voice and says what will happen as you type (“Pops up tomorrow 5:00 PM.” or “No time yet, so it won't
  pop up.”). A time that has already gone (“today 9 am” in the afternoon) is called out in red: “That time has passed,
  so it would pop up right away.” Enter still adds it.
- **Notes** show a done check box and their text, cut to five lines (two for done notes) with **Read more** when there
  is more, so a long note never hides the rest of its list. A reminder's time is a chip: red with a warning icon when
  overdue, in the accent colour later today, quiet after that. Overdue reminders also show **Snooze 10 min**.
  Reminders are grouped **Overdue**, **Today**, **Later** and **No time**.
- **Quick actions** on a note when you point at it or it has keyboard focus: Copy text, Delete and More (its menu). The
  menu (also on right-click and Shift+F10): Open, Copy text, Mark done / not done, Move to, Move up / down, Snooze 10
  minutes (reminders), Delete and, when its list's Done heading shows **Clear**, Clear done notes.
- **The note panel.** Click a note (without dragging it), double-click it or press Enter to open it beside the board;
  the board stays usable (the panel takes room from it rather than covering it). The panel has the whole text in an
  editor on the note's colour, Done, its list (click another one to move it), when it was added and, for reminders,
  the time: type a new one the way you'd say it (“tomorrow 5 pm”, “in 2 hours”) and press Enter (it can pop up
  again), or Snooze when it's overdue. A time that has already gone gets the same red warning as in the add box.
  Copy text and Delete are at the bottom. Edits are saved when you leave the text, switch notes, close the panel (Esc
  or its close button) or leave the page; Enter saves and goes back to the note. Saving never moves the cursor: the
  editor's text is only replaced when the note was changed somewhere else (by voice, say), and then the cursor and
  selection stay where they were.
- **Undo.** Deleting a note (its button, the menu or the Delete key) shows “Note deleted · Undo” at the bottom for six
  seconds (it stays while you point at it; Ctrl+Z works too); Undo puts the note back exactly as it was. Each list's
  **Done** heading has **Clear**, which deletes its done notes, also with Undo. Deletes and clears made while the bar
  is up join it (“3 notes deleted”), and one Undo puts all of them back. Short notices (“Copied”, or that the
  clipboard was busy) show above the bar and never replace it.
- **Search** (Ctrl+F, from anywhere in the window) shows only the notes with all the words typed, in every list and
  done notes too, with the words highlighted; a long note shows the part that matches. It filters once you pause
  typing (150 ms; emptying the box shows everything at once). Lists without matches say “No matches”; when nothing
  matches, the board says so and offers Clear search. Esc clears it.
- **Voice phrases** opens the panel with what to say to fill the board (the Idea board lines of What you can say).
- **Keys:** Tab goes through the header, then each list's add box, its notes (one stop), its Done heading's **Clear**
  (one stop) and its done notes (one stop). In a list the arrow keys move between notes (Left and Right to the next
  list), Home and End to the ends; Enter opens a note, Space ticks it off, Delete deletes it, Ctrl+C copies it,
  Ctrl+Up and Ctrl+Down move it in its list. Esc closes the panel or clears the search. A held key acts once: holding
  Delete or Space deletes or ticks off one note, not the list it moves down (the arrow keys still repeat).
- **Drag a note** to reorder it, or onto another column to move it there (a line shows where it will land; dropping on
  a column's title or add box puts it at the top). The column scrolls when you drag near its top or bottom, the board
  when you drag near its sides. New notes go on top. Reminders always stay in time order, so dragging onto Reminders
  only changes the list. The order is saved (`Order` on each note; older files without it keep newest first).
- “Show done” (on by default) also lists ticked-off notes under a **Done** heading, below the open ones, newest first;
  turn it off to hide them.
- “Show my reminders” (and the other lists) opens the window, scrolls to that list and briefly outlines it.
- Times keep up by themselves: a reminder moves to Overdue when its time comes.
- **Redraws stay cheap on a long board.** A note that didn't change keeps its card: a change redraws only the notes it
  touched, and a search only hides, shows and re-highlights cards (and highlights only the part of a long note a card
  can show). While another page (or the tray) is showing, changes wait and the board draws once when it shows again.
  The clock (every 30 seconds) only updates the times shown (“In 20 min”), unless a reminder moves to another group.
  Right-click menus are filled as they open.
- Motion: new and moved notes fade in, the panel slides in and the undo bar rises; none of it when Windows' animation
  effects are off.

`tests/VoiceAssistant.App.Tests` lays the page out offscreen at the window's default and minimum sizes with made-up
boards, checks the layout (a long note is cut short and the next one stays in view; the add boxes keep their names;
every button has a name a screen reader can say) and the behaviour above, and saves a PNG of each state.
`IdeasPagePerformance` in the same project times redraws at 100 and 500 notes and with a 20,000-character note; it only
prints the times, so CI leaves it out (`--filter Category=Performance` runs it).

## Reminder pop-ups

- Checked every 15 seconds and once at start-up, so reminders that came due while the app was closed still appear.
- Each due reminder shows a card in the bottom-right corner, above the taskbar. It is topmost and **never takes
  keyboard focus**, so it can't steal what you are typing. A sound plays once per batch. It stays until answered:
  **Done**, **Snooze 10 min**, or **Open board**.
- At most four cards at a time; the rest appear as cards are answered.
- A reminder pops up once (`notified`); snoozing sets a new time and lets it pop up again.

## Porting

The `Board` project (model, store, grammar, times) is platform-neutral .NET and is ported with its tests. Each platform
supplies the window, the pop-up (a notification on macOS, Android and iOS) and the voice hook. See
[platform-porting.md](platform-porting.md). The window's undo and note panel use three store methods every port needs:
`Restore` (put notes back exactly as they were, in one change), `Remove(ids)` (several notes in one change) and
`SetDue` (set or clear a reminder's time and let it pop up again).
