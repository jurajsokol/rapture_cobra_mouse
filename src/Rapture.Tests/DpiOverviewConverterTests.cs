using System.Globalization;
using NUnit.Framework;
using Rapture.Desktop.Converters;

namespace Rapture.Tests;

public class DpiOverviewConverterTests
{
    [TestCase(5000, 5000, 84)]
    [TestCase(2500, 5000, 42)]
    [TestCase(100, 10000, 6)]
    [TestCase(800, 0, 6)]
    public void BarHeightIsRelativeToTheHighestStage(int dpi, int highest, double expected)
    {
        object? height = new DpiBarHeightConverter().Convert(new object?[] { dpi, highest }, typeof(double), "84",
            CultureInfo.InvariantCulture);

        Assert.That(height, Is.EqualTo(expected).Within(0.001));
    }

    [TestCase(1, 0.35)]
    [TestCase(3, 0.67)]
    [TestCase(5, 0.99)]
    [TestCase(9, 1.0)]
    public void StagesGetStrongerFromFirstToLast(int stage, double expected)
    {
        object? opacity = new DpiStageOpacityConverter().Convert(stage, typeof(double), null,
            CultureInfo.InvariantCulture);

        Assert.That(opacity, Is.EqualTo(expected).Within(0.001));
    }
}
