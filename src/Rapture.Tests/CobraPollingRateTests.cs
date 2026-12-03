using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public sealed class CobraPollingRateTests
{
    private static readonly CobraDeviceInfo capturedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [TestCase(1, 125, "0C040105", "060901080000000000")]
    [TestCase(2, 250, "0C040205", "060902040000000000")]
    [TestCase(3, 500, "0C040305", "060903020000000000")]
    [TestCase(5, 1000, "0C040505", "060905010000000000")]
    public async Task SendsVendorSequenceForSelectedProfile(int profile, int rateHz,
        string preparation, string pollingReport)
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (duration, _) =>
        {
            actions.Add($"delay:{duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });

        await controller.ApplyPollingRateAsync(capturedDevice, profile, rateHz);

        Assert.That(actions,
            Is.EqualTo(new[] { preparation, "delay:400", pollingReport, "delay:400", "dispose" }));
    }

    [TestCase(0, 500)]
    [TestCase(2, 750)]
    public void InvalidSettingsCannotOpenTheDevice(int profile, int rateHz)
    {
        CobraLightingController controller = new(_ => throw new AssertionException("Device opened"));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            controller.ApplyPollingRateAsync(capturedDevice, profile, rateHz));
    }

    [Test]
    public async Task SendsOnlyTheChosenRateAndProfileWhenApplied()
    {
        List<(string Path, int Profile, int RateHz)> sent = [];
        StubCobraDeviceService service = new()
        {
            ApplyPerformance = (device, profile, dpi, rateHz, _) =>
            {
                Assert.That(dpi, Is.Null);
                sent.Add((device.DevicePath, profile, rateHz.GetValueOrDefault()));
                return Task.CompletedTask;
            }
        };
        using MainWindowViewModel viewModel = new(service) { SelectedDevice = capturedDevice };

        Assert.That(viewModel.ApplyPerformanceCommand.CanExecute(null), Is.False);
        viewModel.SelectedPollingRate = viewModel.PollingRates[0];
        viewModel.SelectedProfile = viewModel.Profiles[1];
        Assert.That(viewModel.SelectedPollingRate, Is.Null);
        viewModel.SelectedPollingRate = viewModel.PollingRates[3];
        Assert.That(sent, Is.Empty);

        await viewModel.ApplyPerformanceCommand.ExecuteAsync(null);

        Assert.That(sent, Is.EqualTo(new[] { (capturedDevice.DevicePath, 2, 1000) }));
        viewModel.SelectedProfile = viewModel.Profiles[0];
        Assert.That(viewModel.SelectedPollingRate?.RateHz, Is.EqualTo(125));
        viewModel.SelectedDevice = new CobraDeviceInfo("test-fa61", 0xfa61, 0x1001, 129);
        Assert.That(viewModel.CanEditPerformance, Is.False);
        Assert.That(viewModel.ApplyPerformanceCommand.CanExecute(null), Is.False);
    }
}
