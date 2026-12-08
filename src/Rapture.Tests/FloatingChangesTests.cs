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
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        model.Session.SelectedDevice = device;
        Assert.That(model.IsCurrentPageDirty, Is.False);
        model.LightingPage.Speed++;
        Assert.That(model.IsCurrentPageDirty, Is.True);
        model.SelectedPage = AppPage.Performance;
        Assert.That(model.IsCurrentPageDirty, Is.False);
        Assert.That(model.LightingPage.IsLightingDirty, Is.True);
        model.PerformancePage.DpiStages[0].Dpi = 900;
        Assert.That(model.IsCurrentPageDirty, Is.True);
        Assert.That(model.PerformancePage.HasPerformancePending, Is.True);
        model.SelectedPage = AppPage.Lighting;
        Assert.That(model.LightingPage.Speed, Is.EqualTo(CobraLightingSettings.DefaultSpeed + 1));
        Assert.That(model.UnsavedChangesText, Is.EqualTo("Unsaved lighting changes"));
        model.ResetCommand.Execute(null);
        Assert.That(model.IsCurrentPageDirty, Is.False);
        Assert.That(model.PerformancePage.HasPerformancePending, Is.True);
    }

    [TestCase(AppPage.Lighting)]
    [TestCase(AppPage.Performance)]
    public async Task PageApplyOnlySavesTheVisiblePageAndShowsToast(AppPage page)
    {
        DeviceCallLog log = new();
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(log.CreateService());
        model.Session.SelectedDevice = device;
        model.LightingPage.Speed++;
        model.PerformancePage.DpiStages[0].Dpi = 900;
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
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        model.Session.SelectedDevice = device;
        model.LightingPage.Speed = 7;
        model.LightingPage.SelectedLightingDirection = model.LightingPage.LightingDirections[0];
        model.LightingPage.ChoosePresetCommand.Execute("#123456");
        await model.ApplyPageCommand.ExecuteAsync(null);
        model.LightingPage.Speed = 2;
        model.LightingPage.SelectedLightingDirection = model.LightingPage.LightingDirections[1];
        model.LightingPage.ChoosePresetCommand.Execute("#FFFFFF");
        model.ResetCommand.Execute(null);
        Assert.That(model.LightingPage.Speed, Is.EqualTo(7));
        Assert.That(model.LightingPage.HexColor, Is.EqualTo("#123456"));
        Assert.That(model.LightingPage.SelectedLightingDirection, Is.SameAs(model.LightingPage.LightingDirections[0]));
        Assert.That(model.IsCurrentPageDirty, Is.False);

        model.SelectedPage = AppPage.Performance;
        model.PerformancePage.DpiStages[0].Dpi = 1600;
        model.PerformancePage.SelectedPollingRate = model.PerformancePage.PollingRates[2];
        await model.ApplyPageCommand.ExecuteAsync(null);
        model.PerformancePage.DpiStages[0].Dpi = 3000;
        model.PerformancePage.SelectedPollingRate = model.PerformancePage.PollingRates[0];
        model.ResetCommand.Execute(null);
        Assert.That(model.PerformancePage.DpiStages[0].Dpi, Is.EqualTo(1600));
        Assert.That(model.PerformancePage.SelectedPollingRate, Is.SameAs(model.PerformancePage.PollingRates[2]));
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
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(log.CreateService());
        model.Session.SelectedDevice = device;
        model.SelectedPage = page;
        model.LightingPage.Speed++;
        model.PerformancePage.DpiStages[0].Dpi = 900;

        await model.ApplyPageCommand.ExecuteAsync(null);

        Assert.That(model.IsCurrentPageDirty, Is.True);
        Assert.That(model.Session.HasError, Is.True);
        Assert.That(model.Session.Status, Does.Contain("write failed"));
        Assert.That(model.IsSavedToastVisible, Is.False);
    }

    [TestCase(UnsavedChangesDecision.Cancel)]
    [TestCase(UnsavedChangesDecision.Discard)]
    [TestCase(UnsavedChangesDecision.Apply)]
    public async Task ProfileSwitchResolvesBothPagesBeforeChangingSelection(UnsavedChangesDecision decision)
    {
        DeviceCallLog log = new();
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(log.CreateService());
        model.Session.SelectedDevice = device;
        model.LightingPage.Speed++;
        model.PerformancePage.DpiStages[0].Dpi = 900;
        int prompts = 0;
        model.ConfirmUnsavedChanges = profile =>
        {
            prompts++;
            Assert.That(profile, Is.EqualTo("Profile 1"));
            Assert.That(model.Session.SelectedProfile, Is.SameAs(model.Session.Profiles[0]));
            return Task.FromResult(decision);
        };

        await model.ChangeProfileCommand.ExecuteAsync(model.Session.Profiles[1]);

        Assert.That(prompts, Is.EqualTo(1));
        Assert.That(model.Session.SelectedProfile, Is.SameAs(model.Session.Profiles[decision == UnsavedChangesDecision.Cancel ? 0 : 1]));
        Assert.That(model.HasUnsavedChanges, Is.EqualTo(decision == UnsavedChangesDecision.Cancel));
        Assert.That(log.Calls, Is.EqualTo(decision == UnsavedChangesDecision.Apply ? new[] { "lighting", "performance" } : Array.Empty<string>()));
        if (decision != UnsavedChangesDecision.Cancel)
        {
            await model.ChangeProfileCommand.ExecuteAsync(model.Session.Profiles[0]);
            Assert.That(model.LightingPage.Speed, Is.EqualTo(CobraLightingSettings.DefaultSpeed + (decision == UnsavedChangesDecision.Apply ? 1 : 0)));
            Assert.That(model.PerformancePage.DpiStages[0].Dpi, Is.EqualTo(decision == UnsavedChangesDecision.Apply ? 900 : 800));
            Assert.That(model.HasUnsavedChanges, Is.False);
        }
    }

    [Test]
    public async Task FailedApplyPreventsLeavingAndPreservesEdits()
    {
        DeviceCallLog log = new() { LightingFailure = new InvalidOperationException("disconnected") };
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(log.CreateService());
        model.Session.SelectedDevice = device;
        model.LightingPage.Speed++;
        model.ConfirmUnsavedChanges = _ => Task.FromResult(UnsavedChangesDecision.Apply);
        await model.ChangeProfileCommand.ExecuteAsync(model.Session.Profiles[1]);
        Assert.That(model.Session.SelectedProfile, Is.SameAs(model.Session.Profiles[0]));
        Assert.That(model.IsCurrentPageDirty, Is.True);
        Assert.That(model.Session.HasError, Is.True);
    }

    [Test]
    public async Task DeviceSwitchCanBeCancelledAndDiscardReloadsDeviceSnapshot()
    {
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        model.Session.SelectedDevice = device;
        CobraDeviceInfo next = new("other-device", 0xfa60, 0x1101, 134);
        model.LightingPage.Speed++;
        model.ConfirmUnsavedChanges = _ => Task.FromResult(UnsavedChangesDecision.Cancel);
        await model.ChangeDeviceCommand.ExecuteAsync(next);
        Assert.That(model.Session.SelectedDevice, Is.SameAs(device));
        model.ConfirmUnsavedChanges = _ => Task.FromResult(UnsavedChangesDecision.Discard);
        await model.ChangeDeviceCommand.ExecuteAsync(next);
        Assert.That(model.Session.SelectedDevice, Is.SameAs(next));
        Assert.That(model.IsCurrentPageDirty, Is.False);
        Assert.That(model.ConnectionText, Is.EqualTo("Connected"));
    }

    [Test]
    public async Task InWindowPromptWaitsForExplicitDecision()
    {
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        model.Session.SelectedDevice = device;
        model.LightingPage.Speed++;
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
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        model.Session.SelectedDevice = device;
        model.LightingPage.Speed++;
        await model.ApplyPageCommand.ExecuteAsync(null);
        Assert.That(model.IsSavedToastShown, Is.True);
        await Task.Delay(2200);
        Assert.That(model.IsSavedToastShown, Is.False);
        Assert.That(model.IsSavedToastVisible, Is.False);
        Assert.That(model.IsCurrentPageDirty, Is.False);
    }
}
