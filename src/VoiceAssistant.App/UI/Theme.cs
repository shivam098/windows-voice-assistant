using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;

namespace VoiceAssistant.App.UI;

/// <summary>Shared look for the app window: colours, cards, headings and buttons (light, Windows 11-like).</summary>
internal static class Theme
{
    public static readonly WpfBrush Background = Hex("#F3F3F3");
    public static readonly WpfBrush Sidebar = Hex("#EBEBEB");
    public static readonly WpfBrush Card = Hex("#FFFFFF");
    public static readonly WpfBrush Border = Hex("#E0E0E0");
    public static readonly WpfBrush Text = Hex("#1B1B1B");
    public static readonly WpfBrush Muted = Hex("#5F6368");
    public static readonly WpfBrush Accent = Hex("#5B4BDB");
    public static readonly WpfBrush AccentSoft = Hex("#ECEAFD");
    public static readonly WpfBrush AccentHover = Hex("#4C3DC7");
    public static readonly WpfBrush AccentPressed = Hex("#3F31B0");
    public static readonly WpfBrush Danger = Hex("#C42B1C");
    public static readonly WpfBrush DangerSoft = Hex("#FDE7E9");
    public static readonly WpfBrush Warning = Hex("#8A5A00");

    /// <summary>Text boxes: a light fill, a soft outline and a darker bottom edge (Windows 11).</summary>
    public static readonly WpfBrush InputFill = Hex("#FBFBFB");
    public static readonly WpfBrush InputBorder = Hex("#D6D6D6");
    public static readonly WpfBrush InputBorderHover = Hex("#BDBDBD");
    public static readonly WpfBrush InputEdge = Hex("#8A8A8A");

    /// <summary>See-through layers for hover and pressed states, so they work on any background (white or a list colour).</summary>
    public static readonly WpfBrush HoverOverlay = Hex("#0F000000");
    public static readonly WpfBrush PressedOverlay = Hex("#1C000000");

    /// <summary>Keyboard focus ring (Windows 11 draws it in the text colour, not the accent).</summary>
    public static readonly WpfBrush FocusRing = Hex("#1B1B1B");

    /// <summary>A ticked-off note: a pale outlined card.</summary>
    public static readonly WpfBrush DoneCard = Hex("#F9F9F9");
    public static readonly WpfBrush DoneEdge = Hex("#DADADA");

    /// <summary>Words that match the board search.</summary>
    public static readonly WpfBrush SearchMatch = Hex("#DCD7FB");

    /// <summary>A see-through white chip on a note (a reminder's time).</summary>
    public static readonly WpfBrush ChipFill = Hex("#99FFFFFF");

    public static readonly IReadOnlyDictionary<VoiceAssistant.Board.BoardList, WpfBrush> ListColours = new Dictionary<VoiceAssistant.Board.BoardList, WpfBrush>
    {
        [VoiceAssistant.Board.BoardList.Ideas] = Hex("#FFF4B8"),
        [VoiceAssistant.Board.BoardList.Brainstorm] = Hex("#D9F2FF"),
        [VoiceAssistant.Board.BoardList.Todo] = Hex("#DDF5E3"),
        [VoiceAssistant.Board.BoardList.Reminders] = Hex("#FFE1E1"),
    };

    /// <summary>The outline of a note in each list's colour.</summary>
    public static readonly IReadOnlyDictionary<VoiceAssistant.Board.BoardList, WpfBrush> ListEdges = new Dictionary<VoiceAssistant.Board.BoardList, WpfBrush>
    {
        [VoiceAssistant.Board.BoardList.Ideas] = Hex("#E6D282"),
        [VoiceAssistant.Board.BoardList.Brainstorm] = Hex("#A8D6EE"),
        [VoiceAssistant.Board.BoardList.Todo] = Hex("#A9DAB6"),
        [VoiceAssistant.Board.BoardList.Reminders] = Hex("#F0B4B4"),
    };

