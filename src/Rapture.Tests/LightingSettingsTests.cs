using NUnit.Framework;
using Rapture.Core;

namespace Rapture.Tests;

public class LightingSettingsTests
{
    [TestCase(CobraLightingMode.Off, "050D0100070101020301010000")]
    [TestCase(CobraLightingMode.Static, "050D0101070101020301010000")]
    [TestCase(CobraLightingMode.Breathing, "050D0102070101020301010000")]
    [TestCase(CobraLightingMode.Neon, "050D0103070101020301010000")]
    [TestCase(CobraLightingMode.CycleBreathing, "050D0104070101020301010000")]
    [TestCase(CobraLightingMode.StaticDpi, "050D0105070101020301010000")]
    [TestCase(CobraLightingMode.BreathingDpi, "050D0106070101020301010000")]
    [TestCase(CobraLightingMode.Wave, "050D0107070801020301010000")]
    [TestCase(CobraLightingMode.MarqueeMixedColor, "050D0108070101020301010000")]
    public void ReportsUseVendorModeIndicesAndModeBrightness(CobraLightingMode mode, string expected)
    {
        CobraLightingSettings settings = new(mode, new RgbColor(1, 2, 3), 1);
        Assert.That(Convert.ToHexString(CobraLightingProtocol.CreateLightingReport(settings)), Is.EqualTo(expected));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    [TestCase(8)]
    public void ReportsUseSelectedBrightnessExceptInWave(int brightness)
    {
        foreach (CobraLightingMode mode in Enum.GetValues<CobraLightingMode>())
        {
            CobraLightingSettings settings = new(mode, new RgbColor(255, 180, 0), brightness);
            int expected = mode == CobraLightingMode.Wave ? CobraLightingSettings.MaximumBrightness : brightness;
            Assert.That(CobraLightingProtocol.CreateLightingReport(settings)[5], Is.EqualTo(expected), mode.ToString());
        }
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(9)]
    [TestCase(256)]
    public void InvalidBrightnessIsRejected(int brightness)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CobraLightingSettings(CobraLightingMode.Static, default, brightness));
    }

    [TestCase(1, 8)]
    [TestCase(2, 7)]
    [TestCase(3, 6)]
    [TestCase(4, 5)]
    [TestCase(5, 4)]
    [TestCase(6, 3)]
    [TestCase(7, 2)]
    [TestCase(8, 1)]
    public void AnimationSpeedUsesInvertedVendorEncoding(int speed, int expectedByte)
    {
        foreach (CobraLightingMode mode in new[]
        {
            CobraLightingMode.Breathing, CobraLightingMode.Neon, CobraLightingMode.CycleBreathing,
            CobraLightingMode.BreathingDpi, CobraLightingMode.Wave, CobraLightingMode.MarqueeMixedColor
        })
        {
            CobraLightingSettings settings = new(mode, new RgbColor(1, 2, 3), speed: speed);
            byte[] report = CobraLightingProtocol.CreateLightingReport(settings);
            Assert.That(report[4], Is.EqualTo(expectedByte), $"{mode} at speed {speed}");
            Assert.That(report[5], Is.EqualTo(CobraLightingSettings.MaximumBrightness));
        }
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(9)]
    [TestCase(256)]
    public void InvalidSpeedIsRejected(int speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CobraLightingSettings(CobraLightingMode.Breathing, default, speed: speed));
    }

    [TestCase(9)]
    [TestCase(255)]
    public void UnsupportedModeIsRejected(int mode)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CobraLightingSettings((CobraLightingMode)mode, default));
    }

    [Test]
    public async Task SelectedSettingsReachTheTransportInsideThePreparationPair()
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (duration, _) =>
        {
            actions.Add($"delay:{duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });
        await controller.ApplyLightingAsync(new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134),
            new CobraLightingSettings(CobraLightingMode.Static, new RgbColor(255, 180, 0), 3));
        Assert.That(actions, Is.EqualTo(new[]
        {
            "0C040105", "delay:400", "050D01010703FFB40001010000", "delay:400", "dispose"
        }));
    }

    [Test]
    public async Task AnimationSpeedAndBrightnessReachTheTransport()
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (_, _) => Task.CompletedTask);
        await controller.ApplyLightingAsync(new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134),
            new CobraLightingSettings(CobraLightingMode.MarqueeMixedColor, new RgbColor(255, 180, 0), brightness: 3, speed: 8));
        Assert.That(actions, Is.EqualTo(new[] { "0C040105", "050D01080103FFB40001010000", "dispose" }));
    }
}
