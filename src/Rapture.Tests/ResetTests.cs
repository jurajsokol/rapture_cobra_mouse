using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ResetTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public void RestoresSampleValuesBeforeTheFirstApplyAndSendsNothing()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        viewModel.LightingPage.ChoosePresetCommand.Execute("#123456");
        viewModel.LightingPage.Brightness = 2;
        viewModel.LightingPage.SelectedLightingDirection = viewModel.LightingPage.LightingDirections[0];
        viewModel.PerformancePage.DpiStages[1].Dpi = 1500;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[0];

        viewModel.ResetCommand.Execute(null);
        viewModel.SelectedPage = AppPage.Performance;
        viewModel.ResetCommand.Execute(null);

        Assert.That(log.Calls, Is.Empty);
        Assert.That(viewModel.LightingPage.SelectedLightingMode?.Mode, Is.EqualTo(CobraLightingMode.Breathing));
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.LightingPage.HexInput, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.LightingPage.Brightness, Is.EqualTo(CobraLightingSettings.MaximumBrightness));
        Assert.That(viewModel.LightingPage.SelectedLightingDirection?.Value, Is.EqualTo(CobraLightingSettings.DefaultDirection));
        Assert.That(viewModel.PerformancePage.DpiStages.Select(stage => stage.Dpi), Is.EqualTo(CobraDpiProtocol.DefaultStages));
        Assert.That(viewModel.PerformancePage.SelectedPollingRate, Is.Null);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.Session.Status, Does.Contain("Nothing was sent"));
    }

    [Test]
    public async Task RestoresTheLastAppliedValues()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#3B82F6");
        viewModel.LightingPage.Speed = 6;
        viewModel.PerformancePage.DpiStages[0].Dpi = 400;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[3];
        await viewModel.ApplyAllCommand.ExecuteAsync(null);
        int callsAfterApply = log.Calls.Count;

        viewModel.LightingPage.ChoosePresetCommand.Execute("#FFFFFF");
        viewModel.LightingPage.Speed = 1;
        viewModel.PerformancePage.DpiStages[0].Dpi = 700;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[0];
        viewModel.ResetCommand.Execute(null);
        viewModel.SelectedPage = AppPage.Performance;
        viewModel.ResetCommand.Execute(null);

        Assert.That(log.Calls, Has.Count.EqualTo(callsAfterApply));
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#3B82F6"));
        Assert.That(viewModel.LightingPage.Speed, Is.EqualTo(6));
        Assert.That(viewModel.PerformancePage.DpiStages[0].Dpi, Is.EqualTo(400));
        Assert.That(viewModel.PerformancePage.SelectedPollingRate?.RateHz, Is.EqualTo(1000));
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
    }

    [Test]
    public void OnlyResetsTheSelectedPage()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#123456");
        viewModel.PerformancePage.DpiStages[1].Dpi = 1500;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[0];

        viewModel.ResetCommand.Execute(null);

        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.PerformancePage.DpiStages[1].Dpi, Is.EqualTo(1500));
        Assert.That(viewModel.PerformancePage.SelectedPollingRate?.RateHz, Is.EqualTo(125));
        Assert.That(viewModel.Session.Status, Does.Contain("lighting"));

        viewModel.LightingPage.ChoosePresetCommand.Execute("#123456");
        viewModel.SelectedPage = AppPage.Performance;
        viewModel.ResetCommand.Execute(null);

        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#123456"));
        Assert.That(viewModel.PerformancePage.DpiStages[1].Dpi, Is.EqualTo(1200));
        Assert.That(viewModel.PerformancePage.SelectedPollingRate, Is.Null);
        Assert.That(viewModel.Session.Status, Does.Contain("DPI stages and polling rate"));
        Assert.That(log.Calls, Is.Empty);
    }

    [Test]
    public void AvailabilityFollowsTheSelectedPage()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.PerformancePage.DpiStages[0].Dpi = 900;

        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False, "Lighting has no edits.");

        viewModel.SelectedPage = AppPage.Performance;
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);

        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        viewModel.ResetCommand.Execute(null);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False);

        viewModel.SelectedPage = AppPage.Lighting;
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void OnlyResetsTheSelectedProfile()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[1];
        viewModel.LightingPage.ChoosePresetCommand.Execute("#00FF00");

        viewModel.ResetCommand.Execute(null);
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[0];

        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#FF0000"));
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.True);
    }
}
