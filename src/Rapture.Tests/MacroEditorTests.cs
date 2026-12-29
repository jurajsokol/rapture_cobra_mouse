using Avalonia.Input;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class MacroEditorTests
{
    private string path = "";
    private MacrosPageViewModel editor = null!;
    private ServiceProvider provider = null!;

    private MacrosPageViewModel OpenEditor()
    {
        provider?.Dispose();
        provider = MainWindowViewModelFactory.CreateServices(new StubCobraDeviceService())
            .AddSingleton(new MacroLibrary(path)).BuildServiceProvider();
        return provider.GetRequiredService<MacrosPageViewModel>();
    }

    [SetUp]
    public void SetUp()
    {
        path = Path.Combine(Path.GetTempPath(), $"cobra-{Guid.NewGuid():N}.bin");
        editor = OpenEditor();
        editor.NewCommand.Execute(null);
        editor.Name = "Test";
    }

    [TearDown]
    public void TearDown()
    {
        provider.Dispose();
        File.Delete(path);
    }

    [Test]
    public void RecordingSelectsOnlyRowsAlreadyInTheList()
    {
        editor.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(editor.Current) && editor.Current is not null)
            {
                Assert.That(editor.Steps, Does.Contain(editor.Current));
            }
        };
        editor.RecordCommand.Execute(null);
        editor.Capture(4, true);
        editor.StopRecording();
        Assert.That(editor.Current, Is.SameAs(editor.Steps.Last()));
    }

    [Test]
    public void StopReleasesRemainingKeysInReversePressOrder()
    {
        editor.Timing = 1;
        editor.FixedDelay = 37;
        editor.RecordCommand.Execute(null);
        editor.Capture(4, true);
        editor.Capture(4, true);
        editor.Capture(5, true);
        editor.Capture(4, false);
        editor.Capture(6, true);
        editor.StopRecording();
        editor.Capture(7, true);
        Assert.That(editor.Steps.Select(step => step.ToStep()), Is.EqualTo(new CobraMacroStep[]
        {
            new(4, true, 37), new(5, true, 37), new(4, false, 37),
            new(6, true, 37), new(6, false, 37), new(5, false, 0)
        }));
    }

    [Test]
    public void RecordingReservesSpaceForReleasesAtTheLimit()
    {
        editor.Timing = 2;
        editor.RecordCommand.Execute(null);
        for (byte code = 4; code < 30; code++)
        {
            editor.Capture(code, true);
        }
        editor.StopRecording();
        Assert.That(editor.IsRecording, Is.False);
        Assert.That(editor.Steps, Has.Count.EqualTo(CobraMacro.MaxSteps));
        Assert.That(editor.Steps.First().Delay, Is.EqualTo(2));
        editor.SaveCommand.Execute(null);
        Assert.That(editor.Error, Is.Null);
        Assert.That(editor.Items, Has.Count.EqualTo(1));
    }

    [Test]
    public void EditingChecksPressOrderAndCancelRestoresSavedSteps()
    {
        editor.AddPairCommand.Execute(null);
        editor.MoveCommand.Execute(1);
        editor.SaveCommand.Execute(null);
        Assert.That(editor.Error, Is.Not.Null);
        Assert.That(File.Exists(path), Is.False);
        editor.MoveCommand.Execute(-1);
        editor.Steps[0].Delay = 123;
        editor.SaveCommand.Execute(null);
        editor.EditCommand.Execute(null);
        editor.RemoveCommand.Execute(null);
        Assert.That(editor.Steps, Has.Count.EqualTo(1));
        editor.ClearCommand.Execute(null);
        editor.CancelCommand.Execute(null);
        Assert.That(editor.Steps, Has.Count.EqualTo(2));
        Assert.That(editor.Steps[0].Delay, Is.EqualTo(123));
    }

    [Test]
    public void ImportSaveReloadAndExportPreserveFileContents()
    {
        byte[] file = new byte[240];
        System.Text.Encoding.Unicode.GetBytes("Žltá").CopyTo(file, 0);
        file[48] = 0x42;
        file[51] = 0xab;
        file[52] = 4;
        byte[] events = [0xe0, 1, 0, 1, 0xf1, 1, 10, 0, 0xf1, 2, 20, 0, 0xe0, 2, 0, 0];
        events.CopyTo(file, 56);
        editor.Import(file);
        Assert.That(editor.Name, Is.EqualTo("Žltá"));
        Assert.That(editor.Steps[0].Key, Is.EqualTo(MacroKey.Find(PhysicalKey.ControlLeft)));
        Assert.That(editor.Steps[1].Key.Name, Is.EqualTo("MouseLeft"));
        Assert.That(File.Exists(path), Is.False);
        editor.SaveCommand.Execute(null);
        MacrosPageViewModel reopened = OpenEditor();
        Assert.That(reopened.Selected!.Encode(), Is.EqualTo(file));
        reopened.DeleteCommand.Execute(null);
        Assert.That(new MacroLibrary(path).Items, Is.Empty);
    }

    [Test]
    public void FailedImportAndDuplicateNameDoNotOverwriteLibrary()
    {
        editor.AddPairCommand.Execute(null);
        editor.SaveCommand.Execute(null);
        byte[] original = File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(() => editor.Import(original[..^1]));
        Assert.Throws<InvalidDataException>(() => editor.Import([.. original, 0]));
        Assert.Throws<InvalidDataException>(() => editor.Import(new byte[240]));
        Assert.That(editor.Selected!.Name, Is.EqualTo("Test"));
        editor.Import(original);
        editor.Name = "test";
        editor.SaveCommand.Execute(null);
        Assert.That(editor.Error, Is.Not.Null);
        Assert.That(editor.IsEditing, Is.True);
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
    }

    [Test]
    public void DamagedLibraryIsProtectedFromOverwrite()
    {
        File.WriteAllBytes(path, [1]);
        MacrosPageViewModel reopened = OpenEditor();
        Assert.That(reopened.Error, Is.Not.Null);
        reopened.NewCommand.Execute(null);
        reopened.Name = "New";
        reopened.AddPairCommand.Execute(null);
        reopened.SaveCommand.Execute(null);
        Assert.That(reopened.Error, Is.Not.Null);
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(new byte[] { 1 }));
    }
}
