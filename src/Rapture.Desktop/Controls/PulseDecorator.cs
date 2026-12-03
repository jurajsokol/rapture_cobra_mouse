using System;
using Avalonia;
using Avalonia.Controls;

namespace Rapture.Desktop.Controls;

// Fades its child between MinimumOpacity and 1 while IsPulsing is true.
// The live preview uses it for animated lighting modes. The timing is illustrative only and does
// not reproduce the device's real effect timing.
public sealed class PulseDecorator : Decorator
{
    public static readonly StyledProperty<bool> IsPulsingProperty =
        AvaloniaProperty.Register<PulseDecorator, bool>(nameof(IsPulsing));

    public static readonly StyledProperty<TimeSpan> PulseDurationProperty =
        AvaloniaProperty.Register<PulseDecorator, TimeSpan>(nameof(PulseDuration), TimeSpan.FromSeconds(3));

    public static readonly StyledProperty<double> MinimumOpacityProperty =
        AvaloniaProperty.Register<PulseDecorator, double>(nameof(MinimumOpacity), 0.25);

    private TimeSpan? startTime;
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
        startTime = null;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPulsingProperty)
        {
            if (IsPulsing)
            {
                startTime = null;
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
        if (isFrameRequested || !IsPulsing)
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

        startTime ??= time;
        double periodSeconds = Math.Max(PulseDuration.TotalSeconds, 0.1);
        double phase = (time - startTime.Value).TotalSeconds % periodSeconds / periodSeconds;
        double wave = 0.5 - 0.5 * Math.Cos(2 * Math.PI * phase);
        double minimum = Math.Clamp(MinimumOpacity, 0, 1);
        Opacity = minimum + (1 - minimum) * wave;
        RequestFrame();
    }
}
