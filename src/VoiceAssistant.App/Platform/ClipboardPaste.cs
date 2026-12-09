using System.Diagnostics;
using System.Runtime.InteropServices;
using VoiceAssistant.Core;

namespace VoiceAssistant.App.Platform;

/// <summary>
/// Inserts text by pasting, which every editor accepts atomically (synthesized Unicode keystrokes are dropped or garbled
/// by some apps, e.g. Windows 11 Notepad), and finds out whether the app took it.
/// <para>
/// The text goes on the clipboard with delayed rendering: a message-only window on a thread of its own owns the
/// clipboard and hands the text over only when an app asks for it (WM_RENDERFORMAT), which is how the paste is known to
/// be taken. The text is marked so Windows keeps it out of Clipboard History and cloud clipboard. The previous clipboard
/// comes back <see cref="GraceMs"/> after the text was first read (so an app still gets it when a clipboard monitor read
/// it first), or after <see cref="TakeTimeoutMs"/> if nothing read it, and only while the window still owns the
/// clipboard: if the user copied something new meanwhile, that stays.
/// </para>
/// If the clipboard can't be used that way, the text is pasted as before (set it, Ctrl+V, restore after
/// <see cref="RestoreDelayMs"/>) without knowing whether it was taken.
/// </summary>
internal static partial class ClipboardPaste
{
    private const int SetupTimeoutMs = 5000;
    private const int PressTimeoutMs = 5000;
    private const int RestoreTimeoutMs = 5000;
    private const string WindowClass = "VoiceAssistant.ClipboardPaste";
    private const uint CF_UNICODETEXT = 13;
    private const uint WM_RENDERFORMAT = 0x0305, WM_RENDERALLFORMATS = 0x0306, WM_DESTROYCLIPBOARD = 0x0307;
    private const uint GMEM_MOVEABLE = 0x0002;
    private const uint QS_ALLINPUT = 0x04FF, MWMO_INPUTAVAILABLE = 0x0004, PM_REMOVE = 0x0001, WAIT_FAILED = 0xFFFFFFFF;
    private const int ERROR_CLASS_ALREADY_EXISTS = 1410;
    private const nint HWND_MESSAGE = -3;

    /// <summary>Formats that keep the text out of Clipboard History and cloud clipboard (each a DWORD 0).</summary>
    internal static readonly string[] PrivacyFormats = ["ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard"];

    private static readonly object Gate = new();
    private static readonly Lazy<bool> WindowClassRegistered = new(RegisterWindowClass);

    // The paste whose window is on this thread, for its window procedure.
    [ThreadStatic]
    private static DelayedPaste? _current;

    private enum Offered
    {
        Ready,
        Failed,
        Busy,
    }

    /// <summary>How long an app gets to read the text after Ctrl+V before the paste counts as not taken.</summary>
    public static int TakeTimeoutMs { get; set; } = 3000;

    /// <summary>How long the text stays on the clipboard after it was first read.</summary>
    public static int GraceMs { get; set; } = 350;

    /// <summary>Without delayed rendering: how long the app gets to read the clipboard before it is restored.</summary>
    public static int RestoreDelayMs { get; set; } = 350;

    public static TypeResult Paste(string text) => Paste(text, static () => KeyboardInput.PressChord("Ctrl+V"));

    /// <param name="pressPaste">Asks the app in front to paste (Ctrl+V); tests read the clipboard instead.</param>
    internal static TypeResult Paste(string text, Action pressPaste)
    {
        lock (Gate)
        {
            var paste = new DelayedPaste(text);
            switch (paste.OfferText())
            {
                case Offered.Busy:
                    throw new TimeoutException("The clipboard is busy.");
                case Offered.Failed:
                    Log.Warn("paste: delayed rendering unavailable; pasted without knowing if it was taken");
                    PasteWithoutTracking(text, pressPaste, paste.Saved);
                    return TypeResult.Unknown;
            }

            try
            {
                paste.Press(pressPaste);
            }
            catch
            {
                paste.Abort();
                throw;
            }

            return paste.Result();
        }
    }

