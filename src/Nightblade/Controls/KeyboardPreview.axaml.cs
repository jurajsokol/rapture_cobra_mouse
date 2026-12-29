using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using SvgControl = Avalonia.Svg.Skia.Svg;

namespace Nightblade.Controls;

public partial class KeyboardPreview : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<string>?> BlockedShortcutKeysProperty =
        AvaloniaProperty.Register<KeyboardPreview, IReadOnlyList<string>?>(nameof(BlockedShortcutKeys));

    public IReadOnlyList<string>? BlockedShortcutKeys
    {
        get => GetValue(BlockedShortcutKeysProperty);
        set => SetValue(BlockedShortcutKeysProperty, value);
    }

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
    public static readonly StyledProperty<bool> IsSingleOnProperty =
        AvaloniaProperty.Register<KeyboardPreview, bool>(nameof(IsSingleOn));
    public static readonly StyledProperty<int> SpeedProperty =
        AvaloniaProperty.Register<KeyboardPreview, int>(nameof(Speed), 12);
    // Key selection mode (key mapping page). Painting, when enabled, takes precedence over selection.
    public static readonly StyledProperty<ICommand?> SelectKeyCommandProperty =
        AvaloniaProperty.Register<KeyboardPreview, ICommand?>(nameof(SelectKeyCommand));
    public static readonly StyledProperty<bool> IsKeySelectionEnabledProperty =
        AvaloniaProperty.Register<KeyboardPreview, bool>(nameof(IsKeySelectionEnabled));
    public static readonly StyledProperty<string?> SelectedKeyIdProperty =
        AvaloniaProperty.Register<KeyboardPreview, string?>(nameof(SelectedKeyId));

    private readonly List<Button> keyButtons = new();
    private readonly List<Border> keyHitAreas = new();
    private readonly Dictionary<string, long> highlightedKeys = new();
    private readonly DispatcherTimer highlightTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };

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

    public bool IsSingleOn
    {
        get => GetValue(IsSingleOnProperty);
        set => SetValue(IsSingleOnProperty, value);
    }

    public int Speed
    {
        get => GetValue(SpeedProperty);
        set => SetValue(SpeedProperty, value);
    }

    // Executed with the key id (for example "LShift") when a key is clicked in selection mode.
    public ICommand? SelectKeyCommand
    {
        get => GetValue(SelectKeyCommandProperty);
        set => SetValue(SelectKeyCommandProperty, value);
    }

    public bool IsKeySelectionEnabled
    {
        get => GetValue(IsKeySelectionEnabledProperty);
        set => SetValue(IsKeySelectionEnabledProperty, value);
    }

    // Id of the key outlined as selected; null outlines none.
    public string? SelectedKeyId
    {
        get => GetValue(SelectedKeyIdProperty);
        set => SetValue(SelectedKeyIdProperty, value);
    }

    public KeyboardPreview()
    {
        InitializeComponent();
        highlightTimer.Tick += ExpireHighlights;

        KeyboardLayout layout = KeyboardLayout.Default;
        KeyOverlay.Width = layout.ViewBox[2];
        KeyOverlay.Height = layout.ViewBox[3];
        foreach (KeyboardKey key in layout.Keys)
        {
            Button paint = new()
            {
                Classes = { "paint-key" },
                CommandParameter = key.LightingIndex,
                IsVisible = false,
                Tag = key
            };
            AutomationProperties.SetName(paint, $"Paint {key.Label}");
            Border hitArea = new()
            {
                Width = key.Width,
                Height = key.Height,
                Classes = { "keyboard-key" },
                Child = paint,
                Tag = key
            };
            hitArea.PointerPressed += OnPreviewKeyPressed;
            keyButtons.Add(paint);
            keyHitAreas.Add(hitArea);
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
        if (change.Property == IsSingleOnProperty)
        {
            Focusable = IsSingleOn;
            KeyOverlay.Classes.Set("single-on", IsSingleOn);
            ClearHighlights();
        }

        if (change.Property == PaintKeyCommandProperty || change.Property == IsPaintingEnabledProperty ||
            change.Property == SelectKeyCommandProperty || change.Property == IsKeySelectionEnabledProperty)
        {
            UpdateKeyButtons();
        }

        if (change.Property == SelectedKeyIdProperty)
        {
            foreach (Border hitArea in keyHitAreas)
            {
                hitArea.Classes.Set("selected", hitArea.Tag is KeyboardKey key && key.Id == SelectedKeyId);
            }
        }

        if (change.Property == BlockedShortcutKeysProperty || change.Property == PreviewColorProperty || change.Property == KeyColorsProperty ||
            change.Property == IsPaintingEnabledProperty || change.Property == IsSpectrumProperty ||
            change.Property == IsSingleOnProperty)
        {
            UpdateArtwork();
        }
        else if (change.Property == BrightnessProperty && (IsPaintingEnabled || !IsSpectrum))
        {
            // The static glow and legend colours scale with the brightness. In Spectrum the artwork CSS does not
            // depend on it; SpectrumPreview recolours its layers itself.
            UpdateArtwork();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClearHighlights();
        if (IsSingleOn)
        {
            UpdateArtwork();
        }

        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (IsSingleOn && IsFocused && !e.Handled && e.PhysicalKey != PhysicalKey.Tab)
        {
            string keyId = KeyboardPreviewKeyIds.FromPhysicalKey(e.PhysicalKey);
            foreach (KeyboardKey key in KeyboardLayout.Default.Keys)
            {
                if (key.Id == keyId)
                {
                    HighlightKey(keyId);
                    e.Handled = true;
                    break;
                }
            }
        }
    }

    private void OnPreviewKeyPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsSingleOn && sender is Border { Tag: KeyboardKey key } hitArea &&
            (e.Pointer.Type == PointerType.Touch || e.GetCurrentPoint(hitArea).Properties.IsLeftButtonPressed))
        {
            Focus(NavigationMethod.Pointer);
            HighlightKey(key.Id);
        }
    }

    private void HighlightKey(string keyId)
    {
        bool alreadyHighlighted = highlightedKeys.ContainsKey(keyId);
        highlightedKeys[keyId] = Stopwatch.GetTimestamp();
        if (!alreadyHighlighted)
        {
            UpdateArtwork();
        }

        highlightTimer.Start();
    }

    private void ExpireHighlights(object? sender, EventArgs e)
    {
        // Approximate the two recorded endpoints and interpolate between them.
        double speedFraction = (Math.Clamp(Speed, 1, 16) - 1) / 15.0;
        double durationSeconds = 3.2 + (0.6 - 3.2) * speedFraction;
        long now = Stopwatch.GetTimestamp();
        bool artworkChanged = false;
        foreach (KeyValuePair<string, long> highlight in highlightedKeys)
        {
            if (Stopwatch.GetElapsedTime(highlight.Value, now).TotalSeconds >= durationSeconds)
            {
                highlightedKeys.Remove(highlight.Key);
                artworkChanged = true;
            }
        }

        if (highlightedKeys.Count == 0)
        {
            highlightTimer.Stop();
        }

        if (artworkChanged)
        {
            UpdateArtwork();
        }
    }

    private void ClearHighlights()
    {
        highlightTimer.Stop();
        highlightedKeys.Clear();
    }

    private void UpdateKeyButtons()
    {
        foreach (Button button in keyButtons)
        {
            if (button.Tag is not KeyboardKey key)
            {
                continue;
            }

            if (!IsPaintingEnabled && IsKeySelectionEnabled)
            {
                button.Command = SelectKeyCommand;
                button.CommandParameter = key.Id;
                button.IsVisible = true;
                AutomationProperties.SetName(button, $"Select {key.Label}");
            }
            else
            {
                // Lighting: the per-key paint buttons, shown only while painting is enabled.
                button.Command = PaintKeyCommand;
                button.CommandParameter = key.LightingIndex;
                button.IsVisible = IsPaintingEnabled;
                AutomationProperties.SetName(button, $"Paint {key.Label}");
            }
        }
    }

    private void UpdateArtwork()
    {
        if (!IsPaintingEnabled && !IsSpectrum && !IsSingleOn && PreviewColor is null && BlockedShortcutKeys is null)
        {
            SvgControl.SetCurrentCss(KeyboardArt, string.Empty);
            return;
        }

        StringBuilder css = new();
        if (IsSpectrum)
        {
            // The spectrum overlay (SpectrumPreview) draws the lit legends. Unlit grey legends underneath would show
            // as a grey fringe around the coloured ones, most visibly at low brightness.
            AppendLightingCss(css, "#keys", Colors.Black, "none");
        }
        else if (IsSingleOn)
        {
            AppendLightingCss(css, "#keys", Colors.Red);
            foreach (string keyId in highlightedKeys.Keys)
            {
                AppendLightingCss(css, $"#key-{keyId}", Color.FromRgb(0, 128, 255));
            }
        }
        else
        {
            AppendLightingCss(css, "#keys", IsPaintingEnabled ? Colors.Black : PreviewColor.GetValueOrDefault());
        }

        if (BlockedShortcutKeys is { } shortcuts)
        {
            foreach (string keyId in shortcuts)
            {
                AppendLightingCss(css, $"#key-{keyId}", Color.FromRgb(255, 96, 64));
            }
        }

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

    // Both the glow and the lit legends follow the brightness (see LightingBrightness); black (Off, unpainted keys)
    // leaves the legends unlit grey. legendFill overrides the legend colour derived from the light colour.
    private void AppendLightingCss(StringBuilder css, string selector, Color color, string? legendFill = null)
    {
        bool isUnlit = color.R == 0 && color.G == 0 && color.B == 0;
        string glow = ToCss(LightingBrightness.Scale(color, LightingBrightness.GlowScale(Brightness)));
        string legend = legendFill ??
            (isUnlit ? "#A1A1AA" : ToCss(LightingBrightness.Scale(color, LightingBrightness.LegendScale(Brightness))));
        string glowSelectors = $"{selector} .halo, {selector} .glow";
        if (selector is "#keys" or "#key-Space")
        {
            glowSelectors += ", #space-light";
        }

        css.AppendLine($"{glowSelectors} {{ fill: {glow}; }}");
        css.AppendLine($"{selector} .legend {{ fill: {legend}; }}");
    }

    private static string ToCss(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
