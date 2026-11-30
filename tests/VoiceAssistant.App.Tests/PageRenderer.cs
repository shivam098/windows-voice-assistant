using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VoiceAssistant.App.Tests;

/// <summary>
/// Lays a page out at a given size and draws it to a PNG, without any window: nothing appears on screen or takes
/// focus. PNGs go to the test output (renders/) and, when set, to the folder named by IDEA_BOARD_RENDERS.
/// </summary>
internal static class PageRenderer
{
    /// <summary>The page area of the default window (1180 × 760, minus the frame and the 230 px sidebar).</summary>
    public static readonly Size Default = new(934, 721);

    /// <summary>The page area at the window's minimum size (900 × 560).</summary>
    public static readonly Size Minimum = new(654, 521);

    private const double Scale = 1.5;

    /// <summary>Wraps the page the way the window does (its font and pixel snapping) and lays it out.</summary>
    public static FrameworkElement Host(UIElement page, Size size)
    {
        var host = new System.Windows.Controls.Border
        {
            Child = page,
            UseLayoutRounding = true,
            Width = size.Width,
            Height = size.Height,
        };
        System.Windows.Documents.TextElement.SetFontFamily(host, new FontFamily("Segoe UI Variable Text, Segoe UI"));
        Layout(host, size);
        return host;
    }

    public static void Layout(FrameworkElement host, Size size)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            host.Measure(size);
            host.Arrange(new Rect(size));
            host.UpdateLayout();
            Sta.DoEvents();
        }
    }

    /// <summary>Draws an element that can't be hosted (a menu) at its own size, on the page background.</summary>
    public static string SaveAlone(FrameworkElement element, string name)
    {
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = element.DesiredSize;
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        Sta.DoEvents();
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(UI.Theme.Background, null, new Rect(0, 0, size.Width + 32, size.Height + 32));
            dc.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null, new Rect(16, 16, size.Width, size.Height));
        }

        return Write(visual, new Size(size.Width + 32, size.Height + 32), name);
    }

    public static string Save(FrameworkElement host, string name)
    {
        Layout(host, new Size(host.Width, host.Height));
        return Write(host, new Size(host.Width, host.Height), name);
    }

    private static string Write(Visual visual, Size size, string name)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(size.Width * Scale), (int)Math.Ceiling(size.Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var png = new MemoryStream();
        encoder.Save(png);

        string? written = null;
        foreach (var folder in Folders())
        {
            Directory.CreateDirectory(folder);
            written = Path.Combine(folder, name + ".png");
            File.WriteAllBytes(written, png.ToArray());
        }

        return written!;
    }

    private static IEnumerable<string> Folders()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "renders");
        if (Environment.GetEnvironmentVariable("IDEA_BOARD_RENDERS") is { Length: > 0 } extra)
        {
            yield return extra;
        }
    }

    public static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        var stack = new Stack<DependencyObject>([root]);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is T match)
            {
                yield return match;
            }

            for (var c = VisualTreeHelper.GetChildrenCount(node) - 1; c >= 0; c--)
            {
                stack.Push(VisualTreeHelper.GetChild(node, c));
            }
        }
    }
}
