using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ChangeTrackingTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);
    private static readonly CobraDeviceInfo otherDevice = new("test-fa60-b", 0xfa60, 0x1102, 134);

    [Test]
    public void SampleValuesAreNotDirty()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;

        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.False);
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.False);
        Assert.That(viewModel.PerformancePage.HasPendingPollingRate, Is.False);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
        Assert.That(viewModel.HasPendingChanges, Is.False);
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("No changes"));
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void EachEditedSectionCountsOnce()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;

        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        viewModel.LightingPage.Speed = 5;
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(1));
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Apply 1 change to Profile 1"));

        viewModel.PerformancePage.DpiStages[0].Dpi = 900;
        viewModel.PerformancePage.DpiStages[1].Dpi = 1300;
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(2));

        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[^1];
        Assert.That(viewModel.PerformancePage.HasPendingPollingRate, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(3));
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Apply 3 changes to Profile 1"));
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void ReturningToTheBaselineClearsTheLightingChange()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;

        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.True);
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FFB400");

        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.False);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
    }

    [Test]
    public void LightingEditsOnUnsupportedConnectionAreDirtyButNotPending()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = new CobraDeviceInfo("test-fa61", 0xfa61, 0x1001, 129);

        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");

        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.True);
        Assert.That(viewModel.LightingPage.HasPendingLighting, Is.False);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task SuccessfulApplyMakesTheEditorClean()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        viewModel.PerformancePage.DpiStages[2].Dpi = 2400;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[0];

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(viewModel.Session.HasError, Is.False, viewModel.Session.Status);
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.False);
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.False);
        Assert.That(viewModel.PerformancePage.DpiStages[2].HasEdits, Is.False);
        Assert.That(viewModel.PerformancePage.HasPendingPollingRate, Is.False);
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("No changes"));
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.False);
    }

    [Test]
    public async Task AppliedValuesAreTrackedPerProfile()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);

        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[1];
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.False);

        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.True, "Profile 2 has not received red yet.");
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Apply 1 change to Profile 2"));

        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[0];
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#FF0000"));
        Assert.That(viewModel.LightingPage.IsLightingDirty, Is.False);
    }

    [Test]
    public async Task AppliedValuesAreTrackedPerDevice()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[2];
        await viewModel.PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);
        Assert.That(viewModel.PerformancePage.HasPendingPollingRate, Is.False);

        viewModel.Session.SelectedDevice = otherDevice;
        Assert.That(viewModel.PerformancePage.SelectedPollingRate, Is.Null);
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[2];

        Assert.That(viewModel.PerformancePage.HasPendingPollingRate, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(1));
    }

    [Test]
    public void EditedStagesAreMarked()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;

        viewModel.PerformancePage.DpiStages[3].Dpi = 3400;

        Assert.That(viewModel.PerformancePage.DpiStages.Select(stage => stage.HasEdits),
            Is.EqualTo(new[] { false, false, false, true, false, false, false, false }));
        Assert.That(viewModel.PerformancePage.SelectedDpiStage, Is.SameAs(viewModel.PerformancePage.DpiStages[0]));
    }
}
