using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Converters;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class DisplayConverterTests
{
    [TestCase(null, 0)]
    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(25, 1)]
    [TestCase(26, 2)]
    [TestCase(74, 3)]
    [TestCase(100, 4)]
    [TestCase(130, 4)]
    public void BatteryIconShowsQuarters(int? percentage, int level)
    {
        Assert.That(BatteryLevelToIconConverter.GetLevel(percentage), Is.EqualTo(level));
    }

    [TestCase(1, 3.8)]
    [TestCase(8, 1.0)]
    [TestCase(20, 1.0)]
    public void PulseGetsFasterWithSpeed(int speed, double seconds)
    {
        Assert.That(SpeedToPulseDurationConverter.ToDuration(speed).TotalSeconds, Is.EqualTo(seconds).Within(0.001));
    }

    [Test]
    public void DeviceIdUsesVendorAndProduct()
    {
        CobraDeviceInfo device = new("test-fa60", 0xfa60, 0x1101, 134);

        Assert.That(DeviceDisplay.GetId(device), Is.EqualTo("1D57:FA60"));
        Assert.That(DeviceDisplay.GetName(device), Is.Not.Empty.And.Not.Contain(" · "));
    }
}