    /// <summary>
    /// The old way, when delayed rendering isn't possible: put the text on the clipboard, paste, and put the previous
    /// clipboard back after <see cref="RestoreDelayMs"/> unless something else changed it.
    /// </summary>
    /// <param name="saved">The clipboard as it was, if it was read already (it may have been emptied since).</param>
    private static void PasteWithoutTracking(string text, Action pressPaste, Saved? saved)
    {
        var previous = saved?.Data;
        uint ourSequence = 0;
        RunSta(() =>
        {
            if (saved is null)
            {
                previous = Snapshot();
            }

            var data = new System.Windows.DataObject();
            data.SetText(text, System.Windows.TextDataFormat.UnicodeText);
            foreach (var format in PrivacyFormats)
            {
                data.SetData(format, new MemoryStream([0, 0, 0, 0]));
            }

            SetWithRetry(data);
            ourSequence = GetClipboardSequenceNumber();
        });

        try
        {
            pressPaste();
            Thread.Sleep(RestoreDelayMs);
        }
        finally
        {
            RunSta(() =>
            {
                if (GetClipboardSequenceNumber() != ourSequence)
                {
                    // The user (or the app) put something new on the clipboard; leave it alone.
                    return;
                }

                if (previous is { } restore)
                {
                    SetWithRetry(restore);
                }
                else
                {
                    System.Windows.Clipboard.Clear();
                }
            });
        }
    }

    /// <summary>Copies every clipboard format that can be read, so it can be put back after pasting.</summary>
    private static System.Windows.DataObject? Snapshot()
    {
        var current = System.Windows.Clipboard.GetDataObject();
        if (current is null)
        {
            return null;
        }

        var copy = new System.Windows.DataObject();
        var any = false;
        foreach (var format in current.GetFormats(autoConvert: false))
        {
            try
            {
                var value = current.GetData(format, autoConvert: false);
                if (value is not null)
                {
                    copy.SetData(format, value);
                    any = true;
                }
            }
            catch (Exception ex) when (ex is COMException or OutOfMemoryException or ExternalException or InvalidOperationException)
            {
                // Some formats (delayed rendering, private handles) can't be copied; skip them.
            }
        }

        return any ? copy : null;
    }

