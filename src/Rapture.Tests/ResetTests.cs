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
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        viewModel.ChoosePresetCommand.Execute("#123456");
        viewModel.Brightness = 2;
        viewModel.SelectedLightingDirection = viewModel.LightingDirections[0];
        viewModel.DpiStages[1].Dpi = 1500;
        viewModel.SelectedPollingRate = viewModel.PollingRates[0];

        viewModel.ResetCommand.Execute(null);
        viewModel.SelectedPage = AppPage.Performance;
        viewModel.ResetCommand.Execute(null);

        Assert.That(log.Calls, Is.Empty);
        Assert.That(viewModel.SelectedLightingMode?.Mode, Is.EqualTo(CobraLightingMode.Breathing));
        Assert.That(viewModel.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.HexInput, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.Brightness, Is.EqualTo(CobraLightingSettings.MaximumBrightness));
        Assert.That(viewModel.SelectedLightingDirection?.Value, Is.EqualTo(CobraLightingSettings.DefaultDirection));
        Assert.That(viewModel.DpiStages.Select(stage => stage.Dpi), Is.EqualTo(CobraDpiProtocol.DefaultStages));
        Assert.That(viewModel.SelectedPollingRate, Is.Null);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.Status, Does.Contain("Nothing was sent"));
    }

    [Test]
    public async Task RestoresTheLastAppliedValues()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        viewModel.ChoosePresetCommand.Execute("#3B82F6");
        viewModel.Speed = 6;
        viewModel.DpiStages[0].Dpi = 400;
        viewModel.SelectedPollingRate = viewModel.PollingRates[3];
        await viewModel.ApplyAllCommand.ExecuteAsync(null);
        int callsAfterApply = log.Calls.Count;

        viewModel.ChoosePresetCommand.Execute("#FFFFFF");
        viewModel.Speed = 1;
        viewModel.DpiStages[0].Dpi = 700;
        viewModel.SelectedPollingRate = viewModel.PollingRates[0];
        viewModel.ResetCommand.Execute(null);
        viewModel.SelectedPage = AppPage.Performance;
        viewModel.ResetCommand.Execute(null);

        Assert.That(log.Calls, Has.Count.EqualTo(callsAfterApply));
        Assert.That(viewModel.HexColor, Is.EqualTo("#3B82F6"));
        Assert.That(viewModel.Speed, Is.EqualTo(6));
        Assert.That(viewModel.DpiStages[0].Dpi, Is.EqualTo(400));
        Assert.That(viewModel.SelectedPollingRate?.RateHz, Is.EqualTo(1000));
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
    }

    [Test]
    public void OnlyResetsTheSelectedPage()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        viewModel.ChoosePresetCommand.Execute("#123456");
        viewModel.DpiStages[1].Dpi = 1500;
        viewModel.SelectedPollingRate = viewModel.PollingRates[0];

        viewModel.ResetCommand.Execute(null);

        Assert.That(viewModel.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.DpiStages[1].Dpi, Is.EqualTo(1500));
        Assert.That(viewModel.SelectedPollingRate?.RateHz, Is.EqualTo(125));
        Assert.That(viewModel.Status, Does.Contain("lighting"));

        viewModel.ChoosePresetCommand.Execute("#123456");
        viewModel.SelectedPage = AppPage.Performance;
        viewModel.ResetCommand.Execute(null);

        Assert.That(viewModel.HexColor, Is.EqualTo("#123456"));
        Assert.That(viewModel.DpiStages[1].Dpi, Is.EqualTo(1200));
        Assert.That(viewModel.SelectedPollingRate, Is.Null);
        Assert.That(viewModel.Status, Does.Contain("DPI stages and polling rate"));
        Assert.That(log.Calls, Is.Empty);
    }

    [Test]
    public void AvailabilityFollowsTheSelectedPage()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };
        viewModel.DpiStages[0].Dpi = 900;

        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False, "Lighting has no edits.");

        viewModel.SelectedPage = AppPage.Performance;
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);

        viewModel.ChoosePresetCommand.Execute("#FF0000");
        viewModel.ResetCommand.Execute(null);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False);

        viewModel.SelectedPage = AppPage.Lighting;
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void OnlyResetsTheSelectedProfile()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };
        viewModel.ChoosePresetCommand.Execute("#FF0000");
        viewModel.SelectedProfile = viewModel.Profiles[1];
        viewModel.ChoosePresetCommand.Execute("#00FF00");

        viewModel.ResetCommand.Execute(null);
        viewModel.SelectedProfile = viewModel.Profiles[0];

        Assert.That(viewModel.HexColor, Is.EqualTo("#FF0000"));
        Assert.That(viewModel.IsLightingDirty, Is.True);
    }
}
