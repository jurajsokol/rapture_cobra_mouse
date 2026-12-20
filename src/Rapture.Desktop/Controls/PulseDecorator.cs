using System;
using Avalonia;
using Avalonia.Controls;

namespace Rapture.Desktop.Controls;

// Fades its child between MinimumOpacity and 1 while IsPulsing is true.
// Used for illustrative pulses. Recorded effects are rendered by LightingPreview.
public sealed class PulseDecorator : Decorator
{
    public static readonly StyledProperty<bool> IsPausedProperty =
        AvaloniaProperty.Register<PulseDecorator, bool>(nameof(IsPaused));

    public bool IsPaused
    {
        get => GetValue(IsPausedProperty);
        set => SetValue(IsPausedProperty, value);
    }

    public static readonly StyledProperty<bool> IsPulsingProperty =
        AvaloniaProperty.Register<PulseDecorator, bool>(nameof(IsPulsing));

    public static readonly StyledProperty<TimeSpan> PulseDurationProperty =
        AvaloniaProperty.Register<PulseDecorator, TimeSpan>(nameof(PulseDuration), TimeSpan.FromSeconds(3));

    public static readonly StyledProperty<double> MinimumOpacityProperty =
        AvaloniaProperty.Register<PulseDecorator, double>(nameof(MinimumOpacity), 0.25);

    private TimeSpan? previousFrame;
    private TimeSpan elapsed;
    private bool isFrameRequested;

    public bool IsPulsing
    {
        get => GetValue(IsPulsingProperty);
        set => SetValue(IsPulsingProperty, value);
    }

    public TimeSpan PulseDuration
    {
        get => GetValue(PulseDurationProperty);
        set => SetValue(PulseDurationProperty, value);
    }

    public double MinimumOpacity
    {
        get => GetValue(MinimumOpacityProperty);
        set => SetValue(MinimumOpacityProperty, value);
    }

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

        if (change.Property == IsPulsingProperty)
        {
            if (IsPulsing)
            {
                previousFrame = null;
                elapsed = TimeSpan.Zero;
                RequestFrame();
            }
            else
            {
                Opacity = 1;
            }
        }
    }

    private void RequestFrame()
    {
        if (isFrameRequested || IsPaused || !IsPulsing)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        isFrameRequested = true;
        topLevel.RequestAnimationFrame(OnFrame);
    }

    private void OnFrame(TimeSpan time)
    {
        isFrameRequested = false;
        if (!IsPulsing || TopLevel.GetTopLevel(this) is null)
        {
            Opacity = 1;
            return;
        }

        if (IsPaused)
        {
            return;
        }

        elapsed += time - (previousFrame ?? time);
        previousFrame = time;
        double periodSeconds = Math.Max(PulseDuration.TotalSeconds, 0.1);
        double phase = elapsed.TotalSeconds % periodSeconds / periodSeconds;
        double wave = 0.5 - 0.5 * Math.Cos(2 * Math.PI * phase);
        double minimum = Math.Clamp(MinimumOpacity, 0, 1);
        Opacity = minimum + (1 - minimum) * wave;
        RequestFrame();
    }
}
