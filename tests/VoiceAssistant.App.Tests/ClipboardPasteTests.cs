using System.Diagnostics;
using System.Runtime.InteropServices;
using VoiceAssistant.App.Platform;
using VoiceAssistant.Core;

namespace VoiceAssistant.App.Tests;

/// <summary>
/// The paste on the real Windows clipboard (delayed rendering): the text is taken when an app reads it, it is kept out of
/// Clipboard History and cloud clipboard, the previous clipboard comes back afterwards, and something copied meanwhile is
/// never overwritten. Every test overwrites the clipboard of the machine it runs on, so they run only in the CI step that
/// sets <c>VOICE_ASSISTANT_CLIPBOARD_TESTS=1</c> on GitHub Actions (<c>--filter Category=Clipboard</c>); everywhere else
/// leave them out with <c>--filter "Category!=Clipboard&amp;Category!=Performance"</c>. On a machine without a usable
/// clipboard they fail.
/// </summary>
[Trait("Category", "Clipboard")]
public class ClipboardPasteTests
{
    private const uint CF_UNICODETEXT = 13;
    private const string Previous = "Clipboard test: copied before the paste";
    private const string Dictated = "Clipboard test: the dictated words";
    private const string CopiedMeanwhile = "Clipboard test: copied during the paste";

