using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ForceResendTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task SendAllLightingResendsUnchangedLighting()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.False);
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.True);

        await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
        await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "lighting", "lighting" }));
        Assert.That(log.Lighting[1], Is.EqualTo(new CobraLightingSettings(CobraLightingMode.Breathing,
            new RgbColor(255, 180, 0))));
    }

    [Test]
    public async Task SendAllPerformanceSendsEveryStageAndSelectedRateEvenWhenUnchanged()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[2];
        await viewModel.PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);
        Assert.That(viewModel.PerformancePage.ApplyPerformanceCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.PerformancePage.SendAllPerformanceCommand.CanExecute(null), Is.True);

        await viewModel.PerformancePage.SendAllPerformanceCommand.ExecuteAsync(null);

        Assert.That(log.Performance, Has.Count.EqualTo(2));
        Assert.That(log.Performance[1].DpiStages, Is.EqualTo(CobraDpiProtocol.DefaultStages));
        Assert.That(log.Performance[1].RateHz, Is.EqualTo(500));
        Assert.That(viewModel.Session.HasError, Is.False);
    }

    [Test]
    public async Task SendAllPerformanceWithoutSelectedRateSendsOnlyStages()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;

        await viewModel.PerformancePage.SendAllPerformanceCommand.ExecuteAsync(null);

        Assert.That(log.Performance, Has.Count.EqualTo(1));
        Assert.That(log.Performance[0].DpiStages, Is.EqualTo(CobraDpiProtocol.DefaultStages));
        Assert.That(log.Performance[0].RateHz, Is.Null);
    }

    [Test]
    public void SendAllPerformanceNeedsADpiCapableConnection()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = new CobraDeviceInfo("test-fa61", 0xfa61, 0x1001, 129);

        Assert.That(viewModel.PerformancePage.SendAllPerformanceCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.PerformancePage.IsPerformanceUnavailable, Is.True);
    }
}
