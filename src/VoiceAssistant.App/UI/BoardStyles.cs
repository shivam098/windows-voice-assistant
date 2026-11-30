using System.Windows;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;

namespace VoiceAssistant.App.UI;

/// <summary>Segoe Fluent Icons glyphs (Segoe MDL2 Assets on Windows 10 has the same code points).</summary>
internal static class Glyphs
{
    public const string Font = "Segoe Fluent Icons, Segoe MDL2 Assets";
    public const string Add = "\uE710";
    public const string Close = "\uE711";
    public const string More = "\uE712";
    public const string Microphone = "\uE720";
    public const string Search = "\uE721";
    public const string Check = "\uE73E";
    public const string Delete = "\uE74D";
    public const string Undo = "\uE7A7";
    public const string Warning = "\uE7BA";
    public const string Clock = "\uE823";
    public const string Open = "\uE8A7";
    public const string Copy = "\uE8C8";
}

/// <summary>The board's type scale and spacing (a 4 px grid). Sizes match the rest of the app (13 controls, 15 card titles, 24 page titles).</summary>
internal static class Ramp
{
    public const double Caption = 12;
    public const double Control = 13;
    public const double Body = 14;
    public const double Subtitle = 15;
    public const double Title = 24;

    /// <summary>Note text: 14 px on a 20 px line, so a note can be cut to a whole number of lines.</summary>
    public const double BodyLine = 20;

    public const double S4 = 4;
    public const double S8 = 8;
    public const double S12 = 12;
    public const double S16 = 16;
    public const double S24 = 24;
}

/// <summary>
/// A text box with a leading icon, a placeholder that stays until you type, and an optional trailing element (a clear
/// button, a shortcut hint). Styled by <c>Board.Input</c>: Windows 11's soft outline, darker bottom edge and accent
/// underline when focused.
/// </summary>
public sealed class BoardInput : System.Windows.Controls.TextBox
{
    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(BoardInput), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(BoardInput), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty TrailingProperty =
        DependencyProperty.Register(nameof(Trailing), typeof(object), typeof(BoardInput), new PropertyMetadata(null));

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public object? Trailing
    {
        get => GetValue(TrailingProperty);
        set => SetValue(TrailingProperty, value);
    }
}

