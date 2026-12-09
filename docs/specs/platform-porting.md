# Platform porting guide

How each capability maps to platform APIs. Windows is implemented; the other columns are the plan and the known
limits. **Verify the starred (\*) items with a spike before committing to a design.**

## Architecture to keep

| Layer | Windows (reference) | Port |
|---|---|---|
| Core behaviour: parser, matcher, resolver, state machine, formatter, segmenter, live preview | C# `src/VoiceAssistant.Core` (no OS calls) | Re-implement in the platform language (Swift / Kotlin), **porting the unit tests with the same inputs and expected outputs**. Alternatively share the C# core via .NET on macOS/Android if the app shell allows it |
| Speech | whisper.cpp via Whisper.net; Silero via whisper.cpp | whisper.cpp directly (C API): Metal / Core ML on Apple, NDK + optional GPU on Android; same models and SHA-256s |
| Platform layer | `IDesktop` (`src/VoiceAssistant.Core/IDesktop.cs`) implemented with Win32 + UI Automation | Same operations with the platform's accessibility/input APIs |
| Idea board: notes, lists, reminder times, voice grammar, store | C# `src/VoiceAssistant.Board` (no OS calls) | Port with its tests (`tests/VoiceAssistant.Board.Tests`), like the core. Reminder pop-ups become system notifications (`UNUserNotificationCenter`, Android `AlarmManager` + notification) |
| Shell | WPF app window (Home, Idea board, Settings, Help) + tray, pill window, marker overlay, reminder cards | Menu-bar app (macOS), foreground service + overlay (Android), app + keyboard (iOS) |

## Capability map

