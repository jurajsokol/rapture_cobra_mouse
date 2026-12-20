using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Rapture.Core;
using Rapture.Desktop.Converters;

namespace Rapture.Desktop.Controls;

public sealed class LightingPreview : Panel
{
    private const int recordedNeonSpeed = 5;
    private const double recordedNeonSeconds = 5.87;
    private const int recordedCycleBreathingSpeed = 7;
    private const double recordedBreathSeconds = 4.153;
    private const double staticDpiPreviewHoldSeconds = 3;
    private const int recordedWaveSpeed = 5;
    private const double recordedWaveSeconds = 2.93;
    private const double waveTravelSeconds = 1.45;
    private const int recordedMarqueeSpeed = 4;
    private const double recordedMarqueeSeconds = 5.97;
    private const double marqueeColorSeconds = 0.245;
    private const double marqueeTravelSeconds = 0.53;
    private const double marqueeTransitionSeconds = 0.06;
    private const int stripStopCount = 13;

    // Color landmarks from one loop at speed 5. The strip and rear light share one hue.
    private static readonly (double Time, Color Color)[] neonKeyframes =
    [
        (0.00, Color.FromRgb(0, 174, 255)),
        (0.45, Color.FromRgb(0, 120, 255)),
        (0.85, Color.FromRgb(149, 85, 255)),
        (1.20, Color.FromRgb(255, 104, 221)),
        (1.75, Color.FromRgb(255, 64, 144)),
        (2.40, Color.FromRgb(255, 43, 35)),
        (3.10, Color.FromRgb(255, 149, 34)),
        (3.80, Color.FromRgb(247, 232, 60)),
        (4.38, Color.FromRgb(31, 220, 57)),
        (4.80, Color.FromRgb(0, 232, 165)),
        (5.38, Color.FromRgb(0, 220, 228)),
        (recordedNeonSeconds, Color.FromRgb(0, 174, 255))
    ];

    // At speed 7 each color fades almost to black before the next color lights up.
    private static readonly Color[] breathingColors =
    [
        Color.FromRgb(255, 42, 25),
        Color.FromRgb(0, 255, 81),
        Color.FromRgb(255, 224, 68),
        Color.FromRgb(22, 100, 255),
        Color.FromRgb(255, 59, 193),
        Color.FromRgb(0, 232, 244),
        Color.FromRgb(255, 242, 233)
    ];

    // At speed 5 a point on the strip repeats this sequence roughly every 2.93 seconds.
    private static readonly (double Time, Color Color)[] waveKeyframes =
    [
        (0.00, Color.FromRgb(255, 54, 160)),
        (0.35, Color.FromRgb(255, 40, 43)),
        (0.72, Color.FromRgb(255, 131, 30)),
        (1.13, Color.FromRgb(255, 234, 58)),
        (1.42, Color.FromRgb(161, 245, 69)),
        (1.66, Color.FromRgb(0, 237, 114)),
        (2.12, Color.FromRgb(0, 224, 240)),
        (2.42, Color.FromRgb(0, 145, 255)),
        (2.65, Color.FromRgb(161, 82, 255)),
        (recordedWaveSeconds, Color.FromRgb(255, 54, 160))
    ];

    // Both passes use the same palette. Cyan leaves the strip before the dark pause.
    private static readonly Color[] marqueeColors =
    [
        Color.FromRgb(255, 43, 26),
        Color.FromRgb(0, 237, 110),
        Color.FromRgb(0, 109, 255),
        Color.FromRgb(255, 198, 83),
        Color.FromRgb(255, 60, 174),
        Color.FromRgb(0, 222, 239)
    ];

    public static readonly StyledProperty<bool> IsPausedProperty =
        AvaloniaProperty.Register<LightingPreview, bool>(nameof(IsPaused));

    public bool IsPaused
    {
        get => GetValue(IsPausedProperty);
        set => SetValue(IsPausedProperty, value);
    }

    public static readonly StyledProperty<CobraLightingMode?> CycleModeProperty =
        AvaloniaProperty.Register<LightingPreview, CobraLightingMode?>(nameof(CycleMode));

