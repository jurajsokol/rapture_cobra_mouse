using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Ui.Services;

namespace Rapture.Tests;

public class PageNavigationTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);
    private static readonly CobraDeviceInfo lightingOnlyDevice = new("test-fa61", 0xfa61, 0x1001, 129);

    [Test]
    public void StartsOnTheLightingPage()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Lighting));
        Assert.That(viewModel.SelectedPageIndex, Is.Zero);
        Assert.That(viewModel.IsLightingPage, Is.True);
        Assert.That(viewModel.IsPerformancePage, Is.False);
    }

    [Test]
    public void SidebarIndexSelectsThePage()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        viewModel.SelectedPageIndex = 1;
        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Performance));
        Assert.That(viewModel.IsPerformancePage, Is.True);

        viewModel.SelectedPageIndex = -1;
        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Performance), "An empty selection keeps the page.");
    }

    [Test]
    public void SwitchingPagesSendsNothing()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        viewModel.PerformancePage.DpiStages[0].Dpi = 1000;

        viewModel.SelectedPage = AppPage.Performance;
        viewModel.SelectedPageIndex = 3;
        Assert.That(viewModel.IsButtonMappingPage, Is.True);

        viewModel.LightingPage.ButtonRegionSelectedCommand.Execute(ButtonRegion.Rear);
        ButtonMappingPageViewModel mapping = viewModel.ButtonMappingPage;
        Assert.That(mapping.SelectedButton.Region, Is.EqualTo(ButtonRegion.Rear));
        ButtonActionOption action = mapping.Actions[^1];
        mapping.ActionSelection = action;

        viewModel.SelectedPage = AppPage.Lighting;
        viewModel.LightingPage.ButtonRegionSelectedCommand.Execute(ButtonRegion.Wheel);
        Assert.That(viewModel.IsButtonMappingPage, Is.True);
        Assert.That(mapping.SelectedButton.Region, Is.EqualTo(ButtonRegion.Wheel));
        Assert.That(mapping.SelectedButton.SelectedAction, Is.SameAs(mapping.Actions[0]));
        mapping.SelectButtonCommand.Execute(ButtonRegion.Rear);
        Assert.That(mapping.SelectedButton.SelectedAction, Is.SameAs(action));

        Assert.That(log.Calls, Is.Empty);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(3));
    }

    [Test]
    public void SavedPageIsRestoredWithoutBeingSavedAgain()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Page = AppPage.Performance });
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), store);

        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Performance));
        Assert.That(store.Saved, Is.Empty);
    }

    [Test]
    public void ChoosingAPageSavesIt()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Theme = AppTheme.Light });
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), store);

        viewModel.SelectedPage = AppPage.Performance;

        Assert.That(store.Saved, Is.EqualTo(new[] { new AppSettings { Theme = AppTheme.Light, Page = AppPage.Performance } }));
    }

    [Test]
    public void UnknownSavedPageFallsBackToLighting()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Page = (AppPage)7 });
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), store);

        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Lighting));
    }

    [Test]
    public void PagePersistsThroughTheJsonStore()
    {
        string path = Path.Combine(Path.GetTempPath(), "rapture-tests-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            using (MainWindowViewModel first = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), new JsonAppSettingsStore(path)))
            {
                first.SelectedPage = AppPage.Performance;
            }

            using MainWindowViewModel second = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), new JsonAppSettingsStore(path));

            Assert.That(File.ReadAllText(path), Does.Contain("\"Performance\""));
            Assert.That(second.SelectedPage, Is.EqualTo(AppPage.Performance));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    [Test]
    public void LightingSummaryShowsTheModeAndColor()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        Assert.That(viewModel.LightingPage.LightingPageSummary, Is.EqualTo("Breathing · #FFB400"));

        viewModel.LightingPage.ChoosePresetCommand.Execute("#3B82F6");
        Assert.That(viewModel.LightingPage.LightingPageSummary, Is.EqualTo("Breathing · #3B82F6"));

        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Wave);
        Assert.That(viewModel.LightingPage.LightingPageSummary, Is.EqualTo("Wave"), "Wave chooses its own colors.");
    }

    [Test]
    public void PerformanceSummaryShowsTheStagesAndRate()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        Assert.That(viewModel.PerformancePage.PerformancePageSummary, Is.EqualTo("No mouse selected"));

        viewModel.Session.SelectedDevice = lightingOnlyDevice;
        Assert.That(viewModel.PerformancePage.PerformancePageSummary, Is.EqualTo("Not supported on this connection"));

        viewModel.Session.SelectedDevice = supportedDevice;
        Assert.That(viewModel.PerformancePage.PerformancePageSummary, Is.EqualTo("5 stages"));

        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[^1];
        Assert.That(viewModel.PerformancePage.PerformancePageSummary, Is.EqualTo("5 stages · 1000 Hz"));
    }

    [Test]
    public void PendingChangesAreCountedPerPage()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;
        Assert.That(viewModel.LightingPage.HasLightingPending, Is.False);
        Assert.That(viewModel.PerformancePage.HasPerformancePending, Is.False);

        viewModel.LightingPage.ChoosePresetCommand.Execute("#FF0000");
        viewModel.PerformancePage.DpiStages[2].Dpi = 2400;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[0];

        Assert.That(viewModel.LightingPage.LightingPendingCount, Is.EqualTo(1));
        Assert.That(viewModel.PerformancePage.PerformancePendingCount, Is.EqualTo(2));
        Assert.That(viewModel.LightingPage.LightingPendingCount + viewModel.PerformancePage.PerformancePendingCount,
            Is.EqualTo(viewModel.PendingChangeCount));
        Assert.That(viewModel.LightingPage.LightingPendingText, Is.EqualTo("1 change not applied yet"));
        Assert.That(viewModel.PerformancePage.PerformancePendingText, Is.EqualTo("2 changes not applied yet"));
    }

    [Test]
    public async Task PageApplyLabelsNameTheProfile()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(log.CreateService());
        viewModel.Session.SelectedDevice = supportedDevice;
        Assert.That(viewModel.LightingPage.ApplyLightingLabel, Is.EqualTo("Apply lighting to Profile 1"));
        Assert.That(viewModel.PerformancePage.ApplyPerformanceLabel, Is.EqualTo("No performance changes"));
        Assert.That(viewModel.PerformancePage.ApplyPerformanceCommand.CanExecute(null), Is.False);

        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[2];
        viewModel.PerformancePage.DpiStages[0].Dpi = 900;
        Assert.That(viewModel.LightingPage.ApplyLightingLabel, Is.EqualTo("Apply lighting to Profile 3"));
        Assert.That(viewModel.PerformancePage.ApplyPerformanceLabel, Is.EqualTo("Apply performance to Profile 3"));

        await viewModel.PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "performance" }));
        Assert.That(viewModel.PerformancePage.ApplyPerformanceLabel, Is.EqualTo("No performance changes"));
    }

    [Test]
    public void PageTextsFollowTheLanguage()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService(), new InMemoryAppSettingsStore(),
            new LocalizationService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.PerformancePage.DpiStages[0].Dpi = 900;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[2];

        viewModel.SelectedLanguage = viewModel.Languages.Single(language => language.Code == "cs");

        Assert.That(viewModel.PerformancePage.PerformancePageSummary, Is.EqualTo("5 stupňů · 500 Hz"));
        Assert.That(viewModel.PerformancePage.PerformancePendingText, Is.EqualTo("2 změny zatím nebyly použity"));
        Assert.That(viewModel.LightingPage.ApplyLightingLabel, Is.EqualTo("Použít osvětlení na profil 1"));
        Assert.That(viewModel.PerformancePage.ApplyPerformanceLabel, Is.EqualTo("Použít výkon na profil 1"));
        Assert.That(viewModel.PerformancePage.PollingRates[2].Description, Is.EqualTo("Hlášení každé 2 ms · vyvážené"));
        Assert.That(viewModel.PerformancePage.DpiStages[0].InputName, Is.EqualTo("Hodnota stupně DPI 1"));
    }
}
