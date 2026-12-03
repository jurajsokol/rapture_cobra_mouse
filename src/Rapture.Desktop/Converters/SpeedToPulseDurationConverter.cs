using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Rapture.Core;

namespace Rapture.Desktop.Converters;

// Maps lighting speed 1-8 to the preview pulse period, as in the mockup (3.8 s slow to 1.0 s fast).
// Illustrative only: this is not the device's real effect timing.
public sealed class SpeedToPulseDurationConverter : IValueConverter
{
    private const double slowestSeconds = 4.2;
    private const double secondsPerStep = 0.4;

    public static TimeSpan ToDuration(int speed)
    {
        int clamped = Math.Clamp(speed, CobraLightingSettings.MinimumSpeed, CobraLightingSettings.MaximumSpeed);
        return TimeSpan.FromSeconds(slowestSeconds - clamped * secondsPerStep);
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        ToDuration(value is int speed ? speed : CobraLightingSettings.DefaultSpeed);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
