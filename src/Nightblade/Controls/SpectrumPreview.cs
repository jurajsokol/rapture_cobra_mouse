using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Nightblade.Controls;

internal sealed class SpectrumPreview : Panel
{
    public static readonly StyledProperty<int> SpeedProperty =
        AvaloniaProperty.Register<SpectrumPreview, int>(nameof(Speed), 12);
    public static readonly StyledProperty<int> BrightnessProperty =
        AvaloniaProperty.Register<SpectrumPreview, int>(nameof(Brightness), 16);

    private const double SlowCycleSeconds = 12.0;
    private const double FastCycleSeconds = 1.55;

    // Two layers share the cycling hue. Like the static effects (KeyboardPreview), the brightness dims both the glow
    // around the keycaps and the legends, the legends down to a floor so they stay readable (see LightingBrightness).
    private readonly SolidColorBrush glowBrush = new();
    private readonly SolidColorBrush legendBrush = new();
    private readonly Border glowLayer;
    private readonly Border legendLayer;
    private readonly DispatcherTimer timer;
    private long lastFrameTimestamp;
    private double phase;

    public SpectrumPreview()
    {
        glowLayer = new Border { Background = glowBrush };
        legendLayer = new Border { Background = legendBrush };
        Children.Add(glowLayer);
        Children.Add(legendLayer);

        // The masks are rendered at twice the artwork size and usually drawn smaller; filter them smoothly so the thin
        // legend strokes do not break up.
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);

        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0 / 30) };
        timer.Tick += (_, _) => Advance(Speed);
    }

    public int Speed
    {
        get => GetValue(SpeedProperty);
        set => SetValue(SpeedProperty, value);
    }

    public int Brightness
    {
        get => GetValue(BrightnessProperty);
        set => SetValue(BrightnessProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdatePlayback();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
        {
            UpdatePlayback();
        }
        else if (change.Property == SpeedProperty && timer.IsEnabled)
        {
            Advance(change.GetOldValue<int>());
        }
        else if (change.Property == BrightnessProperty && timer.IsEnabled)
        {
            UpdateColor();
        }
    }

    private void UpdatePlayback()
    {
        if (!IsVisible || !this.IsAttachedToVisualTree())
        {
            timer.Stop();
        }
        else if (!timer.IsEnabled)
        {
            glowLayer.OpacityMask ??= SpectrumLightingMask.CreateGlow();
            legendLayer.OpacityMask ??= SpectrumLightingMask.CreateLegends();
            phase = 0;
            lastFrameTimestamp = Stopwatch.GetTimestamp();
            UpdateColor();
            timer.Start();
        }
    }

    private void Advance(int speed)
    {
        long timestamp = Stopwatch.GetTimestamp();
        double elapsed = Stopwatch.GetElapsedTime(lastFrameTimestamp, timestamp).TotalSeconds;
        lastFrameTimestamp = timestamp;

        // The footage gives the two endpoint periods. Estimate the intervening periods.
        double speedFraction = (Math.Clamp(speed, 1, 16) - 1) / 15.0;
        double period = SlowCycleSeconds + (FastCycleSeconds - SlowCycleSeconds) * speedFraction;
        phase = (phase + elapsed / period) % 1;
        UpdateColor();
    }

    private void UpdateColor()
    {
        double hue = (360 * (1 - phase)) % 360;
        Color color = new HsvColor(1, hue, 1, 1).ToRgb();
        glowBrush.Color = LightingBrightness.Scale(color, LightingBrightness.GlowScale(Brightness));
        legendBrush.Color = LightingBrightness.Scale(color, LightingBrightness.LegendScale(Brightness));
    }
}
