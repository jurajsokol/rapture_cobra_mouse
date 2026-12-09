using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ButtonMappingTests
{
    private static readonly CobraDeviceInfo device = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public void TheOnlyLeftClickAssignmentCannotBeRemoved()
    {
        using MainWindowViewModel shell = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        shell.Session.SelectedDevice = device;
        ButtonMappingPageViewModel page = shell.ButtonMappingPage;
        ButtonActionOption defaultAction = FindAction(page, ButtonAction.Default);
        ButtonActionOption leftClick = FindAction(page, ButtonAction.LeftClick);
        ButtonActionOption disabled = FindAction(page, ButtonAction.Disabled);

        Assert.That(page.SelectedButton.Region, Is.EqualTo(ButtonRegion.Left));
        Assert.That(page.IsSelectedButtonOnlyLeftClick, Is.True);
        Assert.That(defaultAction.IsAvailable, Is.True);
        Assert.That(disabled.IsAvailable, Is.False);
        page.ActionSelection = disabled;
        Assert.That(page.ActionSelection, Is.SameAs(defaultAction));
        Assert.That(page.SelectedButton.SelectedAction, Is.SameAs(defaultAction));
        Assert.That(page.HasPendingChanges, Is.False);

        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = leftClick;
        page.SelectButtonCommand.Execute(ButtonRegion.Left);
        Assert.That(disabled.IsAvailable, Is.True);
        page.ActionSelection = disabled;
        Assert.That(page.SelectedButton.SelectedAction, Is.SameAs(disabled));

        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        Assert.That(page.IsSelectedButtonOnlyLeftClick, Is.True);
        Assert.That(defaultAction.IsAvailable, Is.False);
        page.ActionSelection = defaultAction;
        Assert.That(page.ActionSelection, Is.SameAs(leftClick));
        Assert.That(page.SelectedButton.SelectedAction, Is.SameAs(leftClick));
    }

    [Test]
    public async Task ApplyAndResetUseTheFloatingBarAndKeepOneLeftClick()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel shell = MainWindowViewModelFactory.Create(log.CreateService());
        shell.Session.SelectedDevice = device;
        shell.Session.SelectedProfile = shell.Session.Profiles[2];
        shell.SelectedPage = AppPage.ButtonMapping;
        ButtonMappingPageViewModel page = shell.ButtonMappingPage;
        ButtonActionOption defaultAction = FindAction(page, ButtonAction.Default);
        ButtonActionOption leftClick = FindAction(page, ButtonAction.LeftClick);
        ButtonActionOption disabled = FindAction(page, ButtonAction.Disabled);
        ButtonMappingOption primary = page.Buttons.Single(button => button.Region == ButtonRegion.Left);
        ButtonMappingOption rear = page.Buttons.Single(button => button.Region == ButtonRegion.Rear);

        Assert.That(shell.IsCurrentPageDirty, Is.False);
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = leftClick;
        page.SelectButtonCommand.Execute(ButtonRegion.Left);
        page.ActionSelection = disabled;

        Assert.That(shell.IsCurrentPageDirty, Is.True);
        Assert.That(shell.ResetCommand.CanExecute(null), Is.True);
        Assert.That(shell.ApplyPageCommand.CanExecute(null), Is.True);
        Assert.That(shell.ApplyPageLabel, Is.EqualTo("Apply to Profile 3"));
        await shell.ApplyPageCommand.ExecuteAsync(null);
        Assert.That(shell.IsCurrentPageDirty, Is.False);

        page.ActionSelection = defaultAction;
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = disabled;
        Assert.That(shell.IsCurrentPageDirty, Is.True);

        primary.PropertyChanged += (_, _) => Assert.That(rear.SelectedAction, Is.SameAs(leftClick),
            "Reset must restore left click on the rear button before removing it from the primary button.");
        shell.ResetCommand.Execute(null);

        Assert.That(shell.IsCurrentPageDirty, Is.False);
        Assert.That(primary.SelectedAction, Is.SameAs(disabled));
        Assert.That(rear.SelectedAction, Is.SameAs(leftClick));
        Assert.That(page.ActionSelection, Is.SameAs(leftClick));
        Assert.That(log.Calls, Is.EqualTo(new[] { "mapping" }));
        Assert.That(log.ButtonMappings.Single().Device, Is.EqualTo(device));
        Assert.That(log.ButtonMappings.Single().Profile, Is.EqualTo(3));
        Assert.That(log.ButtonMappings.Single().Mapping[ButtonRegion.Left], Is.EqualTo(ButtonAction.Disabled));
        Assert.That(log.ButtonMappings.Single().Mapping[ButtonRegion.Rear], Is.EqualTo(ButtonAction.LeftClick));
    }

    [Test]
    public async Task FailedMappingApplyKeepsDraftAndRetrySavesOnlyTheSelectedProfile()
    {
        DeviceCallLog log = new() { ButtonMappingFailure = new IOException("disconnected") };
        using MainWindowViewModel shell = MainWindowViewModelFactory.Create(log.CreateService());
        shell.Session.SelectedDevice = device;
        shell.Session.SelectedProfile = shell.Session.Profiles[1];
        ButtonMappingPageViewModel page = shell.ButtonMappingPage;
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = FindAction(page, ButtonAction.MiddleClick);

        await shell.ApplyAllCommand.ExecuteAsync(null);

        Assert.That(shell.HasUnsavedChanges, Is.True);
        Assert.That(shell.Session.HasError, Is.True);
        Assert.That(shell.Session.Status, Does.Contain("disconnected"));

        log.ButtonMappingFailure = null;
        await shell.ApplyAllCommand.ExecuteAsync(null);
        Assert.That(shell.HasUnsavedChanges, Is.False);
        Assert.That(log.ButtonMappings.Select(call => call.Profile), Is.EqualTo(new[] { 2, 2 }));

        await shell.ChangeProfileCommand.ExecuteAsync(shell.Session.Profiles[0]);
        Assert.That(page.ActionSelection?.Action, Is.EqualTo(ButtonAction.Default));
        await shell.ChangeProfileCommand.ExecuteAsync(shell.Session.Profiles[1]);
        Assert.That(page.ActionSelection?.Action, Is.EqualTo(ButtonAction.MiddleClick));
        Assert.That(log.Calls, Is.EqualTo(new[] { "mapping", "mapping" }));
    }

    private static ButtonActionOption FindAction(ButtonMappingPageViewModel page, ButtonAction action) =>
        page.Actions.Single(option => option.Action == action);
}
