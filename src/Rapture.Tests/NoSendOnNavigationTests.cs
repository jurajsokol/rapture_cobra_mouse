using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

// Switching profile, mouse or theme only changes the editor. Nothing is sent until Apply.
public class NoSendOnNavigationTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);
    private static readonly CobraDeviceInfo otherDevice = new("test-fa60-b", 0xfa60, 0x1102, 134);

    [Test]
    public void SwitchingProfilesSendsNothing()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        viewModel.PerformancePage.DpiStages[0].Dpi = 1000;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[0];

        foreach (MouseProfileOption profile in viewModel.Session.Profiles)
        {
            viewModel.Session.SelectedProfile = profile;
        }
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[0];

        Assert.That(log.Calls, Is.Empty);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(3));
    }

    [Test]
    public void SwitchingMiceSendsNothing()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.PerformancePage.DpiStages[0].Dpi = 1000;

        viewModel.Session.SelectedDevice = otherDevice;
        viewModel.Session.SelectedDevice = null;
        viewModel.Session.SelectedDevice = supportedDevice;

        Assert.That(log.Calls, Is.Empty);
        Assert.That(viewModel.PerformancePage.DpiStages[0].Dpi, Is.EqualTo(1000));
    }

    [Test]
    public void SwitchingThemeSendsNothingAndKeepsEdits()
    {
        DeviceCallLog log = new();
        RecordingAppSettingsStore store = new(AppSettings.Default);
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService(), store);
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");

        viewModel.ToggleThemeCommand.Execute(null);
        viewModel.ToggleThemeCommand.Execute(null);

        Assert.That(log.Calls, Is.Empty);
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#FF0000"));
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(1));
    }
}
