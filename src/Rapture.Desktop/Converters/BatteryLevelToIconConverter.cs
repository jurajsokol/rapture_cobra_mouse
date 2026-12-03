using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Rapture.Desktop.Converters;

// Converts a battery percentage into the level fill of the battery icon (Icon.Battery.Outline,
// 22 x 12 grid). The fill is shown in quarters; an unknown level has no fill.
public sealed class BatteryLevelToIconConverter : IValueConverter
{
    private const double fillLeft = 2;
    private const double fillTop = 2;
    private const double fillHeight = 8;
    private const double fillMaximumWidth = 14.5;
    private const int levels = 4;

    public static int GetLevel(int? percentage)
    {
        if (percentage is not int value || value <= 0)
        {
            return 0;
        }

        return Math.Clamp((int)Math.Ceiling(Math.Min(value, 100) * levels / 100.0), 1, levels);
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        int level = GetLevel(value as int?);
        if (level == 0)
        {
            return null;
        }

        double width = fillMaximumWidth * level / levels;
        return new RectangleGeometry(new Avalonia.Rect(fillLeft, fillTop, width, fillHeight));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
