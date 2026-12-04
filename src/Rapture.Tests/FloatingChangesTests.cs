using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class FloatingChangesTests
{
    private static readonly CobraDeviceInfo device = new("floating-test", 0xfa60, 0x1101, 134);

    [Test]
    public void StartsCleanAndKeepsBothPagesEditsWhenNavigating()
    {
        using MainWindowViewModel model = new(new StubCobraDeviceService()) { SelectedDevice = device };
        Assert.That(model.IsCurrentPageDirty, Is.False);
        model.Speed++;
        Assert.That(model.IsCurrentPageDirty, Is.True);
        model.SelectedPage = AppPage.Performance;
        Assert.That(model.IsCurrentPageDirty, Is.False);
        Assert.That(model.IsLightingDirty, Is.True);
        model.DpiStages[0].Dpi = 900;
        Assert.That(model.IsCurrentPageDirty, Is.True);
        Assert.That(model.HasPerformancePending, Is.True);
        model.SelectedPage = AppPage.Lighting;
        Assert.That(model.Speed, Is.EqualTo(CobraLightingSettings.DefaultSpeed + 1));
        Assert.That(model.UnsavedChangesText, Is.EqualTo("Unsaved lighting changes"));
        model.ResetCommand.Execute(null);
        Assert.That(model.IsCurrentPageDirty, Is.False);
        Assert.That(model.HasPerformancePending, Is.True);
    }

    [TestCase(AppPage.Lighting)]
    [TestCase(AppPage.Performance)]
    public async Task PageApplyOnlySavesTheVisiblePageAndShowsToast(AppPage page)
    {
        DeviceCallLog log = new();
        using MainWindowViewModel model = new(log.CreateService()) { SelectedDevice = device };
        model.Speed++;
        model.DpiStages[0].Dpi = 900;
        model.SelectedPage = page;

        await model.ApplyPageCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { page == AppPage.Lighting ? "lighting" : "performance" }));
        Assert.That(model.IsCurrentPageDirty, Is.False);
        Assert.That(model.HasUnsavedChanges, Is.True, "The other page must remain dirty.");
        Assert.That(model.IsSavedToastVisible, Is.True);
        Assert.That(model.SavedToastText, Is.EqualTo("✓ Saved to Profile 1"));
    }

    [Test]
    public async Task ResetRestoresAppliedLightingAndPerformanceValues()
    {
        using MainWindowViewModel model = new(new StubCobraDeviceService()) { SelectedDevice = device };
        model.Speed = 7;
        model.SelectedLightingDirection = model.LightingDirections[0];
        model.ChoosePresetCommand.Execute("#123456");
        await model.ApplyPageCommand.ExecuteAsync(null);
        model.Speed = 2;
        model.SelectedLightingDirection = model.LightingDirections[1];
        model.ChoosePresetCommand.Execute("#FFFFFF");
        model.ResetCommand.Execute(null);
        Assert.That(model.Speed, Is.EqualTo(7));
        Assert.That(model.HexColor, Is.EqualTo("#123456"));
        Assert.That(model.SelectedLightingDirection, Is.SameAs(model.LightingDirections[0]));
        Assert.That(model.IsCurrentPageDirty, Is.False);

        model.SelectedPage = AppPage.Performance;
        model.DpiStages[0].Dpi = 1600;
        model.SelectedPollingRate = model.PollingRates[2];
        await model.ApplyPageCommand.ExecuteAsync(null);
        model.DpiStages[0].Dpi = 3000;
        model.SelectedPollingRate = model.PollingRates[0];
        model.ResetCommand.Execute(null);
        Assert.That(model.DpiStages[0].Dpi, Is.EqualTo(1600));
        Assert.That(model.SelectedPollingRate, Is.SameAs(model.PollingRates[2]));
        Assert.That(model.IsCurrentPageDirty, Is.False);
    }

    [TestCase(AppPage.Lighting)]
    [TestCase(AppPage.Performance)]
    public async Task FailedApplyKeepsBarAndErrorAndDoesNotShowToast(AppPage page)
    {
        DeviceCallLog log = new()
        {
            LightingFailure = new InvalidOperationException("write failed"),
            PerformanceFailure = new InvalidOperationException("write failed")
        };
        using MainWindowViewModel model = new(log.CreateService()) { SelectedDevice = device };
        model.SelectedPage = page;
        model.Speed++;
        model.DpiStages[0].Dpi = 900;

        await model.ApplyPageCommand.ExecuteAsync(null);

        Assert.That(model.IsCurrentPageDirty, Is.True);
        Assert.That(model.HasError, Is.True);
        Assert.That(model.Status, Does.Contain("write failed"));
        Assert.That(model.IsSavedToastVisible, Is.False);
    }

    [TestCase(UnsavedChangesDecision.Cancel)]
    [TestCase(UnsavedChangesDecision.Discard)]
    [TestCase(UnsavedChangesDecision.Apply)]
    public async Task ProfileSwitchResolvesBothPagesBeforeChangingSelection(UnsavedChangesDecision decision)
    {
        DeviceCallLog log = new();
        using MainWindowViewModel model = new(log.CreateService()) { SelectedDevice = device };
        model.Speed++;
        model.DpiStages[0].Dpi = 900;
        int prompts = 0;
        model.ConfirmUnsavedChanges = profile =>
        {
            prompts++;
            Assert.That(profile, Is.EqualTo("Profile 1"));
            Assert.That(model.SelectedProfile, Is.SameAs(model.Profiles[0]));
            return Task.FromResult(decision);
        };

        await model.ChangeProfileCommand.ExecuteAsync(model.Profiles[1]);

        Assert.That(prompts, Is.EqualTo(1));
        Assert.That(model.SelectedProfile, Is.SameAs(model.Profiles[decision == UnsavedChangesDecision.Cancel ? 0 : 1]));
        Assert.That(model.HasUnsavedChanges, Is.EqualTo(decision == UnsavedChangesDecision.Cancel));
        Assert.That(log.Calls, Is.EqualTo(decision == UnsavedChangesDecision.Apply ? new[] { "lighting", "performance" } : Array.Empty<string>()));
        if (decision != UnsavedChangesDecision.Cancel)
        {
            await model.ChangeProfileCommand.ExecuteAsync(model.Profiles[0]);
            Assert.That(model.Speed, Is.EqualTo(CobraLightingSettings.DefaultSpeed + (decision == UnsavedChangesDecision.Apply ? 1 : 0)));
            Assert.That(model.DpiStages[0].Dpi, Is.EqualTo(decision == UnsavedChangesDecision.Apply ? 900 : 800));
            Assert.That(model.HasUnsavedChanges, Is.False);
        }
    }

    [Test]
    public async Task FailedApplyPreventsLeavingAndPreservesEdits()
    {
        DeviceCallLog log = new() { LightingFailure = new InvalidOperationException("disconnected") };
        using MainWindowViewModel model = new(log.CreateService()) { SelectedDevice = device };
        model.Speed++;
        model.ConfirmUnsavedChanges = _ => Task.FromResult(UnsavedChangesDecision.Apply);
        await model.ChangeProfileCommand.ExecuteAsync(model.Profiles[1]);
        Assert.That(model.SelectedProfile, Is.SameAs(model.Profiles[0]));
        Assert.That(model.IsCurrentPageDirty, Is.True);
        Assert.That(model.HasError, Is.True);
    }

    [Test]
    public async Task DeviceSwitchCanBeCancelledAndDiscardReloadsDeviceSnapshot()
    {
        using MainWindowViewModel model = new(new StubCobraDeviceService()) { SelectedDevice = device };
        CobraDeviceInfo next = new("other-device", 0xfa60, 0x1101, 134);
        model.Speed++;
        model.ConfirmUnsavedChanges = _ => Task.FromResult(UnsavedChangesDecision.Cancel);
        await model.ChangeDeviceCommand.ExecuteAsync(next);
        Assert.That(model.SelectedDevice, Is.SameAs(device));
        model.ConfirmUnsavedChanges = _ => Task.FromResult(UnsavedChangesDecision.Discard);
        await model.ChangeDeviceCommand.ExecuteAsync(next);
        Assert.That(model.SelectedDevice, Is.SameAs(next));
        Assert.That(model.IsCurrentPageDirty, Is.False);
        Assert.That(model.ConnectionText, Is.EqualTo("Connected"));
    }

    [Test]
    public async Task InWindowPromptWaitsForExplicitDecision()
    {
        using MainWindowViewModel model = new(new StubCobraDeviceService()) { SelectedDevice = device };
        model.Speed++;
        Task<bool> leave = model.ResolveUnsavedChangesAsync();
        Assert.That(leave.IsCompleted, Is.False);
        Assert.That(model.IsConfirmationOpen, Is.True);
        model.ConfirmLeaveCommand.Execute(UnsavedChangesDecision.Cancel);
        Assert.That(await leave, Is.False);
        Assert.That(model.IsConfirmationOpen, Is.False);
        Assert.That(model.HasUnsavedChanges, Is.True);
    }

    [Test]
    public async Task ToastExpiresWithoutTakingFocusOrChangingEdits()
    {
        using MainWindowViewModel model = new(new StubCobraDeviceService()) { SelectedDevice = device };
        model.Speed++;
        await model.ApplyPageCommand.ExecuteAsync(null);
        Assert.That(model.IsSavedToastShown, Is.True);
        await Task.Delay(2200);
        Assert.That(model.IsSavedToastShown, Is.False);
        Assert.That(model.IsSavedToastVisible, Is.False);
        Assert.That(model.IsCurrentPageDirty, Is.False);
    }
}
