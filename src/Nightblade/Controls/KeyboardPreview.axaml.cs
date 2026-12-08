using System.Collections.Generic;
using System.Text;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using SvgControl = Avalonia.Svg.Skia.Svg;

namespace Nightblade.Controls;

public partial class KeyboardPreview : UserControl
{
    public static readonly StyledProperty<ICommand?> PaintKeyCommandProperty =
        AvaloniaProperty.Register<KeyboardPreview, ICommand?>(nameof(PaintKeyCommand));
    public static readonly StyledProperty<bool> IsPaintingEnabledProperty =
        AvaloniaProperty.Register<KeyboardPreview, bool>(nameof(IsPaintingEnabled));
    public static readonly StyledProperty<IReadOnlyDictionary<int, Color>?> KeyColorsProperty =
        AvaloniaProperty.Register<KeyboardPreview, IReadOnlyDictionary<int, Color>?>(nameof(KeyColors));
    public static readonly StyledProperty<Color?> PreviewColorProperty =
        AvaloniaProperty.Register<KeyboardPreview, Color?>(nameof(PreviewColor));
    public static readonly StyledProperty<int> BrightnessProperty =
        AvaloniaProperty.Register<KeyboardPreview, int>(nameof(Brightness), 16);
    public static readonly StyledProperty<bool> IsSpectrumProperty =
        AvaloniaProperty.Register<KeyboardPreview, bool>(nameof(IsSpectrum));
    public static readonly StyledProperty<int> SpeedProperty =
        AvaloniaProperty.Register<KeyboardPreview, int>(nameof(Speed), 12);

    private readonly List<Button> keyButtons = new();

    public ICommand? PaintKeyCommand
    {
        get => GetValue(PaintKeyCommandProperty);
        set => SetValue(PaintKeyCommandProperty, value);
    }

    public bool IsPaintingEnabled
    {
        get => GetValue(IsPaintingEnabledProperty);
        set => SetValue(IsPaintingEnabledProperty, value);
    }

    public IReadOnlyDictionary<int, Color>? KeyColors
    {
        get => GetValue(KeyColorsProperty);
        set => SetValue(KeyColorsProperty, value);
    }

    public Color? PreviewColor
    {
        get => GetValue(PreviewColorProperty);
        set => SetValue(PreviewColorProperty, value);
    }

    public int Brightness
    {
        get => GetValue(BrightnessProperty);
        set => SetValue(BrightnessProperty, value);
    }

    public bool IsSpectrum
    {
        get => GetValue(IsSpectrumProperty);
        set => SetValue(IsSpectrumProperty, value);
    }

    public int Speed
    {
        get => GetValue(SpeedProperty);
        set => SetValue(SpeedProperty, value);
    }

    public KeyboardPreview()
    {
        InitializeComponent();

        KeyboardLayout layout = KeyboardLayout.Default;
        KeyOverlay.Width = layout.ViewBox[2];
        KeyOverlay.Height = layout.ViewBox[3];
        foreach (KeyboardKey key in layout.Keys)
        {
            Button paint = new()
            {
                Classes = { "paint-key" },
                CommandParameter = key.LightingIndex,
                IsVisible = false
            };
            AutomationProperties.SetName(paint, $"Paint {key.Label}");
            Border hitArea = new()
            {
                Width = key.Width,
                Height = key.Height,
                Classes = { "keyboard-key" },
                Child = paint
            };
            keyButtons.Add(paint);
            AutomationProperties.SetAutomationId(hitArea, key.Id);
            AutomationProperties.SetName(hitArea, key.Label);
            Canvas.SetLeft(hitArea, key.X - layout.ViewBox[0]);
            Canvas.SetTop(hitArea, key.Y - layout.ViewBox[1]);
            KeyOverlay.Children.Add(hitArea);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PaintKeyCommandProperty || change.Property == IsPaintingEnabledProperty)
        {
            foreach (Button button in keyButtons)
            {
                button.Command = PaintKeyCommand;
                button.IsVisible = IsPaintingEnabled;
            }
        }

        if (change.Property == PreviewColorProperty || change.Property == KeyColorsProperty ||
            change.Property == IsPaintingEnabledProperty || change.Property == BrightnessProperty ||
            change.Property == IsSpectrumProperty)
        {
            UpdateArtwork();
        }
    }

    private void UpdateArtwork()
    {
        if (!IsPaintingEnabled && !IsSpectrum && PreviewColor is null)
        {
            SvgControl.SetCurrentCss(KeyboardArt, string.Empty);
            return;
        }

        StringBuilder css = new();
        AppendLightingCss(css, "#keys", IsPaintingEnabled || IsSpectrum ? Colors.Black : PreviewColor.GetValueOrDefault());
        if (IsPaintingEnabled && KeyColors is { Count: > 0 } colors)
        {
            foreach (KeyboardKey key in KeyboardLayout.Default.Keys)
            {
                if (colors.TryGetValue(key.LightingIndex, out Color color))
                {
                    AppendLightingCss(css, $"#key-{key.Id}", color);
                }
            }
        }

        SvgControl.SetCurrentCss(KeyboardArt, css.ToString());
    }

    private void AppendLightingCss(StringBuilder css, string selector, Color color)
    {
        string glow = $"#{color.R * Brightness / 16:X2}{color.G * Brightness / 16:X2}{color.B * Brightness / 16:X2}";
        string legend = glow == "#000000" ? "#A1A1AA" : $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        string glowSelectors = $"{selector} .halo, {selector} .glow";
        if (selector is "#keys" or "#key-Space")
        {
            glowSelectors += ", #space-light";
        }

        css.AppendLine($"{glowSelectors} {{ fill: {glow}; }}");
        css.AppendLine($"{selector} .legend {{ fill: {legend}; }}");
    }
}
