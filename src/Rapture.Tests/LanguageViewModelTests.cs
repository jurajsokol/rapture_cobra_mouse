using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Ui.Services;

namespace Rapture.Tests;

public class LanguageViewModelTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    private static LanguageOption GetLanguage(MainWindowViewModel viewModel, string? code) =>
        viewModel.Languages.Single(language => language.Code == code);

    [Test]
    public void ViewModelsWithoutALocalizerStartInEnglish()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        Assert.That(viewModel.Session.Profiles[0].Name, Is.EqualTo("Profile 1"));
        Assert.That(viewModel.Session.Status, Is.EqualTo("Refresh devices to find your Cobra Stealth."));
        Assert.That(viewModel.SelectedLanguage?.Code, Is.Null);
    }

    [Test]
    public void SavedLanguageIsSelectedWithoutBeingSavedAgain()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Language = "sk" });
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), store, new LocalizationService());

        Assert.That(viewModel.SelectedLanguage?.Code, Is.EqualTo("sk"));
        Assert.That(store.Saved, Is.Empty);
    }

    [Test]
    public void ChoosingALanguageTranslatesTheTextsAndSavesTheChoice()
    {
        RecordingAppSettingsStore store = new(AppSettings.Default);
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), store, new LocalizationService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");

        viewModel.SelectedLanguage = GetLanguage(viewModel, "cs");

        Assert.That(store.Saved, Is.EqualTo(new[] { new AppSettings { Language = "cs" } }));
        Assert.That(viewModel.Session.Profiles[0].Name, Is.EqualTo("Profil 1"));
        Assert.That(viewModel.LightingPage.LightingModes.Select(mode => mode.Name), Does.Contain("Statické"));
        Assert.That(viewModel.LightingPage.LightingDirections[1].Name, Is.EqualTo("Zleva doprava"));
        Assert.That(viewModel.LightingPage.ColorPresets.Single(preset => preset.Hex == "#22D3EE").Name, Is.EqualTo("Azurová"));
        Assert.That(viewModel.ThemeToggleLabel, Is.EqualTo("Přepnout na světlý motiv"));
        Assert.That(viewModel.ApplyAllLabel, Is.EqualTo("Použít 1 změnu na profil 1"));
        Assert.That(viewModel.DeviceDescription, Is.EqualTo("Ovládání osvětlení je dostupné"));
        Assert.That(viewModel.PerformancePage.DpiStages[0].ShortName, Is.EqualTo("Stupeň 1"));
        Assert.That(viewModel.Session.Status, Is.EqualTo("Obnovením zařízení vyhledejte svou myš Cobra Stealth."));
        Assert.That(viewModel.BatteryDescription, Is.EqualTo("Čekám na hlášení baterie…"));
    }

    [Test]
    public void ChoosingALanguageKeepsTheCurrentSelections()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), new InMemoryAppSettingsStore(),
            new LocalizationService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[2];
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Wave);
        viewModel.LightingPage.SelectedLightingDirection = viewModel.LightingPage.LightingDirections[0];
        viewModel.LightingPage.ChoosePresetCommand.Execute("#00FF00");

        viewModel.SelectedLanguage = GetLanguage(viewModel, "sk");

        Assert.That(viewModel.Session.SelectedProfile?.Number, Is.EqualTo(3));
        Assert.That(viewModel.Session.SelectedProfile?.Name, Is.EqualTo("Profil 3"));
        Assert.That(viewModel.LightingPage.SelectedLightingMode?.Mode, Is.EqualTo(CobraLightingMode.Wave));
        Assert.That(viewModel.LightingPage.SelectedLightingMode?.Name, Is.EqualTo("Vlna"));
        Assert.That(viewModel.LightingPage.SelectedLightingDirection?.Value, Is.EqualTo(0));
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#00FF00"));
    }

    [Test]
    public async Task TheLastStatusIsTranslatedWhenTheLanguageChanges()
    {
        StubCobraDeviceService service = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service, new InMemoryAppSettingsStore(), new LocalizationService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.Session.Status, Does.StartWith("Sent Static, "));

        viewModel.SelectedLanguage = GetLanguage(viewModel, "cs");

        Assert.That(viewModel.Session.Status, Does.StartWith("Do profilu 1 bylo odesláno: Statické, "));
        Assert.That(viewModel.Session.Status, Does.Contain("jas"));
    }

    [Test]
    public void ChoosingSystemDefaultSavesNoLanguage()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Language = "cs" });
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), store, new LocalizationService());

        viewModel.SelectedLanguage = GetLanguage(viewModel, null);

        Assert.That(store.Saved, Is.EqualTo(new[] { new AppSettings { Language = null } }));
    }

    [Test]
    public void LanguageSettingRoundTripsThroughTheJsonStore()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rapture-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(directory, "settings.json");
            JsonAppSettingsStore store = new(path);

            store.Save(new AppSettings { Language = "sk" });

            Assert.That(new JsonAppSettingsStore(path).Load().Language, Is.EqualTo("sk"));
            Assert.That(new JsonAppSettingsStore(path).Load().Theme, Is.EqualTo(AppTheme.Dark));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Test]
    public void SettingsFilesWithoutALanguageStillLoad()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rapture-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "settings.json");
            File.WriteAllText(path, "{\"Theme\":\"Light\"}");

            AppSettings settings = new JsonAppSettingsStore(path).Load();

            Assert.That(settings.Theme, Is.EqualTo(AppTheme.Light));
            Assert.That(settings.Language, Is.Null);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
