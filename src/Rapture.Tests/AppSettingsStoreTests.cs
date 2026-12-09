using NUnit.Framework;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Ui.Services;

namespace Rapture.Tests;

public class AppSettingsStoreTests
{
    private string directory = "";

    [SetUp]
    public void CreateDirectory()
    {
        directory = Path.Combine(Path.GetTempPath(), "rapture-tests-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void DeleteDirectory()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void MissingFileUsesTheDarkTheme()
    {
        JsonAppSettingsStore store = new(Path.Combine(directory, "settings.json"));

        Assert.That(store.Load(), Is.EqualTo(AppSettings.Default));
        Assert.That(store.Load().Theme, Is.EqualTo(AppTheme.Dark));
    }

    [Test]
    public void ThemeRoundTripsAsText()
    {
        string path = Path.Combine(directory, "nested", "settings.json");
        JsonAppSettingsStore store = new(path);

        store.Save(new AppSettings { Theme = AppTheme.Light });

        Assert.That(File.ReadAllText(path), Does.Contain("\"Light\""));
        Assert.That(new JsonAppSettingsStore(path).Load().Theme, Is.EqualTo(AppTheme.Light));
    }

    [TestCase("{ not json")]
    [TestCase("{\"Theme\":\"Purple\"}")]
    [TestCase("null")]
    public void UnreadableFileFallsBackToDark(string content)
    {
        string path = Path.Combine(directory, "settings.json");
        Directory.CreateDirectory(directory);
        File.WriteAllText(path, content);

        Assert.That(new JsonAppSettingsStore(path).Load().Theme, Is.EqualTo(AppTheme.Dark));
    }

    [Test]
    public void ViewModelLoadsAndSavesTheTheme()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Theme = AppTheme.Light });
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), store);

        Assert.That(store.LoadCount, Is.EqualTo(1));
        Assert.That(viewModel.IsDarkTheme, Is.False);
        Assert.That(store.Saved, Is.Empty, "Loading the stored theme must not write it back.");

        viewModel.ToggleThemeCommand.Execute(null);

        Assert.That(viewModel.IsDarkTheme, Is.True);
        Assert.That(viewModel.ThemeToggleLabel, Is.EqualTo("Switch to light theme"));
        Assert.That(store.Saved, Is.EqualTo(new[] { new AppSettings { Theme = AppTheme.Dark } }));
    }

    [Test]
    public void ThemePersistsThroughTheJsonStore()
    {
        string path = Path.Combine(directory, "settings.json");
        using (MainWindowViewModel first = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), new JsonAppSettingsStore(path)))
        {
            Assert.That(first.IsDarkTheme, Is.True);
            first.ToggleThemeCommand.Execute(null);
        }

        using MainWindowViewModel second = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), new JsonAppSettingsStore(path));

        Assert.That(second.IsDarkTheme, Is.False);
    }
}
