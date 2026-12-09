# Voice Assistant — Step-by-step guide

Everything you need to install, use, share, and change the app. For the full command and settings reference see the [README](../README.md).

---

## 1. Install on your own PC (from source)

1. Clone the repo:
   ```powershell
   git clone https://github.com/shivam098/windows-voice-assistant.git
   cd windows-voice-assistant
   ```
2. Run the installer (no admin rights needed):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\install.ps1
   ```
   It installs the .NET 10 SDK into your user profile if missing, builds the app for your PC (x64 or ARM64), downloads and verifies the speech models (~265 MB), installs to `%LOCALAPPDATA%\Programs\VoiceAssistant`, adds a Start menu shortcut, and starts it.
3. The **Voice Assistant** window opens (Home, Idea board, Settings, What you can say). Closing it keeps the assistant running: look for the **purple microphone** in the system tray (click it to reopen the window) and the status pill at the bottom of the screen. Click **–** on the pill to hide it until it's needed (it reappears for “Hey Jarvis”, `Ctrl` + `Win`, and messages); tray menu › **Always show status pill** brings it back.
4. Optional: Settings (or the tray menu) → **Start when I sign in** starts it in the tray, window closed (or install with `-StartAtSignIn`).

To update later: `git pull`, then run `install.ps1` again (it replaces the old version and keeps your settings, models, and learned phrases).

To uninstall: `.\scripts\uninstall.ps1` (add `-RemoveData` to also delete models, settings, logs, and learned phrases).

---

## 2. Use it

### Dictate anywhere

1. Click into any text box (email, chat, document, browser).
2. **Tap `Ctrl` + `Win`** (press and let go) and speak; there's no need to hold the keys. The overlay at the bottom of the screen shows a moving voice-level meter, your words as you speak, and “Ctrl+Win to finish · Esc to cancel”. **Tap `Ctrl` + `Win` again**: the overlay shows “Transcribing…”, the text appears at the cursor, and the overlay (and the Home page's *Recent activity*) says where it went: “Typed into Google Chrome.” `Ctrl` + `Win` + `Space` works the same way; a recording stops by itself after 10 minutes and the text is typed (`maxDictationSeconds`).
3. For longer dictation press **`Ctrl` + `Win` + `Space`**, talk, and press it again to insert.
4. `Esc` cancels; `Alt` + `Shift` + `Z` pastes the last dictation again.
5. The text goes only to the window you started in. If you switch to another window while speaking, nothing is typed: the overlay says so, and `Alt` + `Shift` + `Z` pastes it where you are now. If you started with no app window in front (the desktop or the taskbar), with no text box in focus, or if nothing takes the text (no app reads the paste within 3 seconds; the overlay says “Pasting…” meanwhile), it's saved on the **Idea board** instead.
6. **Hindi + English:** press `Alt` + `Shift` + `H` (or tray › *Dictation language*) to dictate in Hindi, English, or a mix; Hindi is typed in Roman letters. The pill shows **HI + EN** while it's on. The first time, it downloads its model (~80 MB). Press again for English, which is more accurate for English-only text. Voice commands stay in English. If Hindi words come out wrong too often, choose tray › *Dictation language* › *Hindi + English — accurate*: fewer mistakes, but a few seconds per phrase (one-time 830 MB download). Add words you use often (names, jargon) to `dictationVocabulary` in the settings file so the accurate model spells them right. For long passages, tap Ctrl+Win, speak the whole thing and tap it again: one recording gets better punctuation than many short voice-typing phrases.

Say punctuation (“comma”, “question mark”, “new line”); “um/uh” are removed automatically.

### Control apps by voice

1. Say **“Hey Jarvis”** (you hear a short tone; the pill turns blue). Commands then work for 30 seconds without repeating it.
2. Examples:
   ```text
   "Hey Jarvis, open Notepad"   → "Start typing" → speak → "Stop typing"
   "Hey Jarvis, open Chrome"    → "Go to the search box" → "weather in Bangalore" → "Search"
   "Hey Jarvis, can you open GitHub Copilot and start typing" → speak → "Send"
   ```
3. While typing (red pill), pause briefly before a command: “send”, “scratch that”, “clear box”, “new line”, “stop typing”.
   To fix part of what you typed: “delete the last two words”, “delete the last sentence”, “delete the last line”, “delete the word very”, “replace the word Monday with Tuesday”.
4. Pause the microphone with `Ctrl` + `Alt` + `Space`, the **Pause** button on the Home page, or “Hey Jarvis, pause listening”.

Speak naturally — “can you please open Notepad for me” works. If it doesn't understand something, say it another way within 30 seconds and it remembers the first phrase next time (Settings › **Forget what I've learned** to reset).

### Navigate: tabs, buttons, text boxes

1. **Tabs:** “go to the first tab”, “last tab”, “go to the YouTube tab”, “go to the tab where WhatsApp is open”.
2. **Click by name:** “click New on the left”, “click Library”, “select Pull requests”, “expand Sessions”. Chat lists work too: in WhatsApp Web say “click Family” or “select Bibhash Morang” (names that sound alike, like “Vivash”, still match). If two things have the same name, yellow numbers appear: say the number.
3. **Type in the right place:** “start typing” picks the app's or site's box (or asks which); “start typing in YouTube”, “start typing in the message box”.
4. **Show numbers:** “show numbers”, then say a number to click it; “hide numbers”.
5. Destructive buttons (delete, clear, merge, sign out, pay…) wait for you to say **“yes”**.
6. The pill shows where you are: **📍 Google Chrome › YouTube › Search**.

### Capture ideas, to-dos and reminders

1. Tap `Ctrl` + `Win`, say **“Add to my ideas, a voice game for kids”** and tap `Ctrl` + `Win` again. It's filed on the window's **Idea board** page instead of being typed. Name any list: ideas, brainstorm(ing), to-do, reminders (“add renew passport to my to-do list”).
2. **“Hey Jarvis, remind me to call mom tomorrow at 5 pm.”** At 5 pm a card pops up in the bottom-right corner: **Done**, **Snooze 10 min**, or **Open board**. It doesn't take keyboard focus, so it won't interrupt your typing.
3. **“Hey Jarvis, note down that the demo needs subtitles”** adds to Ideas; **“Hey Jarvis, show my reminders”** opens the board; **“Hey Jarvis, mark renew passport as done”** ticks it off.
4. In the window you can also type a note in a list's box (Enter adds it), tick notes off, and drag a note to reorder it or onto another list. Click a note (or press Enter) to read and edit all of it in the panel beside the board, move it to another list, or change a reminder's time by typing it the way you'd say it (“tomorrow 5 pm”; a time that has already passed is flagged in red, since it would pop up right away). `Ctrl` + `F` searches every list. Delete removes a note and **Undo** brings it back; delete several in a row and one Undo brings them all back. **Clear** under a list's *Done* heading removes its ticked-off notes (Tab reaches it, or choose *Clear done notes* in a note's menu). Point at a note for Copy, Delete and More, or right-click it.

Full grammar and time phrases: [specs/idea-board.md](specs/idea-board.md).

### Ask for anything (the AI brain)

1. Open the window's **Settings** page › *AI brain* › **Download** (one time, about 2.4 GB; you can keep using the app). The status line says *Ready* when it's done.
2. Say **“Hey Jarvis, open the MrBeast video on YouTube”** with YouTube open in a window behind another one. The pill shows *Thinking…*, then the YouTube window comes to the front and the video opens.
3. More to try: “mute the video”, “play the second video”, “open Instagram in a new tab”, “what's the weather in Bangalore?”, “reply thanks to Rahul on WhatsApp” (it types the reply and asks **“Send it?”**: say “yes”), “tell me a joke”.
4. Start each request with **“Hey Jarvis”** (or say “Hey Jarvis”, then the request): talk near the microphone without it is never acted on. After an hour unused the model unloads; saying “Hey Jarvis” first starts loading it while you say the request. It asks for a **“yes”** before anything that sends, deletes, buys, closes or starts a program. While it's thinking it ignores what else you say; **Esc** stops it at any time.
5. To keep its files on another drive, set it in the settings file before downloading, for example `"brainFolder": "D:\\VoiceAssistant\\brain"`.

---

## 3. Share with friends (portable zip)

**Easiest:** send the link to the latest [GitHub release](https://github.com/shivam098/windows-voice-assistant/releases). Release zips are built automatically on a clean Windows machine and include everything the app needs (.NET and the Visual C++ runtime).

To build zips yourself:

1. Build the zips:
   ```powershell
   .\scripts\package.ps1                  # dist\VoiceAssistant-<version>-win-x64.zip and -win-arm64.zip (~70 MB)
   .\scripts\package.ps1 -IncludeModels   # adds the models (~340 MB) so it works offline
   ```
   The Visual C++ runtime is bundled only if Visual Studio or Build Tools (C++ workload) is installed; otherwise the script warns and the zip needs the [Visual C++ Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist) on the friend's PC.
2. Send the right zip — **win-x64** for Intel/AMD PCs (most), **win-arm64** for Snapdragon/ARM PCs — via OneDrive, Google Drive, WhatsApp, or a GitHub release.
3. Your friend:
   1. Unzips the folder anywhere and double-clicks `VoiceAssistant.exe`.
   2. If Windows shows **“Windows protected your PC”** (the app isn't code-signed): **More info → Run anyway**.
   3. Waits ~3 minutes on first run while the speech model downloads (progress shows in the pill).
   4. Allows microphone access if asked (Settings → Privacy & security → Microphone → *Let desktop apps access your microphone*).
   5. Reads `README-FIRST.txt` in the zip for the shortcuts.

Not supported: 32-bit Windows.

---

## 4. Change the code

1. Build and test:
   ```powershell
   dotnet test tests/VoiceAssistant.Core.Tests
   dotnet test tests/VoiceAssistant.App.Tests --filter "Category!=Clipboard&Category!=Performance"   # Clipboard: real-clipboard tests, CI only
   dotnet build src/VoiceAssistant.App -r win-arm64     # or win-x64
   ```
2. Check real desktop flows without a microphone (writes only PASS/FAIL and fingerprints, never your text):
   ```powershell
   src\VoiceAssistant.App\bin\Debug\net10.0-windows\win-arm64\VoiceAssistant.exe --self-test script.txt out.txt
   ```
   Script lines: `listen`, `say: <phrase>`, `ptt: <phrase>`, `dictate-start`, `dictate-end: <phrase>`, `pastelast`, `front: <test window title>`, `wait <ms>`, `fg`, `read`, `expect: <text>`, `expectstatus: <text>`, `clipboard` (all of them in `src/VoiceAssistant.App/SelfTest.cs`). Ready-made labs, to run while you're not using the PC: `tests/EditingLab`, `tests/DictationLab` (where Ctrl+Win dictation goes), `tests/NavigationLab`, `tests/AppLab`.
3. Check speech recognition:
   ```powershell
   dotnet run --project tools/SpeechBench -c Release -r win-arm64 -- --pipeline        # scripted clips
   dotnet run --project tools/SpeechBench -c Release -r win-arm64 -- --live 30         # your microphone
   dotnet run --project tools/SpeechBench -c Release -r win-arm64 -- --preview         # live Ctrl+Win preview timing
   ```
4. Install your build: `.\scripts\install.ps1`.
5. Logs (timings and states only, never words): `%LOCALAPPDATA%\VoiceAssistant\logs`.

---

## 5. Contribute changes (branch → PR → merge)

1. Create a branch: `git checkout -b feature/<name>`.
2. Commit with tests passing; push: `git push -u origin feature/<name>`.
3. Open a pull request on GitHub against `main`, describe what changed and how it was tested.
4. Review, then merge (merge commit), and update your local copy:
   ```powershell
   git checkout main
   git pull
   ```
5. Re-run `.\scripts\install.ps1` to use the merged version.
6. To publish a release for friends: bump `<Version>` in `src/VoiceAssistant.App/VoiceAssistant.App.csproj`, merge, then tag and push:
   ```powershell
   git tag v0.3.1
   git push origin v0.3.1
   ```
   GitHub Actions builds both zips (with the Visual C++ runtime) and attaches them to the release.

---

## 6. Troubleshooting

| Symptom | Fix |
|---|---|
| Pill says “Say ‘Hey Jarvis’ first” | The 30-second command window ended — start with “Hey Jarvis” again |
| “Not a command I know” | Rephrase; it learns the first phrase. Check the window's *What you can say* page |
| Nothing happens when speaking | Is the pill grey (paused)? Press `Ctrl` + `Alt` + `Space`. Check microphone privacy settings |
| Text appears in the wrong place | Click into the text box, then say “start typing” (or use `Ctrl` + `Win`) |
| “You switched windows, so I didn't type it.” | Ctrl+Win dictation types only into the window you started in. Click where it should go and press `Alt` + `Shift` + `Z` |
| “No text box when you started, so I saved it.” | You started with no app window in front (the desktop, the taskbar or the Voice Assistant window), so it went to the Idea board. To type it, click into a text box and press `Alt` + `Shift` + `Z` |
| “Nothing took the text, so I saved it.” | No app read the paste within 3 seconds (the focus wasn't on a text box, or the app was busy). It's on the Idea board, and `Alt` + `Shift` + `Z` pastes it once you click into a text box |
| Won't type into an app | Apps running as administrator and password fields are refused by design |
| First run stuck downloading | Needs internet once; restart the app to retry, or use the `-IncludeModels` zip |
| Slow on an older PC | Install the faster model: `.\scripts\install.ps1 -Model ggml-base.en-q8_0.bin` |
