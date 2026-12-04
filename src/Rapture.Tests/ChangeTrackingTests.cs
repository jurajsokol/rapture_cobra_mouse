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
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };

        Assert.That(viewModel.IsLightingDirty, Is.False);
        Assert.That(viewModel.HasDpiEdits, Is.False);
        Assert.That(viewModel.HasPendingPollingRate, Is.False);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
        Assert.That(viewModel.HasPendingChanges, Is.False);
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("No changes"));
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void EachEditedSectionCountsOnce()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };

        viewModel.ChoosePresetCommand.Execute("#FF0000");
        viewModel.Speed = 5;
        Assert.That(viewModel.IsLightingDirty, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(1));
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Apply 1 change to Profile 1"));

        viewModel.DpiStages[0].Dpi = 900;
        viewModel.DpiStages[1].Dpi = 1300;
        Assert.That(viewModel.HasDpiEdits, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(2));

        viewModel.SelectedPollingRate = viewModel.PollingRates[^1];
        Assert.That(viewModel.HasPendingPollingRate, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(3));
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Apply 3 changes to Profile 1"));
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void ReturningToTheBaselineClearsTheLightingChange()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };

        viewModel.ChoosePresetCommand.Execute("#FF0000");
        Assert.That(viewModel.IsLightingDirty, Is.True);
        viewModel.ChoosePresetCommand.Execute("#FFB400");

        Assert.That(viewModel.IsLightingDirty, Is.False);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
    }

    [Test]
    public void LightingEditsOnUnsupportedConnectionAreDirtyButNotPending()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService())
        {
            SelectedDevice = new CobraDeviceInfo("test-fa61", 0xfa61, 0x1001, 129)
        };

        viewModel.ChoosePresetCommand.Execute("#FF0000");

        Assert.That(viewModel.IsLightingDirty, Is.True);
        Assert.That(viewModel.HasPendingLighting, Is.False);
        Assert.That(viewModel.PendingChangeCount, Is.Zero);
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.ResetCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task SuccessfulApplyMakesTheEditorClean()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        viewModel.ChoosePresetCommand.Execute("#FF0000");
        viewModel.DpiStages[2].Dpi = 2400;
        viewModel.SelectedPollingRate = viewModel.PollingRates[0];

        await viewModel.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(viewModel.HasError, Is.False, viewModel.Status);
        Assert.That(viewModel.IsLightingDirty, Is.False);
        Assert.That(viewModel.HasDpiEdits, Is.False);
        Assert.That(viewModel.DpiStages[2].HasEdits, Is.False);
        Assert.That(viewModel.HasPendingPollingRate, Is.False);
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("No changes"));
        Assert.That(viewModel.ApplyAllCommand.CanExecute(null), Is.False);
    }

    [Test]
    public async Task AppliedValuesAreTrackedPerProfile()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        viewModel.ChoosePresetCommand.Execute("#FF0000");
        await viewModel.ApplyCommand.ExecuteAsync(null);

        viewModel.SelectedProfile = viewModel.Profiles[1];
        Assert.That(viewModel.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.IsLightingDirty, Is.False);

        viewModel.ChoosePresetCommand.Execute("#FF0000");
        Assert.That(viewModel.IsLightingDirty, Is.True, "Profile 2 has not received red yet.");
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Apply 1 change to Profile 2"));

        viewModel.SelectedProfile = viewModel.Profiles[0];
        Assert.That(viewModel.HexColor, Is.EqualTo("#FF0000"));
        Assert.That(viewModel.IsLightingDirty, Is.False);
    }

    [Test]
    public async Task AppliedValuesAreTrackedPerDevice()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        viewModel.SelectedPollingRate = viewModel.PollingRates[2];
        await viewModel.ApplyPerformanceCommand.ExecuteAsync(null);
        Assert.That(viewModel.HasPendingPollingRate, Is.False);

        viewModel.SelectedDevice = otherDevice;
        Assert.That(viewModel.SelectedPollingRate, Is.Null);
        viewModel.SelectedPollingRate = viewModel.PollingRates[2];

        Assert.That(viewModel.HasPendingPollingRate, Is.True);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(1));
    }

    [Test]
    public void EditedStagesAreMarked()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };

        viewModel.DpiStages[3].Dpi = 3400;

        Assert.That(viewModel.DpiStages.Select(stage => stage.HasEdits),
            Is.EqualTo(new[] { false, false, false, true, false, false, false, false }));
        Assert.That(viewModel.SelectedDpiStage, Is.SameAs(viewModel.DpiStages[0]));
    }
}