    public ClipboardPasteTests()
    {
        // CI=true alone isn't enough: some tools set it on ordinary PCs.
        if (Environment.GetEnvironmentVariable("VOICE_ASSISTANT_CLIPBOARD_TESTS") != "1"
            || !string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "These tests overwrite this machine's clipboard, so they run only in CI (GITHUB_ACTIONS=true and VOICE_ASSISTANT_CLIPBOARD_TESTS=1, set in .github/workflows/ci.yml).");
        }
    }

    [Fact]
    public void Text_an_app_reads_is_taken_and_the_previous_clipboard_comes_back_after_the_grace()
    {
        SetText(Previous);
        string? read = null;
        long readAt = 0;
        Thread? app = null;

        var result = ClipboardPaste.Paste(Dictated, () => app = Start(() =>
        {
            read = ReadText();
            readAt = Stopwatch.GetTimestamp();
        }));
        var returnedAt = Stopwatch.GetTimestamp();
        Assert.True(app!.Join(5000));

        Assert.Equal(TypeOutcome.Taken, result.Outcome);
        Assert.InRange(result.Waited, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        Assert.Equal(Dictated, read);
        Assert.True(
            Stopwatch.GetElapsedTime(readAt, returnedAt) >= TimeSpan.FromMilliseconds(ClipboardPaste.GraceMs - 50),
            "The previous clipboard came back before the grace was over.");
        Assert.Equal(Previous, ReadText());
    }

    [Fact]
    public void An_app_reading_after_a_clipboard_monitor_still_gets_the_text()
    {
        SetText(Previous);
        string? monitor = null;
        string? app = null;
        Thread? readers = null;

        var result = ClipboardPaste.Paste(Dictated, () => readers = Start(() =>
        {
            monitor = ReadText();
            Thread.Sleep(150);
            app = ReadText();
        }));
        Assert.True(readers!.Join(5000));

        Assert.Equal(TypeOutcome.Taken, result.Outcome);
        Assert.Equal(Dictated, monitor);
        Assert.Equal(Dictated, app);
        Assert.Equal(Previous, ReadText());
    }

    [Fact]
    public void A_slow_app_reading_1_5_s_after_ctrl_v_gets_the_text_and_the_previous_clipboard_comes_back()
    {
        // The old paste restored the clipboard after 350 ms, so an app this slow pasted the previous clipboard instead.
        SetText(Previous);
        string? read = null;
        long readAt = 0;
        Thread? app = null;

        var result = ClipboardPaste.Paste(Dictated, () => app = Start(() =>
        {
            Thread.Sleep(1500);
            read = ReadText();
            readAt = Stopwatch.GetTimestamp();
        }));
        var returnedAt = Stopwatch.GetTimestamp();
        Assert.True(app!.Join(5000));

        Assert.Equal(TypeOutcome.Taken, result.Outcome);
        Assert.InRange(result.Waited.TotalMilliseconds, 1450, ClipboardPaste.TakeTimeoutMs);
        Assert.Equal(Dictated, read);
        Assert.True(
            Stopwatch.GetElapsedTime(readAt, returnedAt) >= TimeSpan.FromMilliseconds(ClipboardPaste.GraceMs - 50),
            "The previous clipboard came back before the grace was over.");
        Assert.Equal(Previous, ReadText());
    }

    [Fact]
    public void Text_nothing_reads_is_not_taken_and_the_previous_clipboard_comes_back()
    {
        SetText(Previous);
        var offered = false;
        var privacy = new List<byte[]?>();
        var watch = Stopwatch.StartNew();

        // What a clipboard monitor sees, without reading the text itself.
        var result = ClipboardPaste.Paste(Dictated, () => Assert.True(Start(() =>
        {
            offered = IsClipboardFormatAvailable(CF_UNICODETEXT);
            privacy.AddRange(ClipboardPaste.PrivacyFormats.Select(ReadFormat));
        }).Join(5000)));
        watch.Stop();

        Assert.Equal(TypeOutcome.NotTaken, result.Outcome);
        Assert.InRange(watch.ElapsedMilliseconds, ClipboardPaste.TakeTimeoutMs - 100, ClipboardPaste.TakeTimeoutMs + 3000);
        Assert.InRange(result.Waited.TotalMilliseconds, ClipboardPaste.TakeTimeoutMs - 100, ClipboardPaste.TakeTimeoutMs + 1000);
        Assert.True(offered);
        Assert.Equal(3, privacy.Count);
        Assert.All(privacy, data =>
        {
            // Kept out of Clipboard History and cloud clipboard: each format holds a DWORD 0.
            Assert.NotNull(data);
            Assert.True(data.Length >= 4);
            Assert.Equal(0, BitConverter.ToInt32(data, 0));
        });
        Assert.Equal(Previous, ReadText());
    }

    [Fact]
    public void Something_copied_before_the_text_is_read_is_left_alone()
    {
        SetText(Previous);
        var watch = Stopwatch.StartNew();

        var result = ClipboardPaste.Paste(Dictated, () => SetText(CopiedMeanwhile));
        watch.Stop();

        // Nothing got the text, and there's no point waiting for a read that can't come.
        Assert.Equal(TypeOutcome.NotTaken, result.Outcome);
        Assert.True(watch.ElapsedMilliseconds < ClipboardPaste.TakeTimeoutMs, $"Waited {watch.ElapsedMilliseconds} ms after the clipboard changed hands.");
        Assert.Equal(CopiedMeanwhile, ReadText());
    }

    [Fact]
    public void Something_copied_after_the_text_was_read_is_left_alone()
    {
        SetText(Previous);
        string? read = null;

        var result = ClipboardPaste.Paste(Dictated, () =>
        {
            read = ReadText();
            SetText(CopiedMeanwhile);
        });

        Assert.Equal(TypeOutcome.Taken, result.Outcome);
        Assert.Equal(Dictated, read);
        Assert.Equal(CopiedMeanwhile, ReadText());
    }

    [Fact]
    public void An_empty_clipboard_is_empty_again_afterwards()
    {
        Clear();
        string? read = null;

        var result = ClipboardPaste.Paste(Dictated, () => Assert.True(Start(() => read = ReadText()).Join(5000)));

        Assert.Equal(TypeOutcome.Taken, result.Outcome);
        Assert.Equal(Dictated, read);
        Assert.Null(ReadText());
    }

    private static Thread Start(Action action)
    {
        var thread = new Thread(() => action()) { IsBackground = true, Name = "Clipboard reader" };
        thread.Start();
        return thread;
    }

    /// <summary>Reads the clipboard's text the way a pasting app does (GetClipboardData); null if there's none.</summary>
    private static string? ReadText()
    {
        Open();
        try
        {
            var data = GetClipboardData(CF_UNICODETEXT);
            if (data == 0)
            {
                return null;
            }

            var text = GlobalLock(data);
            try
            {
                return Marshal.PtrToStringUni(text);
            }
            finally
            {
                GlobalUnlock(data);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static byte[]? ReadFormat(string name)
    {
        var format = RegisterClipboardFormat(name);
        Open();
        try
        {
            var data = GetClipboardData(format);
            if (data == 0)
            {
                return null;
            }

            var bytes = new byte[(int)GlobalSize(data)];
            var source = GlobalLock(data);
            try
            {
                Marshal.Copy(source, bytes, 0, bytes.Length);
                return bytes;
            }
            finally
            {
                GlobalUnlock(data);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static void Clear()
    {
        Open();
        try
        {
            Assert.True(EmptyClipboard(), "Couldn't empty the clipboard.");
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>Copies text the way an app does: through OLE, from an STA thread, waiting while the clipboard is busy.</summary>
    private static void SetText(string text)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    System.Windows.Clipboard.SetDataObject(new System.Windows.DataObject(System.Windows.DataFormats.UnicodeText, text), copy: true);
                    return;
                }
                catch (COMException) when (attempt < 20)
                {
                    Thread.Sleep(50);
                }
                catch (Exception ex)
                {
                    error = ex;
                    return;
                }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(10000), "Copying to the clipboard hung.");
        if (error is not null)
        {
            throw new InvalidOperationException("Couldn't copy to the clipboard: " + error.Message, error);
        }
    }

    /// <summary>Opens the clipboard without an owner window, retrying while another app has it open.</summary>
    private static void Open()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (OpenClipboard(0))
            {
                return;
            }

            Thread.Sleep(20);
        }

        throw new InvalidOperationException($"The clipboard can't be opened on this machine (error {Marshal.GetLastWin32Error()}).");
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(nint owner);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    private static extern nint GetClipboardData(uint format);

    [DllImport("user32.dll")]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string name);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalLock(nint memory);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(nint memory);

    [DllImport("kernel32.dll")]
    private static extern nuint GlobalSize(nint memory);
}