    public static readonly StyledProperty<int> SpeedProperty =
        AvaloniaProperty.Register<LightingPreview, int>(nameof(Speed), CobraLightingSettings.DefaultSpeed);

    public static readonly StyledProperty<double> CycleOpacityProperty =
        AvaloniaProperty.Register<LightingPreview, double>(nameof(CycleOpacity), 1);

    public static readonly StyledProperty<bool> IsDirectionReversedProperty =
        AvaloniaProperty.Register<LightingPreview, bool>(nameof(IsDirectionReversed));

    public static readonly StyledProperty<IBrush?> SelectedBrushProperty =
        AvaloniaProperty.Register<LightingPreview, IBrush?>(nameof(SelectedBrush));

    public static readonly DirectProperty<LightingPreview, IBrush?> SolidBrushProperty =
        AvaloniaProperty.RegisterDirect<LightingPreview, IBrush?>(nameof(SolidBrush), preview => preview.SolidBrush);

    public static readonly DirectProperty<LightingPreview, IBrush?> StripBrushProperty =
        AvaloniaProperty.RegisterDirect<LightingPreview, IBrush?>(nameof(StripBrush), preview => preview.StripBrush);

    // A diffuser has a lighter core than the colored spill around it. Preserve
    // alpha so the core also fades during breathing and gaps in the marquee.
    public SolidColorBrush LogoBrush { get; } = new();

    private void UpdateLogo()
    {
        if (SolidBrush is not ISolidColorBrush source)
        {
            LogoBrush.Color = Colors.Transparent;
            return;
        }

        Color color = source.Color;
        double peak = Math.Max(color.R, Math.Max(color.G, color.B));
        double highlight = (0.25 + 0.38 * PreviewGlow) * color.A / 255;
        byte Lighten(byte channel) => (byte)Math.Round(channel + (peak - channel) * highlight);
        LogoBrush.Color = Color.FromArgb(color.A, Lighten(color.R), Lighten(color.G), Lighten(color.B));
        LogoBrush.Opacity = Math.Sqrt(source.Opacity);
    }

    public static readonly StyledProperty<double> PreviewGlowProperty =
        AvaloniaProperty.Register<LightingPreview, double>(nameof(PreviewGlow));

    public double PreviewGlow
    {
        get => GetValue(PreviewGlowProperty);
        set => SetValue(PreviewGlowProperty, value);
    }

    private readonly SolidColorBrush cycleBrush = new();
    private readonly LinearGradientBrush movingStripBrush = new()
    {
        StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
        GradientStops = new GradientStops()
    };
    private IBrush? solidBrush;
    private IBrush? stripBrush;
    private TimeSpan? previousFrame;
    private double cycleTime;
    private double speedMultiplier;
    private bool isFrameRequested;

    public LightingPreview()
    {
        for (int index = 0; index < stripStopCount; index++)
        {
            movingStripBrush.GradientStops.Add(new GradientStop(Colors.Transparent, index / (double)(stripStopCount - 1)));
        }
    }

    public CobraLightingMode? CycleMode
    {
        get => GetValue(CycleModeProperty);
        set => SetValue(CycleModeProperty, value);
    }

    public int Speed
    {
        get => GetValue(SpeedProperty);
        set => SetValue(SpeedProperty, value);
    }

    public double CycleOpacity
    {
        get => GetValue(CycleOpacityProperty);
        set => SetValue(CycleOpacityProperty, value);
    }

    public bool IsDirectionReversed
    {
        get => GetValue(IsDirectionReversedProperty);
        set => SetValue(IsDirectionReversedProperty, value);
    }

    public IBrush? SelectedBrush
    {
        get => GetValue(SelectedBrushProperty);
        set => SetValue(SelectedBrushProperty, value);
    }

    public IBrush? SolidBrush => solidBrush;
    public IBrush? StripBrush => stripBrush;