    /// <summary>
    /// Secondary text on each list's colour: a dark shade of that colour rather than grey, at least 4.5:1 against it.
    /// </summary>
    public static readonly IReadOnlyDictionary<VoiceAssistant.Board.BoardList, WpfBrush> ListInk = new Dictionary<VoiceAssistant.Board.BoardList, WpfBrush>
    {
        [VoiceAssistant.Board.BoardList.Ideas] = Hex("#6E5600"),
        [VoiceAssistant.Board.BoardList.Brainstorm] = Hex("#2F5F7D"),
        [VoiceAssistant.Board.BoardList.Todo] = Hex("#2D6741"),
        [VoiceAssistant.Board.BoardList.Reminders] = Hex("#8C3B3B"),
    };

    public static string ListName(VoiceAssistant.Board.BoardList list) => list switch
    {
        VoiceAssistant.Board.BoardList.Ideas => "Ideas",
        VoiceAssistant.Board.BoardList.Brainstorm => "Brainstorm",
        VoiceAssistant.Board.BoardList.Todo => "To-do",
        _ => "Reminders",
    };

    public static SolidColorBrush Hex(string hex)
    {
        var brush = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    public static TextBlock Heading(string text, double size = 24) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = FontWeights.SemiBold,
        Foreground = Text,
        Margin = new Thickness(0, 0, 0, 12),
    };

    public static TextBlock Label(string text, double size = 13, WpfBrush? brush = null, bool wrap = true) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = brush ?? Text,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
    };

    public static Border CardOf(UIElement child, WpfBrush? background = null, Thickness? padding = null) => new()
    {
        Background = background ?? Card,
        BorderBrush = Border,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = padding ?? new Thickness(16),
        Margin = new Thickness(0, 0, 0, 12),
        Child = child,
    };

    public static System.Windows.Controls.Button Button(string text, RoutedEventHandler onClick, bool primary = false)
    {
        var normal = primary ? Color("#5B4BDB") : Color("#FFFFFF");
        var button = new System.Windows.Controls.Button
        {
            Content = text,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 8, 0),
            FontSize = 13,
            Cursor = System.Windows.Input.Cursors.Hand,
            Foreground = primary ? Brushes.White : Text,
            BorderBrush = primary ? Accent : Border,
        };
        Animate(button, normal, primary ? Color("#4C3DC7") : Color("#F3F3F3"), primary ? Color("#3F31B0") : Color("#E6E6E6"));
        button.Click += onClick;
        return button;
    }

    /// <summary>
    /// A flat, rounded look (no default Windows chrome) whose background eases between its normal, hover and pressed
    /// colours. <paramref name="normal"/> can be changed later through <see cref="SetRestColor"/> (selected nav item).
    /// </summary>
    public static void Animate(System.Windows.Controls.Button button, WpfColor normal, WpfColor hover, WpfColor pressed)
    {
        var brush = Motion.Live(normal);
        button.Background = brush;
        button.Template = FlatButton;
        button.Tag = normal;
        WpfColor Rest() => button.Tag is WpfColor c ? c : normal;
        button.MouseEnter += (_, _) => Motion.ToColor(brush, hover);
        button.MouseLeave += (_, _) => Motion.ToColor(brush, Rest());
        button.PreviewMouseLeftButtonDown += (_, _) => Motion.ToColor(brush, pressed, 60);
        button.PreviewMouseLeftButtonUp += (_, _) => Motion.ToColor(brush, button.IsMouseOver ? hover : Rest(), 120);
    }

    /// <summary>Changes the colour a button rests at (and eases to it unless the mouse is over it).</summary>
    public static void SetRestColor(System.Windows.Controls.Button button, WpfColor color)
    {
        button.Tag = color;
        if (!button.IsMouseOver && button.Background is SolidColorBrush brush && !brush.IsFrozen)
        {
            Motion.ToColor(brush, color);
        }
    }

    public static WpfColor Color(string hex) => (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);

    private static readonly ControlTemplate FlatButton = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
        """
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
          <Border x:Name="Chrome" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                  BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" Padding="{TemplateBinding Padding}" SnapsToDevicePixels="True">
            <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" RecognizesAccessKey="True" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Chrome" Property="Opacity" Value="0.5" /></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
}