/// <summary>
/// The idea board's control styles: slim scroll bars, text boxes, check boxes, buttons, list chips, menus and tool tips,
/// with hover, pressed, focus and disabled states. Local to the board page (no app-wide theme). Colours come from
/// <see cref="Theme"/>; each page gets its own copy, parsed on its thread.
/// </summary>
internal static class BoardStyles
{
    public static ResourceDictionary Create()
    {
        var brushes = string.Concat(new (string Key, WpfBrush Brush)[]
        {
            ("Board.Text", Theme.Text),
            ("Board.Muted", Theme.Muted),
            ("Board.Card", Theme.Card),
            ("Board.Border", Theme.Border),
            ("Board.Accent", Theme.Accent),
            ("Board.AccentHover", Theme.AccentHover),
            ("Board.AccentPressed", Theme.AccentPressed),
            ("Board.AccentSoft", Theme.AccentSoft),
            ("Board.Danger", Theme.Danger),
            ("Board.InputFill", Theme.InputFill),
            ("Board.InputBorder", Theme.InputBorder),
            ("Board.InputBorderHover", Theme.InputBorderHover),
            ("Board.InputEdge", Theme.InputEdge),
            ("Board.Hover", Theme.HoverOverlay),
            ("Board.Pressed", Theme.PressedOverlay),
            ("Board.FocusRing", Theme.FocusRing),
            ("Board.OnAccent", Brushes.White),
            ("Board.CheckBorder", Theme.Hex("#8C000000")),
            ("Board.CheckFill", Theme.Hex("#B3FFFFFF")),
            ("Board.CheckFillHover", Theme.Hex("#E6FFFFFF")),
            ("Board.ThumbFill", Theme.Hex("#5C000000")),
            ("Board.ThumbFillHover", Theme.Hex("#8C000000")),
        }.Select(b => $"<SolidColorBrush x:Key=\"{b.Key}\" Color=\"{((SolidColorBrush)b.Brush).Color}\" />\n"));
        return (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(Head + brushes + Styles + "</ResourceDictionary>");
    }

    public static Style Get(FrameworkElement scope, string key) => (Style)scope.FindResource(key);

    private const string Head =
        """
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                            xmlns:ui="clr-namespace:VoiceAssistant.App.UI;assembly=VoiceAssistant">

        """;

    private const string Styles =
        """
          <!-- Keyboard focus: a 2 px ring just outside the control (cards get a rounder one). -->
          <Style x:Key="Board.Focus">
            <Setter Property="Control.Template">
              <Setter.Value>
                <ControlTemplate>
                  <Border Margin="-3" BorderBrush="{StaticResource Board.FocusRing}" BorderThickness="2" CornerRadius="7" SnapsToDevicePixels="True" />
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Board.FocusCard">
            <Setter Property="Control.Template">
              <Setter.Value>
                <ControlTemplate>
                  <Border Margin="-4" BorderBrush="{StaticResource Board.FocusRing}" BorderThickness="2" CornerRadius="11" SnapsToDevicePixels="True" />
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <!-- Slim scroll bars: a rounded thumb, no arrows; the track pages. -->
          <Style x:Key="Board.ScrollPage" TargetType="RepeatButton">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Focusable" Value="False" />
            <Setter Property="IsTabStop" Value="False" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="RepeatButton">
                  <Border Background="Transparent" />
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Board.ScrollThumb" TargetType="Thumb">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="IsTabStop" Value="False" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Thumb">
                  <Border x:Name="Bar" Background="{StaticResource Board.ThumbFill}" CornerRadius="3" />
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Bar" Property="Background" Value="{StaticResource Board.ThumbFillHover}" />
                    </Trigger>
                    <Trigger Property="IsDragging" Value="True">
                      <Setter TargetName="Bar" Property="Background" Value="{StaticResource Board.ThumbFillHover}" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style TargetType="ScrollBar">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Width" Value="12" />
            <Setter Property="MinWidth" Value="12" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ScrollBar">
                  <Grid Background="Transparent">
                  <Track x:Name="PART_Track" IsDirectionReversed="True" Margin="5,2,3,2">
                    <Track.DecreaseRepeatButton>
                      <RepeatButton Style="{StaticResource Board.ScrollPage}" Command="ScrollBar.PageUpCommand" />
                    </Track.DecreaseRepeatButton>
                    <Track.IncreaseRepeatButton>
                      <RepeatButton Style="{StaticResource Board.ScrollPage}" Command="ScrollBar.PageDownCommand" />
                    </Track.IncreaseRepeatButton>
                    <Track.Thumb>
                      <Thumb Style="{StaticResource Board.ScrollThumb}" />
                    </Track.Thumb>
                  </Track>
                  </Grid>
                  <ControlTemplate.Triggers>
                    <!-- Thin while you read, wider under the pointer. -->
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="PART_Track" Property="Margin" Value="3,2,2,2" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
            <Style.Triggers>
              <Trigger Property="Orientation" Value="Horizontal">
                <Setter Property="Width" Value="Auto" />
                <Setter Property="MinWidth" Value="0" />
                <Setter Property="Height" Value="12" />
                <Setter Property="MinHeight" Value="12" />
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="ScrollBar">
                      <Grid Background="Transparent">
                      <Track x:Name="PART_Track" IsDirectionReversed="False" Margin="2,5,2,3">
                        <Track.DecreaseRepeatButton>
                          <RepeatButton Style="{StaticResource Board.ScrollPage}" Command="ScrollBar.PageLeftCommand" />
                        </Track.DecreaseRepeatButton>
                        <Track.IncreaseRepeatButton>
                          <RepeatButton Style="{StaticResource Board.ScrollPage}" Command="ScrollBar.PageRightCommand" />
                        </Track.IncreaseRepeatButton>
                        <Track.Thumb>
                          <Thumb Style="{StaticResource Board.ScrollThumb}" />
                        </Track.Thumb>
                      </Track>
                      </Grid>
                      <ControlTemplate.Triggers>
                        <Trigger Property="IsMouseOver" Value="True">
                          <Setter TargetName="PART_Track" Property="Margin" Value="2,3,2,2" />
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Trigger>
            </Style.Triggers>
          </Style>

          <!-- Text box: icon, placeholder, soft outline with a darker bottom edge; an accent underline when focused. -->
          <Style x:Key="Board.Input" TargetType="ui:BoardInput">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Foreground" Value="{StaticResource Board.Text}" />
            <Setter Property="Background" Value="{StaticResource Board.InputFill}" />
            <Setter Property="BorderBrush" Value="{StaticResource Board.InputBorder}" />
            <Setter Property="CaretBrush" Value="{StaticResource Board.Text}" />
            <Setter Property="SelectionBrush" Value="{StaticResource Board.Accent}" />
            <Setter Property="SelectionOpacity" Value="0.3" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="Padding" Value="8,0,8,0" />
            <Setter Property="MinHeight" Value="34" />
            <Setter Property="FocusVisualStyle" Value="{x:Null}" />
            <Setter Property="KeyboardNavigation.TabNavigation" Value="None" />
            <Setter Property="AllowDrop" Value="True" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ui:BoardInput">
                  <Border x:Name="Chrome" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="6" SnapsToDevicePixels="True">
                    <Grid>
                      <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="Auto" />
                        <ColumnDefinition Width="*" />
                        <ColumnDefinition Width="Auto" />
                      </Grid.ColumnDefinitions>
                      <TextBlock x:Name="Glyph" Text="{TemplateBinding Glyph}" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="13" Foreground="{StaticResource Board.Muted}" VerticalAlignment="Center" Margin="11,0,0,0" />
                      <TextBlock x:Name="Placeholder" Grid.Column="1" Text="{TemplateBinding Placeholder}" Foreground="{StaticResource Board.Muted}" Margin="{TemplateBinding Padding}" Padding="2,0,0,0" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" IsHitTestVisible="False" Visibility="Collapsed" />
                      <!-- The text box applies its own Padding to the text, so the host gets none (the placeholder lines up with it). -->
                      <ScrollViewer x:Name="PART_ContentHost" Grid.Column="1" VerticalAlignment="Center" Focusable="False" HorizontalScrollBarVisibility="Hidden" VerticalScrollBarVisibility="Hidden" />
                      <ContentPresenter Grid.Column="2" Content="{TemplateBinding Trailing}" VerticalAlignment="Center" Margin="0,0,3,0" />
                      <Border x:Name="Edge" Grid.ColumnSpan="3" Height="1" VerticalAlignment="Bottom" Margin="-1,0,-1,-1" CornerRadius="0,0,6,6" Background="{StaticResource Board.InputEdge}" IsHitTestVisible="False" />
                      <Border x:Name="Underline" Grid.ColumnSpan="3" Height="2" VerticalAlignment="Bottom" Margin="-1,0,-1,-1" CornerRadius="0,0,6,6" Background="{StaticResource Board.Accent}" IsHitTestVisible="False" Visibility="Hidden" />
                    </Grid>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="Text" Value="">
                      <Setter TargetName="Placeholder" Property="Visibility" Value="Visible" />
                    </Trigger>
                    <Trigger Property="Glyph" Value="">
                      <Setter TargetName="Glyph" Property="Visibility" Value="Collapsed" />
                    </Trigger>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Chrome" Property="BorderBrush" Value="{StaticResource Board.InputBorderHover}" />
                    </Trigger>
                    <Trigger Property="IsKeyboardFocused" Value="True">
                      <Setter TargetName="Chrome" Property="Background" Value="{StaticResource Board.Card}" />
                      <Setter TargetName="Chrome" Property="BorderBrush" Value="{StaticResource Board.InputBorder}" />
                      <Setter TargetName="Edge" Property="Visibility" Value="Hidden" />
                      <Setter TargetName="Underline" Property="Visibility" Value="Visible" />
                      <Setter TargetName="Glyph" Property="Foreground" Value="{StaticResource Board.Accent}" />
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter TargetName="Chrome" Property="Opacity" Value="0.5" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <!-- The note panel's editor: just the text (the sticky-note paper around it shows focus). -->
          <Style x:Key="Board.Editor" TargetType="TextBox">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Foreground" Value="{StaticResource Board.Text}" />
            <Setter Property="Background" Value="Transparent" />
            <Setter Property="CaretBrush" Value="{StaticResource Board.Text}" />
            <Setter Property="SelectionBrush" Value="{StaticResource Board.Accent}" />
            <Setter Property="SelectionOpacity" Value="0.3" />
            <Setter Property="FocusVisualStyle" Value="{x:Null}" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="TextBox">
                  <ScrollViewer x:Name="PART_ContentHost" Focusable="False" HorizontalScrollBarVisibility="Disabled" VerticalScrollBarVisibility="Auto" Background="{TemplateBinding Background}" />
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <!-- Check box: a rounded square that fills with the accent and a tick. -->
          <Style x:Key="Board.Check" TargetType="CheckBox">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Foreground" Value="{StaticResource Board.Text}" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="Cursor" Value="Hand" />
            <Setter Property="FocusVisualStyle" Value="{StaticResource Board.Focus}" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="CheckBox">
                  <Grid Background="Transparent">
                    <Grid.ColumnDefinitions>
                      <ColumnDefinition Width="Auto" />
                      <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <Border x:Name="Box" Width="18" Height="18" CornerRadius="4" BorderThickness="1.5" BorderBrush="{StaticResource Board.CheckBorder}" Background="{StaticResource Board.CheckFill}" VerticalAlignment="Center" SnapsToDevicePixels="True">
                      <TextBlock x:Name="Mark" Text="&#xE73E;" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="11" Foreground="{StaticResource Board.OnAccent}" HorizontalAlignment="Center" VerticalAlignment="Center" Visibility="Collapsed" />
                    </Border>
                    <ContentPresenter x:Name="Label" Grid.Column="1" Margin="8,0,0,0" VerticalAlignment="Center" RecognizesAccessKey="True" />
                  </Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property="Content" Value="{x:Null}">
                      <Setter TargetName="Label" Property="Margin" Value="0" />
                    </Trigger>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Box" Property="BorderBrush" Value="{StaticResource Board.Accent}" />
                      <Setter TargetName="Box" Property="Background" Value="{StaticResource Board.CheckFillHover}" />
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                      <Setter TargetName="Box" Property="Background" Value="{StaticResource Board.AccentSoft}" />
                    </Trigger>
                    <Trigger Property="IsChecked" Value="True">
                      <Setter TargetName="Box" Property="Background" Value="{StaticResource Board.Accent}" />
                      <Setter TargetName="Box" Property="BorderBrush" Value="{StaticResource Board.Accent}" />
                      <Setter TargetName="Mark" Property="Visibility" Value="Visible" />
                    </Trigger>
                    <MultiTrigger>
                      <MultiTrigger.Conditions>
                        <Condition Property="IsChecked" Value="True" />
                        <Condition Property="IsMouseOver" Value="True" />
                      </MultiTrigger.Conditions>
                      <Setter TargetName="Box" Property="Background" Value="{StaticResource Board.AccentHover}" />
                      <Setter TargetName="Box" Property="BorderBrush" Value="{StaticResource Board.AccentHover}" />
                    </MultiTrigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.4" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <!-- Buttons: a see-through hover/pressed layer over any background, so one style works on white and on the note colours. -->
          <Style x:Key="Board.Button" TargetType="Button">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Foreground" Value="{StaticResource Board.Text}" />
            <Setter Property="Background" Value="Transparent" />
            <Setter Property="BorderBrush" Value="Transparent" />
            <Setter Property="BorderThickness" Value="0" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="Padding" Value="10,6" />
            <Setter Property="Cursor" Value="Hand" />
            <Setter Property="FocusVisualStyle" Value="{StaticResource Board.Focus}" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Button">
                  <Grid SnapsToDevicePixels="True">
                    <Border x:Name="Chrome" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" />
                    <Border x:Name="Layer" Background="Transparent" CornerRadius="6" />
                    <ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" RecognizesAccessKey="True" />
                  </Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Layer" Property="Background" Value="{StaticResource Board.Hover}" />
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                      <Setter TargetName="Layer" Property="Background" Value="{StaticResource Board.Pressed}" />
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.4" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Board.Outline" TargetType="Button" BasedOn="{StaticResource Board.Button}">
            <Setter Property="Background" Value="{StaticResource Board.Card}" />
            <Setter Property="BorderBrush" Value="{StaticResource Board.InputBorder}" />
            <Setter Property="BorderThickness" Value="1" />
            <Setter Property="Padding" Value="12,6" />
          </Style>
          <Style x:Key="Board.Link" TargetType="Button" BasedOn="{StaticResource Board.Button}">
            <Setter Property="Foreground" Value="{StaticResource Board.Accent}" />
            <Setter Property="Padding" Value="4,2" />
          </Style>
          <Style x:Key="Board.Icon" TargetType="Button" BasedOn="{StaticResource Board.Button}">
            <Setter Property="FontFamily" Value="Segoe Fluent Icons, Segoe MDL2 Assets" />
            <Setter Property="FontSize" Value="14" />
            <Setter Property="Padding" Value="0" />
            <Setter Property="Width" Value="30" />
            <Setter Property="Height" Value="30" />
            <Setter Property="HorizontalContentAlignment" Value="Center" />
          </Style>

          <!-- A list to move a note to: a pill with the list's colour; the current one is outlined in the accent. -->
          <Style x:Key="Board.Chip" TargetType="RadioButton">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Foreground" Value="{StaticResource Board.Text}" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="Padding" Value="10,5,12,5" />
            <Setter Property="Margin" Value="0,0,6,6" />
            <Setter Property="Cursor" Value="Hand" />
            <Setter Property="FocusVisualStyle" Value="{StaticResource Board.Focus}" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="RadioButton">
                  <Grid SnapsToDevicePixels="True">
                    <Border x:Name="Chrome" Background="{StaticResource Board.Card}" BorderBrush="{StaticResource Board.InputBorder}" BorderThickness="1" CornerRadius="15" />
                    <Border x:Name="Layer" Background="Transparent" CornerRadius="15" />
                    <ContentPresenter Margin="{TemplateBinding Padding}" VerticalAlignment="Center" />
                  </Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Layer" Property="Background" Value="{StaticResource Board.Hover}" />
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                      <Setter TargetName="Layer" Property="Background" Value="{StaticResource Board.Pressed}" />
                    </Trigger>
                    <Trigger Property="IsChecked" Value="True">
                      <Setter TargetName="Chrome" Property="Background" Value="{StaticResource Board.AccentSoft}" />
                      <Setter TargetName="Chrome" Property="BorderBrush" Value="{StaticResource Board.Accent}" />
                      <Setter TargetName="Chrome" Property="BorderThickness" Value="2" />
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.4" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <!-- Right-click menu: a rounded card with a soft shadow; rows highlight on hover; submenus open to the side. -->
          <Style x:Key="Board.Menu" TargetType="ContextMenu">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Grid.IsSharedSizeScope" Value="True" />
            <Setter Property="HasDropShadow" Value="False" />
            <Setter Property="Foreground" Value="{StaticResource Board.Text}" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="FontFamily" Value="Segoe UI Variable Text, Segoe UI" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ContextMenu">
                  <Grid Margin="0,0,10,12">
                    <Border Background="{StaticResource Board.Card}" CornerRadius="8">
                      <Border.Effect>
                        <DropShadowEffect BlurRadius="14" ShadowDepth="4" Direction="270" Opacity="0.16" />
                      </Border.Effect>
                    </Border>
                    <Border Background="{StaticResource Board.Card}" BorderBrush="{StaticResource Board.Border}" BorderThickness="1" CornerRadius="8" Padding="4" MinWidth="210">
                      <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle" />
                    </Border>
                  </Grid>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Board.MenuItem" TargetType="MenuItem">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Foreground" Value="{StaticResource Board.Text}" />
            <Setter Property="FocusVisualStyle" Value="{x:Null}" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="MenuItem">
                  <Border x:Name="Row" Background="Transparent" CornerRadius="4" Padding="10,7,10,7" Margin="0,1" SnapsToDevicePixels="True">
                    <Grid>
                      <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="Auto" SharedSizeGroup="MenuIcon" />
                        <ColumnDefinition Width="*" />
                        <ColumnDefinition Width="Auto" SharedSizeGroup="MenuKeys" />
                        <ColumnDefinition Width="Auto" />
                      </Grid.ColumnDefinitions>
                      <ContentPresenter x:Name="Icon" ContentSource="Icon" Width="16" Margin="0,0,12,0" VerticalAlignment="Center" HorizontalAlignment="Center" TextElement.FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" TextElement.FontSize="14" />
                      <ContentPresenter Grid.Column="1" ContentSource="Header" RecognizesAccessKey="True" VerticalAlignment="Center" />
                      <TextBlock x:Name="Keys" Grid.Column="2" Text="{TemplateBinding InputGestureText}" Foreground="{StaticResource Board.Muted}" FontSize="12" Margin="24,0,0,0" VerticalAlignment="Center" />
                      <TextBlock x:Name="Arrow" Grid.Column="3" Text="&#xE76C;" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="10" Margin="12,0,0,0" VerticalAlignment="Center" Visibility="Collapsed" />
                      <Popup x:Name="PART_Popup" Placement="Right" HorizontalOffset="6" VerticalOffset="-9" AllowsTransparency="True" Focusable="False" PopupAnimation="Fade"
                             IsOpen="{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}">
                        <Grid Margin="0,0,10,12">
                          <Border Background="{StaticResource Board.Card}" CornerRadius="8">
                            <Border.Effect>
                              <DropShadowEffect BlurRadius="14" ShadowDepth="4" Direction="270" Opacity="0.16" />
                            </Border.Effect>
                          </Border>
                          <Border Background="{StaticResource Board.Card}" BorderBrush="{StaticResource Board.Border}" BorderThickness="1" CornerRadius="8" Padding="4" MinWidth="170"
                                  TextElement.FontFamily="Segoe UI Variable Text, Segoe UI" TextElement.FontSize="13">
                            <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle" Grid.IsSharedSizeScope="True" />
                          </Border>
                        </Grid>
                      </Popup>
                    </Grid>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="Icon" Value="{x:Null}">
                      <Setter TargetName="Icon" Property="Visibility" Value="Hidden" />
                    </Trigger>
                    <Trigger Property="Role" Value="SubmenuHeader">
                      <Setter TargetName="Arrow" Property="Visibility" Value="Visible" />
                    </Trigger>
                    <Trigger Property="IsHighlighted" Value="True">
                      <Setter TargetName="Row" Property="Background" Value="{StaticResource Board.Hover}" />
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.45" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Board.MenuSeparator" TargetType="Separator">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Separator">
                  <Border Height="1" Margin="-4,4" Background="{StaticResource Board.Border}" />
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <!-- Tool tips: small rounded cards. -->
          <Style x:Key="Board.Tip" TargetType="ToolTip">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="HasDropShadow" Value="False" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ToolTip">
                  <Grid Margin="0,0,8,10">
                    <Border Background="{StaticResource Board.Card}" CornerRadius="6">
                      <Border.Effect>
                        <DropShadowEffect BlurRadius="10" ShadowDepth="3" Direction="270" Opacity="0.14" />
                      </Border.Effect>
                    </Border>
                    <Border Background="{StaticResource Board.Card}" BorderBrush="{StaticResource Board.Border}" BorderThickness="1" CornerRadius="6" Padding="8,5" MaxWidth="320">
                      <ContentPresenter TextElement.FontSize="12" TextElement.Foreground="{StaticResource Board.Text}" TextElement.FontFamily="Segoe UI Variable Text, Segoe UI" />
                    </Border>
                  </Grid>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
        """;
}