    private static void SetWithRetry(System.Windows.IDataObject data)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(data, copy: true);
                return;
            }
            catch (COMException) when (attempt < 5)
            {
                // Another app has the clipboard open; try again shortly.
                Thread.Sleep(30);
            }
        }
    }

    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        })
        { IsBackground = true, Name = "Clipboard" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("The clipboard is busy.");
        }

        if (error is not null)
        {
            throw new InvalidOperationException("Couldn't use the clipboard: " + error.Message, error);
        }
    }

    private static unsafe bool RegisterWindowClass()
    {
        fixed (char* name = WindowClass)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WindowProc,
                hInstance = GetModuleHandleW(null),
                lpszClassName = (nint)name,
            };
            return RegisterClassExW(in windowClass) != 0 || Marshal.GetLastPInvokeError() == ERROR_CLASS_ALREADY_EXISTS;
        }
    }

    [UnmanagedCallersOnly]
    private static nint WindowProc(nint window, uint message, nint wParam, nint lParam)
    {
        try
        {
            if (_current is { } paste && paste.Window == window && paste.Handle(message, wParam))
            {
                return 0;
            }
        }
        catch (Exception ex)
        {
            // Nothing may escape into the system's call.
            Log.Warn($"paste: clipboard message 0x{message:X4} failed: {ex.GetType().Name}");
        }

        return DefWindowProcW(window, message, wParam, lParam);
    }

    private static long Ticks(int milliseconds) => milliseconds * Stopwatch.Frequency / 1000;

    /// <summary>The clipboard as it was before pasting (null: empty, or nothing that could be copied).</summary>
    private sealed record Saved(System.Windows.DataObject? Data);

    /// <summary>
    /// One paste: the thread whose message-only window owns the clipboard while the text is offered, and what became of
    /// the text. The window answers clipboard requests for the whole time, so no app is ever kept waiting.
    /// </summary>
    private sealed class DelayedPaste
    {
        private const int SettingUp = 0, Ready = 1, Failed = 2, Abandoned = 3;

        private readonly string _text;
        private readonly Thread _thread;
        private readonly ManualResetEventSlim _offered = new();
        private readonly ManualResetEventSlim _done = new();
        private readonly AutoResetEvent _wake = new(false);
        private int _state;
        private long _pastedAt;
        private long _readAt;
        private long _gaveUpAt;
        private volatile bool _abort;
        private volatile bool _lostOwnership;

        public DelayedPaste(string text)
        {
            _text = text;
            _thread = new Thread(Run) { IsBackground = true, Name = "Clipboard paste" };
            _thread.SetApartmentState(ApartmentState.STA);
        }

        /// <summary>The clipboard as it was, once read (null if it couldn't be).</summary>
        public Saved? Saved { get; private set; }

        public nint Window { get; private set; }

        /// <summary>Starts the thread and waits until the text is offered on the clipboard.</summary>
        public Offered OfferText()
        {
            _thread.Start();
            if (!_offered.Wait(SetupTimeoutMs) && Interlocked.CompareExchange(ref _state, Abandoned, SettingUp) == SettingUp)
            {
                // Reading the clipboard hangs (its owner doesn't answer). The thread leaves the clipboard as it was.
                return Offered.Busy;
            }

            _offered.Wait(SetupTimeoutMs);
            if (Volatile.Read(ref _state) == Ready)
            {
                return Offered.Ready;
            }

            // Let the thread finish (it may still own an empty clipboard) before pasting another way.
            _done.Wait(RestoreTimeoutMs);
            return Offered.Failed;
        }

        /// <summary>Presses Ctrl+V; the app then has <see cref="TakeTimeoutMs"/> to read the text.</summary>
        public void Press(Action pressPaste)
        {
            Volatile.Write(ref _pastedAt, Stopwatch.GetTimestamp());
            try
            {
                pressPaste();
            }
            finally
            {
                _wake.Set();
            }
        }

        /// <summary>The paste failed: put the previous clipboard back at once.</summary>
        public void Abort()
        {
            _abort = true;
            _wake.Set();
            _done.Wait(RestoreTimeoutMs);
        }

        /// <summary>Waits until the text was read (plus the grace) or nothing read it in time, and the clipboard is restored.</summary>
        public TypeResult Result()
        {
            if (!_done.Wait(TakeTimeoutMs + GraceMs + PressTimeoutMs + RestoreTimeoutMs))
            {
                Log.Warn("paste: the clipboard thread didn't finish in time");
            }

            var pastedAt = Volatile.Read(ref _pastedAt);
            var readAt = Volatile.Read(ref _readAt);
            if (readAt != 0)
            {
                return new TypeResult(TypeOutcome.Taken, readAt > pastedAt ? Stopwatch.GetElapsedTime(pastedAt, readAt) : TimeSpan.Zero);
            }

            var gaveUpAt = Volatile.Read(ref _gaveUpAt);
            return new TypeResult(TypeOutcome.NotTaken, Stopwatch.GetElapsedTime(pastedAt, gaveUpAt != 0 ? gaveUpAt : Stopwatch.GetTimestamp()));
        }

        /// <summary>Clipboard messages to the window; true when handled.</summary>
        public bool Handle(uint message, nint wParam)
        {
            switch (message)
            {
                case WM_RENDERFORMAT:
                    // An app asks for the text: hand it over. The first request is the paste being taken.
                    if ((uint)wParam == CF_UNICODETEXT && Render() && Volatile.Read(ref _readAt) == 0)
                    {
                        Volatile.Write(ref _readAt, Stopwatch.GetTimestamp());
                    }

                    return true;

                case WM_RENDERALLFORMATS:
                    // The window closes while it still owns the clipboard. Windows asks even when nothing is left to
                    // render (an empty previous clipboard was restored), so render only while the text is still there:
                    // the restore failed, and the text beats an entry with nothing in it.
                    if (OpenClipboard(Window))
                    {
                        try
                        {
                            if (GetClipboardOwner() == Window && IsClipboardFormatAvailable(CF_UNICODETEXT))
                            {
                                Render();
                            }
                        }
                        finally
                        {
                            CloseClipboard();
                        }
                    }

                    return true;

                case WM_DESTROYCLIPBOARD:
                    // Something else emptied the clipboard (the user copied, or the restore began): it isn't ours any more.
                    _lostOwnership = true;
                    return true;

                default:
                    return false;
            }
        }

        private void Run()
        {
            _current = this;
            try
            {
                if (SetUp())
                {
                    WaitForTheApp();
                    Restore();
                }
            }
            catch (Exception ex)
            {
                // A background thread: nothing may escape, or the app would close.
                Log.Warn($"paste: clipboard failed: {ex.GetType().Name} 0x{ex.HResult:X8}");
            }
            finally
            {
                if (Volatile.Read(ref _gaveUpAt) == 0)
                {
                    Volatile.Write(ref _gaveUpAt, Stopwatch.GetTimestamp());
                }

                if (Window != 0)
                {
                    DestroyWindow(Window);
                    Window = 0;
                }

                _current = null;
                Interlocked.CompareExchange(ref _state, Failed, SettingUp);
                _offered.Set();
                _done.Set();
            }
        }

        /// <summary>Reads the clipboard as it is, then offers the text in its place. False if it isn't offered.</summary>
        private bool SetUp()
        {
            try
            {
                Saved = new Saved(Snapshot());
            }
            catch (Exception ex) when (ex is COMException or ExternalException or InvalidOperationException or OutOfMemoryException)
            {
                Log.Warn($"paste: couldn't read the clipboard: {ex.GetType().Name} 0x{ex.HResult:X8}");
                return false;
            }

            if (Volatile.Read(ref _state) == Abandoned)
            {
                return false;
            }

            var offered = OwnClipboardWithText();
            if (Interlocked.CompareExchange(ref _state, offered ? Ready : Failed, SettingUp) != SettingUp)
            {
                // The caller gave up waiting: put the clipboard back as it was.
                Restore();
                return false;
            }

            _offered.Set();
            return offered;
        }

        /// <summary>Owns the clipboard with the text offered (not yet given) and the privacy formats set.</summary>
        private bool OwnClipboardWithText()
        {
            if (!WindowClassRegistered.Value)
            {
                Log.Warn("paste: couldn't register the clipboard window class");
                return false;
            }

            Window = CreateWindowExW(0, WindowClass, null, 0, 0, 0, 0, 0, HWND_MESSAGE, 0, GetModuleHandleW(null), 0);
            if (Window == 0)
            {
                Log.Warn($"paste: couldn't create the clipboard window ({Marshal.GetLastPInvokeError()})");
                return false;
            }

            if (!OpenAnswering())
            {
                Log.Warn("paste: the clipboard is held open by another app");
                return false;
            }

            try
            {
                if (!EmptyClipboard())
                {
                    return false;
                }

                // NULL data: the text is offered, and handed over only when an app asks for it.
                SetClipboardData(CF_UNICODETEXT, 0);
                if (!IsClipboardFormatAvailable(CF_UNICODETEXT))
                {
                    return false;
                }

                foreach (var name in PrivacyFormats)
                {
                    if (!SetZeroDword(RegisterClipboardFormatW(name)))
                    {
                        // Never offer the text without them: it would land in Clipboard History.
                        EmptyClipboard();
                        return false;
                    }
                }

                return true;
            }
            finally
            {
                CloseClipboard();
            }
        }

        /// <summary>Answers clipboard requests until the text was read (plus the grace), nothing read it in time, or the clipboard changed hands.</summary>
        private void WaitForTheApp()
        {
            var offeredAt = Stopwatch.GetTimestamp();
            while (!_abort && !_lostOwnership)
            {
                var pastedAt = Volatile.Read(ref _pastedAt);
                var readAt = Volatile.Read(ref _readAt);
                var deadline = pastedAt == 0 ? offeredAt + Ticks(PressTimeoutMs)
                    : readAt != 0 ? Math.Max(readAt, pastedAt) + Ticks(GraceMs)
                    : pastedAt + Ticks(TakeTimeoutMs);
                var remaining = deadline - Stopwatch.GetTimestamp();
                if (remaining <= 0)
                {
                    break;
                }

                Answer((uint)Math.Ceiling(remaining * 1000.0 / Stopwatch.Frequency));
            }

            Volatile.Write(ref _gaveUpAt, Stopwatch.GetTimestamp());
        }

        /// <summary>Puts the previous clipboard back, unless something else owns the clipboard now (the user copied something new).</summary>
        private void Restore()
        {
            if (Window == 0)
            {
                return;
            }

            if (_lostOwnership)
            {
                Log.Info("paste: the clipboard changed meanwhile, so it was left as it is");
                return;
            }

            if (!OpenAnswering())
            {
                Log.Warn("paste: couldn't open the clipboard to restore it");
                return;
            }

            try
            {
                if (_lostOwnership || GetClipboardOwner() != Window)
                {
                    Log.Info("paste: the clipboard changed meanwhile, so it was left as it is");
                    return;
                }

                // Withdraws the text: from here on nothing can ask the window for it.
                EmptyClipboard();
            }
            finally
            {
                CloseClipboard();
            }

            if (Saved?.Data is { } previous)
            {
                SetWithRetry(previous);
            }
        }

        /// <summary>Opens the clipboard for the window, retrying while another app has it open and answering requests meanwhile.</summary>
        private bool OpenAnswering()
        {
            for (var attempt = 0; attempt < 40; attempt++)
            {
                if (OpenClipboard(Window))
                {
                    return true;
                }

                Answer(15);
            }

            return false;
        }

        /// <summary>Waits up to <paramref name="milliseconds"/> for messages (or a wake-up) and handles them.</summary>
        private void Answer(uint milliseconds)
        {
            var wake = _wake.SafeWaitHandle.DangerousGetHandle();
            if (MsgWaitForMultipleObjectsEx(1, in wake, milliseconds, QS_ALLINPUT, MWMO_INPUTAVAILABLE) == WAIT_FAILED)
            {
                // Never spin: wait a little the plain way instead.
                Thread.Sleep(10);
            }

            while (PeekMessageW(out var message, 0, 0, 0, PM_REMOVE))
            {
                TranslateMessage(in message);
                DispatchMessageW(in message);
            }
        }

        /// <summary>Puts the text on the clipboard as a null-terminated UTF-16 block (answering WM_RENDERFORMAT).</summary>
        private bool Render()
        {
            var memory = GlobalAlloc(GMEM_MOVEABLE, (nuint)((_text.Length + 1) * sizeof(char)));
            if (memory == 0)
            {
                return false;
            }

            var target = GlobalLock(memory);
            if (target == 0)
            {
                GlobalFree(memory);
                return false;
            }

            Marshal.Copy(_text.ToCharArray(), 0, target, _text.Length);
            Marshal.WriteInt16(target, _text.Length * sizeof(char), 0);
            GlobalUnlock(memory);
            if (SetClipboardData(CF_UNICODETEXT, memory) != 0)
            {
                return true;
            }

            GlobalFree(memory);
            return false;
        }

        private static bool SetZeroDword(uint format)
        {
            if (format == 0)
            {
                return false;
            }

            var memory = GlobalAlloc(GMEM_MOVEABLE, sizeof(int));
            if (memory == 0)
            {
                return false;
            }

            var target = GlobalLock(memory);
            if (target == 0)
            {
                GlobalFree(memory);
                return false;
            }

            Marshal.WriteInt32(target, 0);
            GlobalUnlock(memory);
            if (SetClipboardData(format, memory) != 0)
            {
                return true;
            }

            GlobalFree(memory);
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public nint lpszMenuName;
        public nint lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public nint hwnd;
        public uint message;
        public nint wParam;
        public nint lParam;
        public uint time;
        public int ptX;
        public int ptY;
        public uint lPrivate;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial ushort RegisterClassExW(in WNDCLASSEXW windowClass);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(uint exStyle, string className, string? windowName, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessageW(out MSG message, nint window, uint filterMin, uint filterMax, uint remove);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(in MSG message);

    [LibraryImport("user32.dll")]
    private static partial nint DispatchMessageW(in MSG message);

    [LibraryImport("user32.dll")]
    private static partial uint MsgWaitForMultipleObjectsEx(uint count, in nint handles, uint milliseconds, uint wakeMask, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(nint owner);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyClipboard();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetClipboardData(uint format, nint data);

    [LibraryImport("user32.dll")]
    private static partial nint GetClipboardOwner();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsClipboardFormatAvailable(uint format);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormatW(string name);

    [LibraryImport("user32.dll")]
    private static partial uint GetClipboardSequenceNumber();

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalAlloc(uint flags, nuint bytes);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalLock(nint memory);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint memory);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalFree(nint memory);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandleW(string? moduleName);
}
