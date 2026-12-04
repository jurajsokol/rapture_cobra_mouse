using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class PageNavigationTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);
    private static readonly CobraDeviceInfo lightingOnlyDevice = new("test-fa61", 0xfa61, 0x1001, 129);

    [Test]
    public void StartsOnTheLightingPage()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());

        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Lighting));
        Assert.That(viewModel.SelectedPageIndex, Is.Zero);
        Assert.That(viewModel.IsLightingPage, Is.True);
        Assert.That(viewModel.IsPerformancePage, Is.False);
    }

    [Test]
    public void SidebarIndexSelectsThePage()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());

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
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        viewModel.ChoosePresetCommand.Execute("#FF0000");
        viewModel.DpiStages[0].Dpi = 1000;

        viewModel.SelectedPage = AppPage.Performance;
        viewModel.SelectedPage = AppPage.Lighting;

        Assert.That(log.Calls, Is.Empty);
        Assert.That(viewModel.PendingChangeCount, Is.EqualTo(2));
    }

    [Test]
    public void SavedPageIsRestoredWithoutBeingSavedAgain()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Page = AppPage.Performance });
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService(), store);

        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Performance));
        Assert.That(store.Saved, Is.Empty);
    }

    [Test]
    public void ChoosingAPageSavesIt()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Theme = AppTheme.Light });
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService(), store);

        viewModel.SelectedPage = AppPage.Performance;

        Assert.That(store.Saved, Is.EqualTo(new[] { new AppSettings { Theme = AppTheme.Light, Page = AppPage.Performance } }));
    }

    [Test]
    public void UnknownSavedPageFallsBackToLighting()
    {
        RecordingAppSettingsStore store = new(new AppSettings { Page = (AppPage)7 });
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService(), store);

        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Lighting));
    }

    [Test]
    public void PagePersistsThroughTheJsonStore()
    {
        string path = Path.Combine(Path.GetTempPath(), "rapture-tests-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            using (MainWindowViewModel first = new(new StubCobraDeviceService(), new JsonAppSettingsStore(path)))
            {
                first.SelectedPage = AppPage.Performance;
            }

            using MainWindowViewModel second = new(new StubCobraDeviceService(), new JsonAppSettingsStore(path));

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
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());

        Assert.That(viewModel.LightingPageSummary, Is.EqualTo("Breathing · #FFB400"));

        viewModel.ChoosePresetCommand.Execute("#3B82F6");
        Assert.That(viewModel.LightingPageSummary, Is.EqualTo("Breathing · #3B82F6"));

        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Wave);
        Assert.That(viewModel.LightingPageSummary, Is.EqualTo("Wave"), "Wave chooses its own colors.");
    }

    [Test]
    public void PerformanceSummaryShowsTheStagesAndRate()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());
        Assert.That(viewModel.PerformancePageSummary, Is.EqualTo("No mouse selected"));

        viewModel.SelectedDevice = lightingOnlyDevice;
        Assert.That(viewModel.PerformancePageSummary, Is.EqualTo("Not supported on this connection"));

        viewModel.SelectedDevice = supportedDevice;
        Assert.That(viewModel.PerformancePageSummary, Is.EqualTo("5 stages"));

        viewModel.SelectedPollingRate = viewModel.PollingRates[^1];
        Assert.That(viewModel.PerformancePageSummary, Is.EqualTo("5 stages · 1000 Hz"));
    }

    [Test]
    public void PendingChangesAreCountedPerPage()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };
        Assert.That(viewModel.HasLightingPending, Is.False);
        Assert.That(viewModel.HasPerformancePending, Is.False);

        viewModel.ChoosePresetCommand.Execute("#FF0000");
        viewModel.DpiStages[2].Dpi = 2400;
        viewModel.SelectedPollingRate = viewModel.PollingRates[0];

        Assert.That(viewModel.LightingPendingCount, Is.EqualTo(1));
        Assert.That(viewModel.PerformancePendingCount, Is.EqualTo(2));
        Assert.That(viewModel.LightingPendingCount + viewModel.PerformancePendingCount,
            Is.EqualTo(viewModel.PendingChangeCount));
        Assert.That(viewModel.LightingPendingText, Is.EqualTo("1 change not applied yet"));
        Assert.That(viewModel.PerformancePendingText, Is.EqualTo("2 changes not applied yet"));
    }

    [Test]
    public async Task PageApplyLabelsNameTheProfile()
    {
        DeviceCallLog log = new();
        using MainWindowViewModel viewModel = new(log.CreateService()) { SelectedDevice = supportedDevice };
        Assert.That(viewModel.ApplyLightingLabel, Is.EqualTo("Apply lighting to Profile 1"));
        Assert.That(viewModel.ApplyPerformanceLabel, Is.EqualTo("No performance changes"));
        Assert.That(viewModel.ApplyPerformanceCommand.CanExecute(null), Is.False);

        viewModel.SelectedProfile = viewModel.Profiles[2];
        viewModel.DpiStages[0].Dpi = 900;
        Assert.That(viewModel.ApplyLightingLabel, Is.EqualTo("Apply lighting to Profile 3"));
        Assert.That(viewModel.ApplyPerformanceLabel, Is.EqualTo("Apply performance to Profile 3"));

        await viewModel.ApplyPerformanceCommand.ExecuteAsync(null);

        Assert.That(log.Calls, Is.EqualTo(new[] { "performance" }));
        Assert.That(viewModel.ApplyPerformanceLabel, Is.EqualTo("No performance changes"));
    }

    [Test]
    public void PageTextsFollowTheLanguage()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService(), new InMemoryAppSettingsStore(),
            new LocalizationService())
        {
            SelectedDevice = supportedDevice
        };
        viewModel.DpiStages[0].Dpi = 900;
        viewModel.SelectedPollingRate = viewModel.PollingRates[2];

        viewModel.SelectedLanguage = viewModel.Languages.Single(language => language.Code == "cs");

        Assert.That(viewModel.PerformancePageSummary, Is.EqualTo("5 stupňů · 500 Hz"));
        Assert.That(viewModel.PerformancePendingText, Is.EqualTo("2 změny zatím nebyly použity"));
        Assert.That(viewModel.ApplyLightingLabel, Is.EqualTo("Použít osvětlení na profil 1"));
        Assert.That(viewModel.ApplyPerformanceLabel, Is.EqualTo("Použít výkon na profil 1"));
        Assert.That(viewModel.PollingRates[2].Description, Is.EqualTo("Hlášení každé 2 ms · vyvážené"));
        Assert.That(viewModel.DpiStages[0].InputName, Is.EqualTo("Hodnota stupně DPI 1"));
    }
}
