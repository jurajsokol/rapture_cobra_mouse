using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ApplyAllTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task SendsLightingBeforePerformance()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#00FF00");
        viewModel.PerformancePage.DpiStages[0].Dpi = 1000;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[3];

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "lighting", "performance" }));
        Assert.That(log.Lighting[0].Color, Is.EqualTo(new RgbColor(0, 255, 0)));
        Assert.That(log.Performance[0].Profile, Is.EqualTo(1));
        Assert.That(log.Performance[0].DpiStages, Is.EqualTo(new[] { 1000, 1200, 2000, 3200, 5000, 5000, 5000, 5000 }));
        Assert.That(log.Performance[0].RateHz, Is.EqualTo(1000));
        Assert.That(viewModel.Session.HasError, Is.False);
        Assert.That(viewModel.Session.Status, Does.Contain("#00FF00").And.Contain("1000 Hz"));
    }

    [Test]
    public async Task SkipsCleanLighting()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[1];

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "performance" }));
        Assert.That(log.Performance[0].DpiStages, Is.Null);
        Assert.That(log.Performance[0].RateHz, Is.EqualTo(250));
    }

    [Test]
    public async Task SkipsCleanPerformance()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.Brightness = 3;

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "lighting" }));
        Assert.That(log.Lighting[0].Mode, Is.EqualTo(CobraLightingMode.Breathing));
        Assert.That(log.Lighting[0].Brightness, Is.EqualTo(3));
    }

    [Test]
    public async Task LightingFailureStopsBeforePerformance()
    {
        DeviceCallLog log = new() { LightingFailure = new InvalidOperationException("write failed") };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#00FF00");
        viewModel.PerformancePage.DpiStages[0].Dpi = 1000;

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "lighting" }));
        Assert.That(viewModel.Session.HasError, Is.True);
        Assert.That(viewModel.Session.Status, Does.StartWith("Lighting was not applied; performance settings were not sent."));
        Assert.That(viewModel.Session.Status, Does.Contain("write failed"));
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.True);
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(2));
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task PerformanceFailureAfterLightingIsReported()
    {
        DeviceCallLog log = new() { PerformanceFailure = new InvalidOperationException("no reply") };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#00FF00");
        viewModel.PerformancePage.DpiStages[4].Dpi = 6000;

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "lighting", "performance" }));
        Assert.That(viewModel.Session.HasError, Is.True);
        Assert.That(viewModel.Session.Status, Does.StartWith("Lighting was sent, but performance settings failed."));
        Assert.That(viewModel.Session.Status, Does.Contain("no reply"));
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.False);
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.True);
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Apply 1 change to Profile 1"));
    }

    [Test]
    public async Task PerformanceOnlyFailureIsReported()
    {
        DeviceCallLog log = new() { PerformanceFailure = new InvalidOperationException("no reply") };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[0];

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(viewModel.Session.HasError, Is.True);
        Assert.That(viewModel.Session.Status, Does.StartWith("Performance settings were not applied."));
        Assert.That(viewModel.PerformancePage.HasPendingPollingRate, Is.True);
    }

    [Test]
    public async Task IsUnavailableWhileBusy()
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        StubCobraDeviceService service = new() { ApplyLighting = (_, _, _) => completion.Task };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#00FF00");
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.True);

        Task apply = viewModel.ApplyAllCommand.ExecuteAsync(null);
        bool enabledWhileSending = viewModel.ApplyAllCommand.CanExecute(null);
        bool resetEnabledWhileSending = viewModel.ResetCommand.CanExecute(null);
        string labelWhileSending = viewModel.ApplyAllLabel;
        completion.SetResult();
        await apply.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(enabledWhileSending, Is.False);
        Assert.That(resetEnabledWhileSending, Is.False);
        Assert.That(labelWhileSending, Is.EqualTo("Apply 1 change to Profile 1"));
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("No changes"));
    }

    [Test]
    public async Task DoesNothingWithoutChanges()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.Empty);
    }
}