| Capability | Windows | macOS | Android | iOS |
|---|---|---|---|---|
| **Tap-to-dictate hotkey** (tap to start, tap again to finish; never hold) | Low-level keyboard hook: tap Ctrl+Win | `CGEventTap` on `flagsChanged`: tap **Fn/Globe** (Input Monitoring permission) | Not global. Tap a floating button or a keyboard (IME) mic key to start, tap it again to finish | Keyboard extension key (\*keyboards can't use the microphone: hand off to the container app to record) |
| **Always-listening wake word** | Microphone stream in the tray app | Same (menu-bar app) | Foreground service with microphone type and a persistent notification | Not allowed in the background; in-app only |
| **Insert text** | Clipboard paste (history/cloud excluded) or `SendInput` Unicode | `NSPasteboard` + Cmd+V via `CGEvent` (mark transient/concealed types); or `AXUIElementSetAttributeValue` on `kAXSelectedTextAttribute` | `ACTION_SET_TEXT` / paste on the focused node, or an IME that commits text | Keyboard extension `insertText` |
| **Know the paste was taken** (“Typed into …”, else save the dictation on the board) | Clipboard delayed rendering: `SetClipboardData(CF_UNICODETEXT, NULL)` from a message-only window; `WM_RENDERFORMAT` = taken; restore 350 ms later, or after 3 s if not taken, only while still the owner (`WM_DESTROYCLIPBOARD` = someone copied) | Lazy pasteboard data: an `NSPasteboardItem` with an `NSPasteboardItemDataProvider`; `pasteboard(_:item:provideDataForType:)` = taken; `pasteboardFinishedWithDataProvider(_:)` = someone else took the pasteboard; restore only if `changeCount` is still ours | `ACTION_SET_TEXT` returns whether it worked | `insertText` always lands in the field |
| **Remember the front window when dictation starts** | `GetForegroundWindow` (top-level, + process id) at the first Ctrl+Win tap | `NSWorkspace.frontmostApplication` + its `AXFocusedWindow` at the Fn tap | The active window's id | Not needed (the keyboard is in the field) |
| **App name for “Typed into …”** | Profile name, else the executable's `FileDescription` (“Google Chrome”), else the process name; never the window title | `NSRunningApplication.localizedName` | App label from `PackageManager` | Not needed |
| **Password field check** | UIA `IsPassword` | `kAXSecureTextFieldSubrole`; `IsSecureEventInputEnabled()` | `AccessibilityNodeInfo.isPassword()` | Secure fields block custom keyboards automatically |
| **Elevated / protected targets** | Process elevation check | Secure input mode (above) | Not applicable | Not applicable |
| **Foreground window identity** | `GetForegroundWindow` + process id | `NSWorkspace.frontmostApplication` + `AXFocusedWindow` | `AccessibilityWindowInfo` of the active window | Not available |
| **Open / switch app** | `ShellExecute`, `SetForegroundWindow` | `NSWorkspace.openApplication`, `NSRunningApplication.activate` | Launch intent; switching via recents is limited | Not available (URL schemes only) |
| **List clickable elements** | UIA cached `FindAll` (buttons, links, tabs, list/tree/menu items, grid rows/cells such as WhatsApp Web's chat list; grid rows get a real click, since a programmatic select only highlights them) | `AXUIElement` tree (`AXButton`, `AXLink`, `AXRadioButton`, `AXRow`, …) | `AccessibilityNodeInfo` tree (`isClickable`) | Not available |
| **Click** | UIA Invoke/Select/Toggle/ExpandCollapse; `SendInput` mouse fallback | `AXPress` action; `CGEvent` mouse fallback | `performAction(ACTION_CLICK)`; `dispatchGesture` tap fallback | Not available |
| **Browser tabs** | UIA `TabItem` in the top row of the tab strip; Select | Chrome/Edge expose tabs to AX (\*); Safari via AppleScript `current tab` (Automation permission) | Chrome tabs aren't listed outside the tab switcher (\*): offer “next/previous tab” only | Not available |
| **Focus a text box** | UIA `SetFocus`, click fallback, verify focused element | `kAXFocusedAttribute = true`, verify `AXFocusedUIElement` | `ACTION_FOCUS` / `ACTION_CLICK`, verify `findFocus(FOCUS_INPUT)` | Not available |
| **Number badges / outline overlay** | Click-through topmost WPF window | Borderless `NSPanel`, `ignoresMouseEvents`, high window level | `TYPE_ACCESSIBILITY_OVERLAY` | Not available |
| **Status pill** | Topmost no-activate WPF window | Non-activating `NSPanel` | Accessibility overlay or bubble | In-app / keyboard UI |
| **Key shortcuts** (“copy”, “new tab”) | `SendInput` chords with Ctrl | `CGEvent` with Cmd | Global actions (back/home/recents) and node actions; most chords unavailable | Not available |
| **Clipboard hygiene** | `ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory = 0`, `CanUploadToCloudClipboard = 0` | `org.nspasteboard.TransientType`, `ConcealedType` | Avoid the clipboard; use `ACTION_SET_TEXT` | Not needed (keyboard inserts directly) |
| **AI brain: window list, activate, open a link** | `EnumWindows` (z-order) + `GetWindowPlacement` + monitor work area; `SetForegroundWindow`; `ShellExecute` of an https URL | `CGWindowListCopyWindowInfo` / AX windows; `AXRaise`; `NSWorkspace.open` | Accessibility windows; launch intents; `ACTION_VIEW` | Not available |
| **AI brain: is the focus inside the web page** (a browser's address bar must never get text, in any language) | UIA focused element with a `Document` ancestor | `AXFocusedUIElement` with an `AXWebArea` ancestor | Focused node inside a `WebView` / web content node | Not available |
| **AI brain: the model** | llama.cpp `llama-server` (Adreno OpenCL on Snapdragon, Vulkan on x64) on 127.0.0.1, in a job object | llama.cpp with Metal | llama.cpp (Vulkan/OpenCL) or the platform's on-device model | Platform model (in-app) |

## Permissions to request (and explain in onboarding)

| Platform | Permissions |
|---|---|
| Windows | Microphone (Settings › Privacy › Microphone › desktop apps). No admin rights. |
| macOS | Microphone; Accessibility (control other apps, read UI); Input Monitoring (Fn hotkey); Automation per browser if AppleScript is used for Safari tabs |
| Android | Record audio; Accessibility service (with an honest, accessibility-focused description, as Play policy requires); foreground service (microphone); overlay if the bubble is used |
| iOS | Microphone (app); Full Access for the keyboard only if it must talk to the app |

## Feature availability by platform

| Feature | Windows | macOS | Android | iOS |
|---|---|---|---|---|
| Tap-to-dictate into any app | ✅ | ✅ | ✅ (IME / button) | ✅ (keyboard, via app hand-off \*) |
| Live preview | ✅ | ✅ | ✅ | ✅ (in keyboard/app) |
| Hindi + English | ✅ | ✅ | ✅ | ✅ |
| Wake word + voice commands | ✅ | ✅ | ✅ (foreground service) | ⚠️ in-app only |
| Open / switch apps | ✅ | ✅ | ⚠️ open only | ❌ |
| Tabs by position/name | ✅ | ✅ (\* Chrome AX, Safari AppleScript) | ⚠️ next/previous only | ❌ |
| Click by name, numbers, confirmations | ✅ | ✅ | ✅ | ❌ |
| Start typing in a named box | ✅ | ✅ | ✅ | ❌ |
| AI brain (anything else, planned on the device) | ✅ | ⚠️ not ported | ⚠️ not ported | ❌ |

## Suggested order for macOS

1. Swift Package with the core logic + XCTest suites ported from `VoiceAssistant.Core.Tests` (parser, matcher, resolver,
   formatter, segmenter, controller with a fake desktop).
2. Menu-bar app: AVAudioEngine 16 kHz capture, whisper.cpp xcframework (Metal) with the same models, Silero VAD.
3. Fn tap-to-dictate + paste insertion + pill (level meter, live preview, “Transcribing…”) (the dictation-only app could ship here).
4. Wake word, core commands, `AXUIElement` desktop layer.
5. Navigation: AX scans, AXPress, tabs, overlay badges; run [acceptance-tests.md](acceptance-tests.md) N1–N9 with the
   same HTML pages in `tests/NavigationLab` opened in Chrome and Safari.
6. Build on GitHub's macOS runners; test on a real Mac (microphone, permissions and accessibility can't be emulated).
