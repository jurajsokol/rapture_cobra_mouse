using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Rapture.Desktop.Converters;

// Height of a bar in the DPI stage overview: the stage's DPI relative to the highest stage, scaled to
// the tallest bar height (the converter parameter). Bars never shrink below a visible minimum.
public sealed class DpiBarHeightConverter : IMultiValueConverter
{
    private const double minimumHeight = 6;

    public static double ToHeight(int dpi, int highestDpi, double tallestHeight)
    {
        if (highestDpi <= 0)
        {
            return minimumHeight;
        }

        return Math.Max(minimumHeight, (double)dpi / highestDpi * tallestHeight);
    }

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        int dpi = values.Count > 0 && values[0] is int stageDpi ? stageDpi : 0;
        int highest = values.Count > 1 && values[1] is int highestDpi ? highestDpi : 0;
        double tallest = parameter switch
        {
            double height => height,
            string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) => parsed,
            _ => minimumHeight
        };
        return ToHeight(dpi, highest, tallest);
    }
}
