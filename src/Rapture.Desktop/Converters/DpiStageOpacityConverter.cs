using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Rapture.Desktop.Converters;

// Maps a DPI stage number (1-5) to the opacity of its accent dot and overview bar, so the stages read
// from faint to strong as in the mockup (0.35, 0.51, 0.67, 0.83, 0.99).
public sealed class DpiStageOpacityConverter : IValueConverter
{
    private const double firstStageOpacity = 0.35;
    private const double opacityPerStage = 0.16;

    public static double ToOpacity(int stageNumber) =>
        Math.Clamp(firstStageOpacity + (stageNumber - 1) * opacityPerStage, firstStageOpacity, 1);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        ToOpacity(value is int number ? number : 1);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