    private bool isStripMoving => CycleMode is CobraLightingMode.Wave or CobraLightingMode.MarqueeMixedColor;
    private bool usesDpiPalette => CycleMode is CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi;
    private bool usesCycleBrush => usesDpiPalette || isStripMoving ||
        CycleMode is CobraLightingMode.Neon or CobraLightingMode.CycleBreathing;
    private bool animates => !IsPaused && usesCycleBrush && !(CycleMode == CobraLightingMode.StaticDpi && IsDirectionReversed);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RequestFrame();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        previousFrame = null;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPausedProperty)
        {
            previousFrame = null;
            RequestFrame();
        }

        if (change.Property == CycleOpacityProperty)
        {
            cycleBrush.Opacity = CycleOpacity;
            movingStripBrush.Opacity = CycleOpacity;
            UpdateLogo();
        }
        if (change.Property == PreviewGlowProperty)
        {
            UpdateLogo();
        }

        if (change.Property == CycleModeProperty || change.Property == SpeedProperty)
        {
            int recordedSpeed = CycleMode switch
            {
                CobraLightingMode.CycleBreathing or CobraLightingMode.BreathingDpi => recordedCycleBreathingSpeed,
                CobraLightingMode.Wave => recordedWaveSpeed,
                CobraLightingMode.MarqueeMixedColor => recordedMarqueeSpeed,
                _ => recordedNeonSpeed
            };
            speedMultiplier = CycleMode == CobraLightingMode.StaticDpi ? 1 :
                SpeedToPulseDurationConverter.ToDuration(recordedSpeed) / SpeedToPulseDurationConverter.ToDuration(Speed);
        }

        if (change.Property == CycleModeProperty || (change.Property == IsDirectionReversedProperty && usesDpiPalette))
        {
            previousFrame = null;
            cycleTime = 0;
            UpdateCycleBrushes();
            RequestFrame();
        }
        else if (change.Property == IsDirectionReversedProperty && CycleMode == CobraLightingMode.MarqueeMixedColor)
        {
            UpdateCycleBrushes();
        }

        if (change.Property == CycleModeProperty || change.Property == SelectedBrushProperty)
        {
            SetAndRaise(SolidBrushProperty, ref solidBrush, usesCycleBrush ? cycleBrush : SelectedBrush);
            SetAndRaise(StripBrushProperty, ref stripBrush, isStripMoving ? movingStripBrush : solidBrush);
            UpdateLogo();
        }
    }

    private void RequestFrame()
    {
        if (isFrameRequested || !animates || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        isFrameRequested = true;
        topLevel.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan time)
    {
        isFrameRequested = false;
        if (!animates || TopLevel.GetTopLevel(this) is null)
        {
            return;
        }

        if (previousFrame is { } previous)
        {
            double duration = CycleMode switch
            {
                CobraLightingMode.CycleBreathing => breathingColors.Length * recordedBreathSeconds,
                CobraLightingMode.StaticDpi => CobraDpiProtocol.DefaultEnabledStageCount * staticDpiPreviewHoldSeconds,
                CobraLightingMode.BreathingDpi => CobraDpiProtocol.DefaultEnabledStageCount * recordedBreathSeconds,
                CobraLightingMode.Wave => recordedWaveSeconds,
                CobraLightingMode.MarqueeMixedColor => recordedMarqueeSeconds,
                _ => recordedNeonSeconds
            };
            double elapsed = (time - previous).TotalSeconds * speedMultiplier;
            // Reverse the travel without changing the existing stripe colors at the moment of reversal.
            double step = CycleMode == CobraLightingMode.Wave && IsDirectionReversed ? -elapsed : elapsed;
            cycleTime = WrapTime(cycleTime + step, duration);
            UpdateCycleBrushes();
        }

        previousFrame = time;
        RequestFrame();
    }

    private void UpdateCycleBrushes()
    {
        cycleBrush.Color = CycleMode switch
        {
            CobraLightingMode.CycleBreathing => GetCycleBreathingColor(cycleTime),
            CobraLightingMode.StaticDpi => GetDpiCycleColor(cycleTime, false),
            CobraLightingMode.BreathingDpi => GetDpiCycleColor(cycleTime, true),
            CobraLightingMode.Wave => GetWaveColor(0.5),
            CobraLightingMode.MarqueeMixedColor => GetMarqueeColor(0.5),
            _ => GetSpectrumColor(neonKeyframes, cycleTime)
        };

        UpdateLogo();
        if (isStripMoving)
        {
            foreach (GradientStop stop in movingStripBrush.GradientStops)
            {
                stop.Color = CycleMode == CobraLightingMode.Wave ? GetWaveColor(stop.Offset) : GetMarqueeColor(stop.Offset);
            }
        }
    }

    private Color GetWaveColor(double position) =>
        GetSpectrumColor(waveKeyframes, WrapTime(cycleTime - position * waveTravelSeconds, recordedWaveSeconds));

    private Color GetMarqueeColor(double position)
    {
        double fromRight = IsDirectionReversed ? position : 1 - position;
        double emissionSeconds = marqueeColors.Length * marqueeColorSeconds;
        double returnStart = emissionSeconds + marqueeTravelSeconds;
        // Direction 1 enters from the right, then enters from the left on the return pass.
        double time = cycleTime < returnStart
            ? cycleTime - fromRight * marqueeTravelSeconds
            : cycleTime - returnStart - (1 - fromRight) * marqueeTravelSeconds;
        if (time < 0 || time >= emissionSeconds)
        {
            return Colors.Transparent;
        }

        int index = (int)(time / marqueeColorSeconds);
        double colorTime = time - index * marqueeColorSeconds;
        Color color = marqueeColors[index];
        if (index == 0 && colorTime < marqueeTransitionSeconds)
        {
            return Blend(Color.FromArgb(0, color.R, color.G, color.B), color, colorTime / marqueeTransitionSeconds);
        }

        double transitionStart = marqueeColorSeconds - marqueeTransitionSeconds;
        if (colorTime < transitionStart)
        {
            return color;
        }

        Color next = index + 1 < marqueeColors.Length
            ? marqueeColors[index + 1] : Color.FromArgb(0, color.R, color.G, color.B);
        return Blend(color, next, (colorTime - transitionStart) / marqueeTransitionSeconds);
    }

    private static double WrapTime(double time, double period)
    {
        double wrapped = time % period;
        return wrapped < 0 ? (wrapped + period) % period : wrapped;
    }

    private static Color GetCycleBreathingColor(double time)
    {
        double breath = time / recordedBreathSeconds;
        int colorIndex = (int)breath;
        Color color = breathingColors[colorIndex % breathingColors.Length];
        return Color.FromArgb(GetBreathingIntensity(breath - colorIndex), color.R, color.G, color.B);
    }

    private Color GetDpiCycleColor(double time, bool breathes)
    {
        double progress = time / (breathes ? recordedBreathSeconds : staticDpiPreviewHoldSeconds);
        int colorIndex = (int)progress;
        // The app cannot read the wheel color that the mouse samples when applying the effect.
        int paletteIndex = IsDirectionReversed
            ? CobraDpiProtocol.DefaultStartingStage - 1
            : colorIndex % CobraDpiProtocol.DefaultEnabledStageCount;
        RgbColor color = CobraDpiProtocol.DefaultStageColors[paletteIndex];
        byte intensity = breathes ? GetBreathingIntensity(progress - colorIndex) : byte.MaxValue;
        return Color.FromArgb(intensity, color.Red, color.Green, color.Blue);
    }

    private static byte GetBreathingIntensity(double phase) => (byte)Math.Round(byte.MaxValue * Math.Sin(Math.PI * phase));

    private static Color GetSpectrumColor((double Time, Color Color)[] keyframes, double time)
    {
        int nextIndex = 1;
        while (time >= keyframes[nextIndex].Time)
        {
            nextIndex++;
        }

        (double startTime, Color startColor) = keyframes[nextIndex - 1];
        (double endTime, Color endColor) = keyframes[nextIndex];
        double progress = (time - startTime) / (endTime - startTime);
        return Blend(startColor, endColor, progress);
    }

    private static Color Blend(Color start, Color end, double progress) =>
        Color.FromArgb(Interpolate(start.A, end.A, progress), Interpolate(start.R, end.R, progress),
            Interpolate(start.G, end.G, progress), Interpolate(start.B, end.B, progress));

    private static byte Interpolate(byte start, byte end, double progress) =>
        (byte)Math.Round(start + (end - start) * progress);
}
