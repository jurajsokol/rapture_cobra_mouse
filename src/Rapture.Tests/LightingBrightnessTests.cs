using Avalonia.Media;
using Nightblade.Controls;
using NUnit.Framework;

namespace Rapture.Tests;

public class LightingBrightnessTests
{
    [Test]
    public void LegendScaleStartsAtTheFloorAndReachesFullIntensity()
    {
        Assert.That(LightingBrightness.LegendScale(1), Is.EqualTo(LightingBrightness.LegendFloor).Within(1e-9));
        Assert.That(LightingBrightness.LegendScale(16), Is.EqualTo(1.0).Within(1e-9));
        Assert.That(LightingBrightness.LegendFloor, Is.InRange(0.25, 0.35));
    }

    [Test]
    public void GlowScaleIsBrightnessOverSixteen()
    {
        Assert.That(LightingBrightness.GlowScale(1), Is.EqualTo(1 / 16.0).Within(1e-9));
        Assert.That(LightingBrightness.GlowScale(8), Is.EqualTo(0.5).Within(1e-9));
        Assert.That(LightingBrightness.GlowScale(16), Is.EqualTo(1.0).Within(1e-9));
    }

    [Test]
    public void ScalesIncreaseWithBrightnessAndLegendsStayAtLeastAsBrightAsTheGlow()
    {
        for (int brightness = 2; brightness <= 16; brightness++)
        {
            Assert.That(LightingBrightness.GlowScale(brightness),
                Is.GreaterThan(LightingBrightness.GlowScale(brightness - 1)));
            Assert.That(LightingBrightness.LegendScale(brightness),
                Is.GreaterThan(LightingBrightness.LegendScale(brightness - 1)));
        }

        for (int brightness = 1; brightness <= 16; brightness++)
        {
            Assert.That(LightingBrightness.LegendScale(brightness),
                Is.GreaterThanOrEqualTo(LightingBrightness.GlowScale(brightness)));
        }
    }

    [TestCase(0, 1)]
    [TestCase(-5, 1)]
    [TestCase(17, 16)]
    [TestCase(255, 16)]
    public void BrightnessOutsideTheRangeIsClamped(int brightness, int clamped)
    {
        Assert.That(LightingBrightness.GlowScale(brightness), Is.EqualTo(LightingBrightness.GlowScale(clamped)));
        Assert.That(LightingBrightness.LegendScale(brightness), Is.EqualTo(LightingBrightness.LegendScale(clamped)));
    }

    [Test]
    public void ScaleMatchesTheIntegerGlowFormula()
    {
        Color color = Color.FromRgb(0x00, 0x7F, 0xFF);
        for (int brightness = 1; brightness <= 16; brightness++)
        {
            Color scaled = LightingBrightness.Scale(color, LightingBrightness.GlowScale(brightness));
            Assert.That(scaled, Is.EqualTo(Color.FromRgb(0, (byte)(0x7F * brightness / 16), (byte)(0xFF * brightness / 16))));
        }
    }
}
