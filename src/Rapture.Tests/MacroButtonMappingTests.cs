using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class MacroButtonMappingTests
{
    private readonly CobraMacro macro = new("Test", [new(4, true, 10), new(4, false, 0)]);
    private string path = "";
    private MacroLibrary library = null!;
    private DeviceCallLog log = null!;
    private ServiceProvider provider = null!;
    private MainWindowViewModel shell = null!;
    private ButtonMappingPageViewModel page => shell.ButtonMappingPage;
    private ButtonActionOption macroAction => page.Actions.Single(option => option.Macro == macro);

    [SetUp]
    public void SetUp()
    {
        path = Path.Combine(Path.GetTempPath(), $"cobra-mapping-{Guid.NewGuid():N}.bin");
        library = new(path);
        log = new();
        provider = MainWindowViewModelFactory.CreateServices(log.CreateService()).AddSingleton(library).BuildServiceProvider();
        shell = provider.GetRequiredService<MainWindowViewModel>();
        shell.Session.SelectedDevice = new("test", 0xfa60, 0x1101, 134);
        shell.SelectedPage = AppPage.ButtonMapping;
        library.Update(null, macro);
    }

    [TearDown]
    public void TearDown()
    {
        provider.Dispose();
        File.Delete(path);
    }

    [Test]
    public async Task AssignFromLibraryStagesTheSelectedMacroAndOnlyConfirmedSaveSendsIt()
    {
        await shell.ChangeProfileCommand.ExecuteAsync(shell.Session.Profiles[2]);
        shell.SelectedPage = AppPage.Macros;
        MacrosPageViewModel editor = provider.GetRequiredService<MacrosPageViewModel>();
        Assert.That(editor.Mapping.TargetProfile, Is.EqualTo("Profile 3"));
        Assert.That(editor.Mapping.MacroTargets.Any(button => button.Region == ButtonRegion.Left), Is.False);
        editor.Target = editor.Mapping.MacroTargets.Single(button => button.Region == ButtonRegion.Rear);
        editor.AssignCommand.Execute(null);
        Assert.That(shell.SelectedPage, Is.EqualTo(AppPage.ButtonMapping));
        Assert.That(page.SelectedButton.Region, Is.EqualTo(ButtonRegion.Rear));
        Assert.That(page.ActionSelection, Is.SameAs(macroAction));
        Assert.That(shell.ApplyButtonText, Is.EqualTo("Save to mouse"));
        Assert.That(shell.ApplyPageCommand.CanExecute(null), Is.False);
        Assert.That(shell.ApplyAllCommand.CanExecute(null), Is.False);
        await page.ApplyCommand.ExecuteAsync(null);
        await shell.ApplyAllCommand.ExecuteAsync(null);
        shell.ConfirmUnsavedChanges = _ => Task.FromResult(UnsavedChangesDecision.Apply);
        Assert.That(await shell.ResolveUnsavedChangesAsync(), Is.False);
        Assert.That(log.ButtonMappings, Is.Empty);

        page.OverwriteConfirmed = true;
        Assert.That(shell.ApplyPageCommand.CanExecute(null), Is.True);
        await shell.ApplyPageCommand.ExecuteAsync(null);
        Assert.That(log.ButtonMappings.Single().Profile, Is.EqualTo(3));
        Assert.That(log.ButtonMappings.Single().Macros[ButtonRegion.Rear].Macro, Is.EqualTo(macro));
        Assert.That(shell.SavedToastText, Is.EqualTo("Macros sent to Profile 3"));
        Assert.That(page.OverwriteConfirmed, Is.False);
        Assert.That(page.HasPendingChanges, Is.False);
    }

    [Test]
    public void ChangesInvalidateAcknowledgementEvenWhenADifferentButtonIsSelected()
    {
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = macroAction;
        page.OverwriteConfirmed = true;
        page.SelectedButton.RepeatCount = 3;
        Assert.That(page.CanApply(), Is.False);
        page.OverwriteConfirmed = true;
        page.SelectButtonCommand.Execute(ButtonRegion.Front);
        page.ActionSelection = page.Actions.Single(option => option.Action == ButtonAction.LeftClick);
        Assert.That(page.HasPendingMacroUpload, Is.True);
        Assert.That(page.CanApply(), Is.False);
        page.OverwriteConfirmed = true;
        shell.ResetCommand.Execute(null);
        Assert.That(page.HasPendingMacroUpload, Is.False);
        Assert.That(page.OverwriteConfirmed, Is.False);
    }

    [Test]
    public void MacroCannotReplaceTheOnlyLeftClick()
    {
        Assert.That(macroAction.IsAvailable, Is.False);
        page.ActionSelection = macroAction;
        Assert.That(page.SelectedButton.IsMacro, Is.False);
        Assert.That(shell.IsCurrentPageDirty, Is.False);
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = page.Actions.Single(option => option.Action == ButtonAction.LeftClick);
        page.SelectButtonCommand.Execute(ButtonRegion.Left);
        Assert.That(macroAction.IsAvailable, Is.True);
        page.ActionSelection = macroAction;
        Assert.That(page.SelectedButton.IsMacro, Is.True);
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task SharedMacroRestoresOnePickerOptionAndIndependentRepeatSettings(int mode)
    {
        page.SelectButtonCommand.Execute(ButtonRegion.Front);
        page.ActionSelection = macroAction;
        page.SelectedButton.RepeatCount = 255;
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = macroAction;
        page.SelectedButton.RepeatCount = 12;
        page.SelectedButton.RepeatMode = mode;
        page.OverwriteConfirmed = true;
        await shell.ApplyPageCommand.ExecuteAsync(null);

        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding> sent = log.ButtonMappings.Single().Macros;
        Assert.That(sent.Count, Is.EqualTo(2));
        Assert.That(sent[ButtonRegion.Front], Is.EqualTo(new CobraMacroBinding(macro, 0, 255)));
        Assert.That(sent[ButtonRegion.Rear], Is.EqualTo(new CobraMacroBinding(macro, mode, 1)));
        Assert.That(log.ButtonMappings.Single().Mapping[ButtonRegion.Rear], Is.EqualTo(ButtonAction.Macro));
        Assert.That(shell.HasUnsavedChanges, Is.False);

        await shell.ChangeProfileCommand.ExecuteAsync(shell.Session.Profiles[1]);
        Assert.That(page.SelectedButton.IsMacro, Is.False);
        await shell.ChangeProfileCommand.ExecuteAsync(shell.Session.Profiles[0]);
        Assert.That(page.ActionSelection, Is.SameAs(macroAction));
        Assert.That(page.SelectedButton.RepeatMode, Is.EqualTo(mode));
        page.SelectButtonCommand.Execute(ButtonRegion.Front);
        Assert.That(page.ActionSelection, Is.SameAs(macroAction));
        Assert.That(page.SelectedButton.RepeatCount, Is.EqualTo(255));
        page.SelectedButton.RepeatCount = 2;
        Assert.That(shell.IsCurrentPageDirty, Is.True);
        shell.ResetCommand.Execute(null);
        Assert.That(page.SelectedButton.RepeatCount, Is.EqualTo(255));
        Assert.That(shell.IsCurrentPageDirty, Is.False);
    }

    [Test]
    public async Task EditedMacroKeepsAssignedCopyUntilExplicitReplacementAndResetRestoresIt()
    {
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = macroAction;
        page.OverwriteConfirmed = true;
        await shell.ApplyPageCommand.ExecuteAsync(null);
        CobraMacro edited = new(macro.Name, [new(5, true, 0), new(5, false, 0)]);
        library.Update(macro, edited);
        Assert.That(page.ActionSelection, Is.SameAs(macroAction));
        Assert.That(macroAction.Name, Does.Contain("Assigned copy"));
        Assert.That(shell.HasUnsavedChanges, Is.False);

        page.ActionSelection = page.Actions.Single(option => option.Macro == edited);
        Assert.That(shell.HasUnsavedChanges, Is.True);
        Assert.That(page.Actions.Any(option => option.Macro == macro), Is.False);
        shell.ResetCommand.Execute(null);
        Assert.That(page.ActionSelection, Is.SameAs(macroAction));
        Assert.That(page.SelectedButton.Binding?.Macro, Is.EqualTo(macro));
    }

    [Test]
    public async Task RemovingDeletedMacroClearsBindingAfterRetry()
    {
        page.SelectButtonCommand.Execute(ButtonRegion.Rear);
        page.ActionSelection = macroAction;
        library.Update(macro, null);
        log.ButtonMappingFailure = new IOException("disconnected");
        page.OverwriteConfirmed = true;
        await shell.ApplyAllCommand.ExecuteAsync(null);
        Assert.That(shell.HasUnsavedChanges, Is.True);
        Assert.That(shell.Session.HasError, Is.True);
        Assert.That(page.OverwriteConfirmed, Is.False);
        log.ButtonMappingFailure = null;
        page.OverwriteConfirmed = true;
        await shell.ApplyAllCommand.ExecuteAsync(null);
        Assert.That(log.ButtonMappings.Last().Macros[ButtonRegion.Rear].Macro, Is.EqualTo(macro));
        page.ActionSelection = page.Actions.Single(option => option.Action == ButtonAction.Default);
        await shell.ApplyPageCommand.ExecuteAsync(null);
        Assert.That(log.ButtonMappings.Last().Macros, Is.Empty);
        Assert.That(page.Actions.Any(option => option.Macro != null), Is.False);
    }
}
