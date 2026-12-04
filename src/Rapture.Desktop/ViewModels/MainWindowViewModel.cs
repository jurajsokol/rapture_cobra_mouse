using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;

namespace Rapture.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private const double minimumPreviewOpacity = 0.35;
    private static readonly RgbColor sampleColor = new(255, 180, 0);

    private readonly ICobraDeviceService devices;
    private readonly IAppSettingsStore settingsStore;
    private readonly ILocalizer localizer;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? batteryLifetime;
    private int activeProfileReportVersion;
    private AppSettings appSettings;
    private bool isSyncingHexInput;
    // Status texts are rebuilt from these when the language changes.
    private Func<string>? statusFactory;
    private Func<string>? batteryStatusFactory;
    private readonly IReadOnlyList<ColorPresetOption> wheelColorPresets;
    private readonly Dictionary<int, CobraLightingSettings> profileSelections = [];
    private readonly Dictionary<(string DevicePath, int Profile), CobraLightingSettings> appliedLighting = [];
    private readonly Dictionary<(string DevicePath, int Profile), PollingRateOption> pollingRateSelections = [];
    private readonly Dictionary<(string DevicePath, int Profile), int> appliedPollingRates = [];
    private readonly Dictionary<(string DevicePath, int Profile), IReadOnlyList<DpiStageViewModel>> dpiSelections = [];

    // Tests and tools use these overloads. They always start in English, whatever the system language is.
    public MainWindowViewModel(ICobraDeviceService devices)
        : this(devices, new InMemoryAppSettingsStore())
    {
    }

    public MainWindowViewModel(ICobraDeviceService devices, IAppSettingsStore settingsStore)
        : this(devices, settingsStore, new LocalizationService())
    {
    }

    public MainWindowViewModel(ICobraDeviceService devices, IAppSettingsStore settingsStore, ILocalizer localizer)
    {
        this.devices = devices;
        this.settingsStore = settingsStore;
        this.localizer = localizer;
        appSettings = settingsStore.Load();

        Profiles = Array.AsReadOnly<MouseProfileOption>(
        [
            new(1, GetProfileName(1)),
            new(2, GetProfileName(2)),
            new(3, GetProfileName(3)),
            new(4, GetProfileName(4)),
            new(5, GetProfileName(5))
        ]);

        // Nine mockup presets plus Yellow, a color verified by USB capture.
        ColorPresets = Array.AsReadOnly<ColorPresetOption>(
        [
            CreateColorPreset("Color_Amber", "#FFB400"),
            CreateColorPreset("Color_Orange", "#FF6A00"),
            CreateColorPreset("Color_Red", "#FF3B3B"),
            CreateColorPreset("Color_Pink", "#FF4FD8"),
            CreateColorPreset("Color_Violet", "#8B5CF6"),
            CreateColorPreset("Color_Blue", "#3B82F6"),
            CreateColorPreset("Color_Cyan", "#22D3EE"),
            CreateColorPreset("Color_Lime", "#9BE15D"),
            CreateColorPreset("Color_White", "#FFFFFF"),
            CreateColorPreset("Color_Yellow", "#FFFF00")
        ]);
        wheelColorPresets = Array.AsReadOnly<ColorPresetOption>(
        [
            CreateColorPreset("Mode_Off", "#000000"),
            CreateColorPreset("Color_Red", "#FF0000"),
            CreateColorPreset("Color_Green", "#00FF00"),
            CreateColorPreset("Color_Blue", "#0000FF"),
            CreateColorPreset("Color_Yellow", "#FFFF00"),
            CreateColorPreset("Color_Magenta", "#FF00FF"),
            CreateColorPreset("Color_Cyan", "#00FFFF"),
            CreateColorPreset("Color_White", "#FFFFFF")
        ]);

        LightingModes = Array.AsReadOnly<LightingModeOption>(
        [
            CreateLightingMode(CobraLightingMode.Off),
            CreateLightingMode(CobraLightingMode.Static),
            CreateLightingMode(CobraLightingMode.Breathing),
            CreateLightingMode(CobraLightingMode.Neon),
            CreateLightingMode(CobraLightingMode.CycleBreathing),
            CreateLightingMode(CobraLightingMode.StaticDpi),
            CreateLightingMode(CobraLightingMode.BreathingDpi),
            CreateLightingMode(CobraLightingMode.Wave),
            CreateLightingMode(CobraLightingMode.MarqueeMixedColor)
        ]);

        LightingDirections = Array.AsReadOnly<LightingDirectionOption>(
        [
            new(0, GetDirectionName(0)),
            new(1, GetDirectionName(1))
        ]);

        PollingRates = CobraPollingRateProtocol.Rates
            .Select(rate => new PollingRateOption(rate, GetPollingRateDescription(rate)))
            .ToArray();

        // The language names are not translated; each language is shown in its own language.
        Languages = Array.AsReadOnly<LanguageOption>(
        [
            new(null, localizer["Language_System"]),
            new(SupportedLanguages.English, "English"),
            new(SupportedLanguages.Czech, "Čeština"),
            new(SupportedLanguages.Slovak, "Slovenčina")
        ]);

        // The initial selections are set on the backing fields on purpose, so no change handlers run and
        // nothing is recalculated or saved yet.
#pragma warning disable MVVMTK0034
        selectedProfile = Profiles[0];
        selectedLightingMode = LightingModes.Single(mode => mode.Mode == CobraLightingMode.Breathing);
        selectedLightingDirection = LightingDirections.Single(
            direction => direction.Value == CobraLightingSettings.DefaultDirection);
        // The app has already applied the saved language before it creates this view model.
        string? savedLanguage = SupportedLanguages.IsSupported(appSettings.Language) ? appSettings.Language : null;
        selectedLanguage = Languages.Single(language => language.Code == savedLanguage);
        selectedPage = Enum.IsDefined(appSettings.Page) ? appSettings.Page : AppPage.Lighting;
#pragma warning restore MVVMTK0034

        SetStatus(() => localizer["Status_Initial"]);
        SetBatteryStatus(() => localizer["Battery_SelectMouse"]);
        // Loading the theme only changes the UI; it never sends anything to the mouse.
        IsDarkTheme = appSettings.Theme != AppTheme.Light;
        UpdateChangeState();
        localizer.CultureChanged += OnCultureChanged;
    }

    public ObservableCollection<CobraDeviceInfo> Devices { get; } = [];

    public IReadOnlyList<MouseProfileOption> Profiles { get; }

    public IReadOnlyList<ColorPresetOption> ColorPresets { get; }

    // ---------------------------------------------------------------- Language

    public IReadOnlyList<LanguageOption> Languages { get; }

    [ObservableProperty]
    private LanguageOption? selectedLanguage;

    // Only the user's choice reaches here; it changes the UI language and is saved. Sends nothing to the mouse.
    partial void OnSelectedLanguageChanged(LanguageOption? value)
    {
        if (value is null)
        {
            return;
        }

        localizer.SetLanguage(value.Code);
        AppSettings updated = appSettings with { Language = value.Code };
        if (updated != appSettings)
        {
            appSettings = updated;
            settingsStore.Save(updated);
        }
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        foreach (MouseProfileOption profile in Profiles)
        {
            profile.Name = GetProfileName(profile.Number);
        }
        foreach (LightingModeOption mode in LightingModes)
        {
            mode.Name = GetLightingModeName(mode.Mode);
        }
        RefreshDirectionNames();
        foreach (ColorPresetOption preset in ColorPresets.Concat(wheelColorPresets))
        {
            preset.Name = localizer[preset.ResourceKey];
        }
        foreach (PollingRateOption rate in PollingRates)
        {
            rate.Description = GetPollingRateDescription(rate.RateHz);
        }
        Languages[0].Name = localizer["Language_System"];
        foreach (IReadOnlyList<DpiStageViewModel> stages in dpiSelections.Values)
        {
            foreach (DpiStageViewModel stage in stages)
            {
                stage.RefreshLocalizedText();
            }
        }

        if (statusFactory is not null)
        {
            Status = statusFactory();
        }
        if (batteryStatusFactory is not null)
        {
            BatteryStatus = batteryStatusFactory();
        }

        OnPropertyChanged(nameof(ThemeToggleLabel));
        OnPropertyChanged(nameof(PerformanceUnavailableText));
        OnPropertyChanged(nameof(SpeedDescription));
        OnPropertyChanged(nameof(BrightnessDescription));
        OnPropertyChanged(nameof(LightingDescription));
        OnPropertyChanged(nameof(LightingSummary));
        OnPropertyChanged(nameof(ButtonRegionLabel));
        OnPropertyChanged(nameof(SelectedDeviceName));
        OnPropertyChanged(nameof(DeviceDescription));
        OnPropertyChanged(nameof(BatteryDescription));
        OnPropertyChanged(nameof(BatteryShortText));
        OnPropertyChanged(nameof(ApplyAllLabel));
        OnPropertyChanged(nameof(LightingPageSummary));
        OnPropertyChanged(nameof(PerformancePageSummary));
        OnPropertyChanged(nameof(ProfilesPageSummary));
        OnPropertyChanged(nameof(ProfileSwitchNotice));
        OnPropertyChanged(nameof(ApplyProfileSwitchLabel));
        OnPropertyChanged(nameof(LightingPendingText));
        OnPropertyChanged(nameof(PerformancePendingText));
        OnPropertyChanged(nameof(ApplyLightingLabel));
        OnPropertyChanged(nameof(ApplyPerformanceLabel));
        OnPropertyChanged(nameof(UnsavedChangesText));
        OnPropertyChanged(nameof(ApplyPageLabel));
        OnPropertyChanged(nameof(LeavePrompt));
        OnPropertyChanged(nameof(SavedToastText));
        OnPropertyChanged(nameof(ConnectionText));
    }

    private string GetProfileName(int number) => localizer.Format("Profile_Name", number);

    // For example "Reports every 8 ms · fewest reports". The interval follows from the rate.
    private string GetPollingRateDescription(int rateHz) =>
        localizer.Format($"Polling_Description_{rateHz}", 1000 / rateHz);

    private string GetDirectionName(int value) => SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.MarqueeMixedColor => localizer[value == 0 ? "Direction_StartLeft" : "Direction_StartRight"],
        CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi => GetDpiDirectionName(value),
        _ => localizer[value == 0 ? "Direction_RightToLeft" : "Direction_LeftToRight"]
    };

    private string GetDpiDirectionName(int value) =>
        localizer[value == 0 ? "Direction_ActiveDpiColor" : "Direction_CycleDpiColors"];

    private void RefreshDirectionNames()
    {
        foreach (LightingDirectionOption direction in LightingDirections)
        {
            direction.Name = GetDirectionName(direction.Value);
        }
    }

    private string GetLightingModeName(CobraLightingMode mode) => localizer[$"Mode_{mode}"];

    private ColorPresetOption CreateColorPreset(string resourceKey, string hex) =>
        new(resourceKey, localizer[resourceKey], hex);

    private LightingModeOption CreateLightingMode(CobraLightingMode mode) => new(mode, GetLightingModeName(mode));

    // Shows a status text that is rebuilt from the factory when the language changes.
    private void SetStatus(Func<string> factory)
    {
        statusFactory = factory;
        Status = factory();
    }

    private void SetBatteryStatus(Func<string> factory)
    {
        batteryStatusFactory = factory;
        BatteryStatus = factory();
    }

    // The current status as a factory, so a later message can wrap it and still follow language changes.
    private Func<string> CaptureStatus()
    {
        Func<string>? factory = statusFactory;
        string text = Status;
        return factory ?? (() => text);
    }

    // ---------------------------------------------------------------- Theme

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeToggleLabel))]
    private bool isDarkTheme = true;

    public string ThemeToggleLabel =>
        IsDarkTheme ? localizer["Theme_SwitchToLight"] : localizer["Theme_SwitchToDark"];

    partial void OnIsDarkThemeChanged(bool value)
    {
        AppSettings updated = appSettings with { Theme = value ? AppTheme.Dark : AppTheme.Light };
        if (updated != appSettings)
        {
            appSettings = updated;
            settingsStore.Save(updated);
        }
    }

    // Changes only the app theme. Sends nothing to the mouse.
    [RelayCommand]
    private void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
    }

    // ---------------------------------------------------------------- Pages

    // The sidebar page shown in the main area. Switching pages only changes the UI; it sends nothing.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPageIndex))]
    [NotifyPropertyChangedFor(nameof(IsLightingPage))]
    [NotifyPropertyChangedFor(nameof(IsPerformancePage))]
    [NotifyPropertyChangedFor(nameof(IsProfilesPage))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private AppPage selectedPage;

    // The sidebar list's selected index. Indexes that are not pages are ignored.
    public int SelectedPageIndex
    {
        get => (int)SelectedPage;
        set
        {
            if (Enum.IsDefined((AppPage)value))
            {
                SelectedPage = (AppPage)value;
            }
        }
    }

    public bool IsLightingPage => SelectedPage == AppPage.Lighting;
    public bool IsPerformancePage => SelectedPage == AppPage.Performance;
    public bool IsProfilesPage => SelectedPage == AppPage.Profiles;

    [RelayCommand]
    private void OpenPerformance() => SelectedPage = AppPage.Performance;

    partial void OnSelectedPageChanged(AppPage value)
    {
        HideSavedToast();
        RefreshUnsavedState();
        AppSettings updated = appSettings with { Page = value };
        if (updated != appSettings)
        {
            appSettings = updated;
            settingsStore.Save(updated);
        }
    }

    // Sidebar summary, for example "Breathing · #FFB400".
    public string LightingPageSummary => SelectedLightingMode switch
    {
        null => localizer["Summary_ChooseMode"],
        { SupportsColor: true } mode => $"{mode.Name} · {HexColor}",
        { } mode => mode.Name
    };

    // Sidebar summary, for example "5 stages · 1000 Hz".
    public string PerformancePageSummary
    {
        get
        {
            if (SelectedDevice is null)
            {
                return localizer["Device_NoneSelected"];
            }
            if (DpiStages.Count == 0)
            {
                return localizer["Nav_PerformanceUnsupported"];
            }

            int enabledCount = EnabledDpiStages.Count;
            string stages = localizer.FormatCount("Nav_DpiStages", enabledCount, enabledCount);
            return SelectedPollingRate is { } rate ? $"{stages} · {rate.Name}" : stages;
        }
    }

    // Unapplied changes per page; together they make up PendingChangeCount.
    public int LightingPendingCount => HasPendingLighting ? 1 : 0;
    public int PerformancePendingCount => (HasDpiEdits ? 1 : 0) + (HasPendingPollingRate ? 1 : 0);
    public bool HasLightingPending => LightingPendingCount > 0;
    public bool HasPerformancePending => PerformancePendingCount > 0;
    public string LightingPendingText => localizer.FormatCount("PendingChanges", LightingPendingCount, LightingPendingCount);
    public string PerformancePendingText =>
        localizer.FormatCount("PendingChanges", PerformancePendingCount, PerformancePendingCount);

    // Primary button of the lighting page (ApplyCommand sends the complete lighting report).
    public string ApplyLightingLabel => localizer.Format("ApplyLighting_Label", SelectedProfile?.Number.ToString() ?? "");

    // Primary button of the performance page (ApplyPerformanceCommand sends only changed settings).
    public string ApplyPerformanceLabel => HasPerformancePending
        ? localizer.Format("ApplyPerformance_Label", SelectedProfile?.Number.ToString() ?? "")
        : localizer["ApplyPerformance_NoChanges"];

    // ---------------------------------------------------------------- Profile

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfilesPageSummary))]
    [NotifyPropertyChangedFor(nameof(ProfileSwitchNotice))]
    [NotifyPropertyChangedFor(nameof(ShowProfileSwitchNotice))]
    [NotifyPropertyChangedFor(nameof(HasPendingProfileSwitch))]
    [NotifyCanExecuteChangedFor(nameof(ApplyProfileSwitchCommand))]
    private MouseProfileOption? activeProfile;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingProfileSwitch))]
    [NotifyPropertyChangedFor(nameof(ApplyProfileSwitchLabel))]
    [NotifyCanExecuteChangedFor(nameof(ApplyProfileSwitchCommand))]
    private MouseProfileOption? pendingActiveProfile;

    public bool CanSelectActiveProfile => CanChangeSelection && SelectedDevice?.SupportsProfileSwitch == true;
    public bool HasPendingProfileSwitch => PendingActiveProfile is not null && PendingActiveProfile != ActiveProfile;
    public string ApplyProfileSwitchLabel => localizer.Format("Profiles_Apply", PendingActiveProfile?.Name ?? "");
    public string ProfilesPageSummary => ActiveProfile is { } profile
        ? localizer.Format("Profiles_ActiveSummary", profile.Name)
        : localizer["Profiles_Unknown"];
    public bool ShowProfileSwitchNotice => SelectedDevice?.SupportsProfileSwitch != true || ActiveProfile is null;
    public string ProfileSwitchNotice => SelectedDevice switch
    {
        null => localizer["Profiles_SelectMouse"],
        { SupportsProfileSwitch: false } => localizer["Profiles_Unsupported"],
        _ => localizer["Profiles_Unknown"]
    };

    partial void OnActiveProfileChanged(MouseProfileOption? oldValue, MouseProfileOption? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsActive = false;
        }
        if (newValue is not null)
        {
            newValue.IsActive = true;
        }
        if (PendingActiveProfile is null || PendingActiveProfile == oldValue)
        {
            PendingActiveProfile = newValue;
        }
    }

    private void RecordProfileWrite(CobraDeviceInfo device, int profile, int reportVersion)
    {
        // Prefer a device report received during the write over the locally requested state.
        if (SelectedDevice == device && activeProfileReportVersion == reportVersion)
        {
            ActiveProfile = Profiles.First(option => option.Number == profile);
        }
    }

    private bool CanApplyProfileSwitch() => CanSelectActiveProfile && HasPendingProfileSwitch;

    [RelayCommand(CanExecute = nameof(CanApplyProfileSwitch))]
    private async Task ApplyProfileSwitchAsync()
    {
        if (!CanApplyProfileSwitch() || SelectedDevice is not { } device || PendingActiveProfile is not { } profile)
        {
            return;
        }

        int reportVersion = activeProfileReportVersion;
        IsBusy = true;
        HasError = false;
        try
        {
            await devices.SwitchProfileAsync(device, profile.Number, lifetime.Token);
            RecordProfileWrite(device, profile.Number, reportVersion);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ShowError("Error_ProfileSwitch", exception);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(CanEditPerformance))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    [NotifyPropertyChangedFor(nameof(ApplyLightingLabel))]
    [NotifyPropertyChangedFor(nameof(ApplyPerformanceLabel))]
    private MouseProfileOption? selectedProfile;

    partial void OnSelectedProfileChanging(MouseProfileOption? value)
    {
        if (SelectedProfile is { } previous && SelectedLightingMode is { } mode)
        {
            profileSelections[previous.Number] = new CobraLightingSettings(mode.Mode,
                new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B), Brightness, Speed,
                previous.Number, SelectedLightingDirection?.Value ?? CobraLightingSettings.DefaultDirection);
        }
    }

    partial void OnSelectedProfileChanged(MouseProfileOption? value)
    {
        HideSavedToast();
        OnPropertyChanged(nameof(ProfileSelection));
        OnPropertyChanged(nameof(NeedsSelection));
        OnPropertyChanged(nameof(ApplyPageLabel));
        OnPropertyChanged(nameof(LeavePrompt));
        LoadPerformanceSelection();
        if (value is not null)
        {
            LoadLightingSelection(profileSelections.GetValueOrDefault(value.Number) ?? CreateSampleLighting(value.Number));
        }
        UpdateChangeState();
    }

    private void LoadLightingSelection(CobraLightingSettings settings)
    {
        SelectedLightingMode = LightingModes.Single(mode => mode.Mode == settings.Mode);
        SelectedColor = Color.FromRgb(settings.Color.Red, settings.Color.Green, settings.Color.Blue);
        Brightness = settings.Brightness;
        Speed = settings.Speed;
        SelectedLightingDirection = LightingDirections.Single(direction => direction.Value == settings.Direction);
    }

    // ---------------------------------------------------------------- Performance

    public IReadOnlyList<PollingRateOption> PollingRates { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(PerformancePageSummary))]
    private PollingRateOption? selectedPollingRate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDpiStages))]
    [NotifyPropertyChangedFor(nameof(IsPerformanceUnavailable))]
    [NotifyPropertyChangedFor(nameof(PerformancePageSummary))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    private IReadOnlyList<DpiStageViewModel> dpiStages = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PerformancePageSummary))]
    private IReadOnlyList<DpiStageViewModel> enabledDpiStages = [];

    // The highest DPI among the stages; the stage overview scales its bars to it.
    [ObservableProperty]
    private int highestStageDpi;

    // The stage the DPI slider edits.
    [ObservableProperty]
    private DpiStageViewModel? selectedDpiStage;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyPropertyChangedFor(nameof(PendingChangeCount))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingCount))]
    [NotifyPropertyChangedFor(nameof(HasPerformancePending))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingText))]
    [NotifyPropertyChangedFor(nameof(ApplyPerformanceLabel))]
    private bool hasDpiEdits;

    // True when the selected polling rate differs from the last one applied to this device and profile.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyPropertyChangedFor(nameof(PendingChangeCount))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingCount))]
    [NotifyPropertyChangedFor(nameof(HasPerformancePending))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingText))]
    [NotifyPropertyChangedFor(nameof(ApplyPerformanceLabel))]
    private bool hasPendingPollingRate;

    public bool CanEditPerformance =>
        !IsBusy && SelectedDevice?.SupportsDpi == true && SelectedProfile is not null;

    public bool HasDpiStages => DpiStages.Count > 0;
    public bool IsPerformanceUnavailable => DpiStages.Count == 0;
    public string PerformanceUnavailableText => SelectedDevice is null
        ? localizer["Performance_SelectMouse"]
        : localizer["Performance_Unsupported"];
    public int MinimumDpi => CobraDpiProtocol.MinimumDpi;
    public int MaximumDpi => CobraDpiProtocol.MaximumDpi;

    partial void OnSelectedPollingRateChanged(PollingRateOption? value)
    {
        if (SelectedDevice is { } device && SelectedProfile is { } profile)
        {
            if (value is not null)
            {
                pollingRateSelections[(device.DevicePath, profile.Number)] = value;
            }
            else
            {
                pollingRateSelections.Remove((device.DevicePath, profile.Number));
            }
        }
        UpdateChangeState();
    }

    partial void OnDpiStagesChanged(IReadOnlyList<DpiStageViewModel> value)
    {
        SelectedDpiStage = value.FirstOrDefault();
        UpdateEnabledDpiStages();
    }

    private void LoadPerformanceSelection()
    {
        if (SelectedDevice is not { SupportsDpi: true } device || SelectedProfile is not { } profile)
        {
            DpiStages = [];
            HasDpiEdits = false;
            SelectedPollingRate = null;
            return;
        }

        (string, int) key = (device.DevicePath, profile.Number);
        if (!dpiSelections.TryGetValue(key, out IReadOnlyList<DpiStageViewModel>? stages))
        {
            stages = CobraDpiProtocol.DefaultStages
                .Select((dpi, index) => new DpiStageViewModel(index + 1, dpi, localizer, wheelColorPresets))
                .ToArray();
            foreach (DpiStageViewModel stage in stages)
            {
                stage.PropertyChanged += (_, args) =>
                {
                    if (!ReferenceEquals(DpiStages, stages))
                    {
                        return;
                    }
                    if (args.PropertyName == nameof(DpiStageViewModel.IsStageEnabled))
                    {
                        UpdateEnabledDpiStages();
                    }
                    if (args.PropertyName == nameof(DpiStageViewModel.HasEdits))
                    {
                        UpdateDpiEdits();
                    }
                };
            }
            dpiSelections[key] = stages;
        }
        DpiStages = stages;
        UpdateDpiEdits();
        SelectedPollingRate = pollingRateSelections.GetValueOrDefault(key);
    }

    private void UpdateDpiEdits()
    {
        HasDpiEdits = DpiStages.Any(stage => stage.HasEdits);
        HighestStageDpi = EnabledDpiStages.Count > 0 ? EnabledDpiStages.Max(stage => stage.Dpi) : 0;
        RefreshUnsavedState();
    }

    private void UpdateEnabledDpiStages() =>
        EnabledDpiStages = DpiStages.Where(stage => stage.IsStageEnabled).ToArray();

    // ---------------------------------------------------------------- Lighting

    public IReadOnlyList<LightingModeOption> LightingModes { get; }

    public IReadOnlyList<LightingDirectionOption> LightingDirections { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(IsPreviewDirectionReversed))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(ShowsReapplyDpiColor))]
    private LightingDirectionOption? selectedLightingDirection;

    partial void OnSelectedLightingDirectionChanged(LightingDirectionOption? value) => UpdateChangeState();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(ShowsDpiColorEditorLink))]
    [NotifyPropertyChangedFor(nameof(CanAdjustBrightness))]
    [NotifyPropertyChangedFor(nameof(CanAdjustSpeed))]
    [NotifyPropertyChangedFor(nameof(CanAdjustDirection))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(ShowsReapplyDpiColor))]
    [NotifyPropertyChangedFor(nameof(BrightnessDescription))]
    [NotifyPropertyChangedFor(nameof(SpeedDescription))]
    [NotifyPropertyChangedFor(nameof(ShowsColorPicker))]
    [NotifyPropertyChangedFor(nameof(ShowsSpeed))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    [NotifyPropertyChangedFor(nameof(MousePreviewBrush))]
    [NotifyPropertyChangedFor(nameof(IsPreviewOff))]
    [NotifyPropertyChangedFor(nameof(IsPreviewPulsing))]
    [NotifyPropertyChangedFor(nameof(PreviewCycleMode))]
    [NotifyPropertyChangedFor(nameof(PreviewCycleOpacity))]
    [NotifyPropertyChangedFor(nameof(LightingPageSummary))]
    private LightingModeOption? selectedLightingMode;

    partial void OnSelectedLightingModeChanged(LightingModeOption? value)
    {
        RefreshDirectionNames();
        UpdateChangeState();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedDescription))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    private int speed = CobraLightingSettings.DefaultSpeed;

    partial void OnSpeedChanged(int value)
    {
        int clamped = Math.Clamp(value, CobraLightingSettings.MinimumSpeed, CobraLightingSettings.MaximumSpeed);
        if (clamped != value)
        {
            Speed = clamped;
            return;
        }
        UpdateChangeState();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BrightnessDescription))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    [NotifyPropertyChangedFor(nameof(MousePreviewBrush))]
    [NotifyPropertyChangedFor(nameof(PreviewCycleOpacity))]
    private int brightness = CobraLightingSettings.MaximumBrightness;

    partial void OnBrightnessChanged(int value)
    {
        int clamped = Math.Clamp(value, CobraLightingSettings.MinimumBrightness,
            CobraLightingSettings.MaximumBrightness);
        if (clamped != value)
        {
            Brightness = clamped;
            return;
        }
        UpdateChangeState();
    }

    public bool CanChooseColor => !IsBusy && SelectedLightingMode?.SupportsColor == true;
    public bool CanAdjustBrightness => !IsBusy && SelectedLightingMode?.SupportsBrightness == true;
    public bool CanAdjustSpeed => !IsBusy && SelectedLightingMode?.SupportsSpeed == true;
    public bool CanAdjustDirection => !IsBusy && SelectedLightingMode is not null;
    public bool ShowsColorPicker => SelectedLightingMode?.SupportsColor == true;
    public bool ShowsSpeed => SelectedLightingMode?.SupportsSpeed == true;
    public bool ShowsReapplyDpiColor => !IsLightingDirty && IsPreviewDirectionReversed &&
        SelectedLightingMode?.Mode is CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi;

    public bool ShowsDpiColorEditorLink =>
        SelectedLightingMode?.Mode is CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi;
    public string SpeedDescription => SelectedLightingMode?.SupportsSpeed == true
        ? $"{Speed} / {CobraLightingSettings.MaximumSpeed}"
        : localizer["Speed_NoAnimation"];
    public string BrightnessDescription => SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.Off => localizer["Brightness_Off"],
        CobraLightingMode.Wave => localizer["Brightness_Fixed"],
        null => localizer["Brightness_SelectMode"],
        _ => $"{Brightness} / {CobraLightingSettings.MaximumBrightness}"
    };
    public string LightingDescription => SelectedProfile is null
        ? localizer["LightingDesc_ChooseProfile"]
        : SelectedLightingMode?.Mode switch
        {
            CobraLightingMode.Off => localizer.Format("LightingDesc_Off", SelectedProfile.Number),
            CobraLightingMode.Static => localizer.Format("LightingDesc_Static", SelectedProfile.Number),
            CobraLightingMode.Breathing => localizer.Format("LightingDesc_Breathing", SelectedProfile.Number),
            CobraLightingMode.StaticDpi => localizer[IsPreviewDirectionReversed ?
                "LightingDesc_StaticDpiSingle" : "LightingDesc_StaticDpi"],
            CobraLightingMode.BreathingDpi => localizer[IsPreviewDirectionReversed ?
                "LightingDesc_BreathingDpiSingle" : "LightingDesc_BreathingDpi"],
            null => localizer["LightingDesc_ChooseMode"],
            _ => localizer.Format("LightingDesc_Multicolor", SelectedProfile.Number)
        };

    // ---------------------------------------------------------------- Color

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HexColor))]
    [NotifyPropertyChangedFor(nameof(PreviewBrush))]
    [NotifyPropertyChangedFor(nameof(MousePreviewBrush))]
    [NotifyPropertyChangedFor(nameof(SelectedColorPreset))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    [NotifyPropertyChangedFor(nameof(LightingPageSummary))]
    private Color selectedColor = Color.FromRgb(255, 180, 0);

    public string HexColor => $"#{SelectedColor.R:X2}{SelectedColor.G:X2}{SelectedColor.B:X2}";
    public IBrush PreviewBrush => new SolidColorBrush(SelectedColor);

    // Editable HEX field. Valid input (RgbColor.TryParse) updates SelectedColor immediately.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHexInputInvalid))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPageCommand))]
    private string hexInput = "#FFB400";

    public bool IsHexInputInvalid => !RgbColor.TryParse(HexInput, out _);

    partial void OnHexInputChanged(string value)
    {
        if (RgbColor.TryParse(value, out RgbColor color))
        {
            isSyncingHexInput = true;
            try
            {
                SelectedColor = Color.FromRgb(color.Red, color.Green, color.Blue);
            }
            finally
            {
                isSyncingHexInput = false;
            }
        }
    }

    // The preset matching the current color, if any. Setting it chooses that preset.
    public ColorPresetOption? SelectedColorPreset
    {
        get => ColorPresets.FirstOrDefault(preset => string.Equals(preset.Hex, HexColor, StringComparison.OrdinalIgnoreCase));
        set
        {
            if (value is not null)
            {
                ChoosePreset(value.Hex);
            }
        }
    }

    partial void OnSelectedColorChanged(Color value)
    {
        if (value.A != byte.MaxValue)
        {
            SelectedColor = Color.FromRgb(value.R, value.G, value.B);
            return;
        }
        if (!isSyncingHexInput)
        {
            HexInput = HexColor;
        }
        UpdateChangeState();
    }

    // ---------------------------------------------------------------- Live preview

    // The low setting remains lit; interpolate the levels in between.
    private double previewBrightness => minimumPreviewOpacity + (1 - minimumPreviewOpacity) *
        (Brightness - CobraLightingSettings.MinimumBrightness) /
        (CobraLightingSettings.MaximumBrightness - CobraLightingSettings.MinimumBrightness);

    public IBrush MousePreviewBrush => SelectedLightingMode?.SupportsColor == true
        ? new SolidColorBrush(SelectedColor, previewBrightness) : PreviewBrush;

    public bool IsPreviewOff => SelectedLightingMode?.Mode is null or CobraLightingMode.Off;
    public CobraLightingMode? PreviewCycleMode => SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.Neon or CobraLightingMode.CycleBreathing or CobraLightingMode.StaticDpi or
            CobraLightingMode.BreathingDpi or CobraLightingMode.Wave or CobraLightingMode.MarqueeMixedColor =>
            SelectedLightingMode.Mode,
        _ => null
    };
    public double PreviewCycleOpacity => PreviewCycleMode is not null &&
        SelectedLightingMode?.SupportsBrightness == true ? previewBrightness : 1;
    public bool IsPreviewDirectionReversed => SelectedLightingDirection?.Value == 0;
    public bool IsPreviewPulsing => SelectedLightingMode?.Mode == CobraLightingMode.Breathing;

    public string LightingSummary => SelectedLightingMode?.Mode switch
    {
        null => localizer["Summary_ChooseMode"],
        CobraLightingMode.Off => localizer["Summary_Off"],
        CobraLightingMode.Static => localizer.Format("Summary_Static", HexColor, Brightness,
            CobraLightingSettings.MaximumBrightness),
        CobraLightingMode.Breathing => localizer.Format("Summary_Breathing", HexColor, Brightness, Speed),
        CobraLightingMode.StaticDpi => localizer.Format("Summary_ModeBrightness", SelectedLightingMode.Name, Brightness),
        CobraLightingMode.Wave => localizer.Format("Summary_ModeSpeed", SelectedLightingMode.Name, Speed),
        _ => localizer.Format("Summary_ModeBrightnessSpeed", SelectedLightingMode.Name, Brightness, Speed)
    };

    // The mouse button region under the pointer or keyboard focus in the preview.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonRegionLabel))]
    [NotifyPropertyChangedFor(nameof(IsButtonRegionHighlighted))]
    private ButtonRegion? hoveredButtonRegion;

    public string ButtonRegionLabel => HoveredButtonRegion is { } region
        ? localizer[$"Region_{region}"]
        : localizer["Region_MappingUnsupported"];
    public bool IsButtonRegionHighlighted => HoveredButtonRegion is not null;

    [RelayCommand]
    private void ButtonRegionSelected(ButtonRegion? region)
    {
        // TODO: Button mapping needs protocol work (see docs/application.md, "Next features").
        // Until assignments can be written, selecting a region only highlights it in the preview.
        HoveredButtonRegion = region;
    }

    // ---------------------------------------------------------------- Device and battery

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(DeviceDescription))]
    [NotifyPropertyChangedFor(nameof(CanEditPerformance))]
    [NotifyPropertyChangedFor(nameof(PerformanceUnavailableText))]
    [NotifyPropertyChangedFor(nameof(SelectedDeviceName))]
    [NotifyPropertyChangedFor(nameof(SelectedDeviceId))]
    [NotifyPropertyChangedFor(nameof(CanSelectActiveProfile))]
    [NotifyPropertyChangedFor(nameof(ProfileSwitchNotice))]
    [NotifyPropertyChangedFor(nameof(ShowProfileSwitchNotice))]
    [NotifyCanExecuteChangedFor(nameof(ApplyProfileSwitchCommand))]
    [NotifyPropertyChangedFor(nameof(SupportsLighting))]
    [NotifyPropertyChangedFor(nameof(PerformancePageSummary))]
    private CobraDeviceInfo? selectedDevice;

    public string SelectedDeviceName =>
        SelectedDevice is { } device ? DeviceDisplay.GetName(device) : localizer["Device_None"];
    public string SelectedDeviceId => SelectedDevice is { } device ? DeviceDisplay.GetId(device) : "";
    public bool SupportsLighting => SelectedDevice?.SupportsCapturedLighting == true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    [NotifyPropertyChangedFor(nameof(BatteryShortText))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    private int? batteryPercentage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    [NotifyPropertyChangedFor(nameof(BatteryShortText))]
    private bool? isMouseAwake;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    [NotifyPropertyChangedFor(nameof(BatteryShortText))]
    private string batteryStatus = "";

    private string asleepSuffix => IsMouseAwake == false ? $" · {localizer["Battery_Asleep"]}" : "";

    public string BatteryDescription =>
        (BatteryPercentage is int percentage ? localizer.Format("Battery_Percent", percentage) : BatteryStatus) +
        asleepSuffix;

    // Compact top-bar text: the percentage when known, otherwise the waiting/stopped/unavailable text.
    public string BatteryShortText =>
        (BatteryPercentage is int percentage ? $"{percentage}%" : BatteryStatus) + asleepSuffix;

    public bool IsBatteryLow => BatteryPercentage is <= 20;

    partial void OnSelectedDeviceChanged(CobraDeviceInfo? value)
    {
        HideSavedToast();
        activeProfileReportVersion++;
        ActiveProfile = null;
        PendingActiveProfile = null;
        OnPropertyChanged(nameof(DeviceSelection));
        OnPropertyChanged(nameof(NeedsSelection));
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(ConnectionText));
        LoadPerformanceSelection();
        batteryLifetime?.Cancel();
        batteryLifetime?.Dispose();
        batteryLifetime = null;
        BatteryPercentage = null;
        IsMouseAwake = null;
        SetBatteryStatus(value is null
            ? () => localizer["Battery_SelectMouse"]
            : () => localizer["Battery_Waiting"]);
        if (value is not null)
        {
            batteryLifetime = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            _ = WatchDeviceAsync(value, batteryLifetime.Token);
        }
        UpdateChangeState();
    }

    private async Task WatchDeviceAsync(CobraDeviceInfo device, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (CobraDeviceStatus update in devices.WatchDeviceAsync(device, cancellationToken))
            {
                // A cancelled reader can finish after a new mouse has been selected.
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                if (update.Battery?.Percentage is int percentage)
                {
                    BatteryPercentage = percentage;
                }
                if (update.Battery?.IsAwake is bool awake)
                {
                    IsMouseAwake = awake;
                }
                if (update.ActiveProfile is int number &&
                    Profiles.FirstOrDefault(profile => profile.Number == number) is { } reported)
                {
                    activeProfileReportVersion++;
                    ActiveProfile = reported;
                }
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                BatteryPercentage = null;
                IsMouseAwake = null;
                ActiveProfile = null;
                SetBatteryStatus(() => localizer["Battery_Stopped"]);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                BatteryPercentage = null;
                IsMouseAwake = null;
                ActiveProfile = null;
                string message = exception.Message;
                SetBatteryStatus(() => localizer.Format("Battery_Unavailable", message));
            }
        }
    }

    public bool CanApply => !IsBusy && SelectedDevice?.SupportsCapturedLighting == true &&
        SelectedLightingMode is not null && SelectedProfile is not null && SelectedLightingDirection is not null;
    public string DeviceDescription => SelectedDevice is not { } device
        ? localizer["Device_NoneSelected"]
        : device.SupportsCapturedLighting
            ? localizer["Device_LightingAvailable"]
            : localizer["Device_NeedsCapture"];

    // ---------------------------------------------------------------- Busy and status

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPageCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyProfileSwitchCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChangeProfileCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChangeDeviceCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshSelectionCommand))]
    [NotifyPropertyChangedFor(nameof(CanChangeSelection))]
    [NotifyPropertyChangedFor(nameof(CanSelectActiveProfile))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(CanAdjustBrightness))]
    [NotifyPropertyChangedFor(nameof(CanAdjustSpeed))]
    [NotifyPropertyChangedFor(nameof(CanAdjustDirection))]
    [NotifyPropertyChangedFor(nameof(CanEditPerformance))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool isBusy;

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    private string status = "";

    [ObservableProperty]
    private bool hasError;

    // ---------------------------------------------------------------- Change tracking

    // True when the lighting editor differs from the last lighting applied to this device and
    // profile (or from the sample defaults before the first Apply).
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyPropertyChangedFor(nameof(ShowsReapplyDpiColor))]
    private bool isLightingDirty;

    // Lighting changes that Apply can send: dirty and the selected connection supports lighting.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyPropertyChangedFor(nameof(PendingChangeCount))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    [NotifyPropertyChangedFor(nameof(LightingPendingCount))]
    [NotifyPropertyChangedFor(nameof(HasLightingPending))]
    [NotifyPropertyChangedFor(nameof(LightingPendingText))]
    private bool hasPendingLighting;

    // Number of reports Apply will send: lighting, DPI stages and polling rate count once each.
    public int PendingChangeCount =>
        (HasPendingLighting ? 1 : 0) + (HasDpiEdits ? 1 : 0) + (HasPendingPollingRate ? 1 : 0);

    public bool HasPendingChanges => PendingChangeCount > 0;

    public string ApplyAllLabel => PendingChangeCount switch
    {
        0 => localizer["ApplyAll_NoChanges"],
        int count => localizer.FormatCount("ApplyAll", count, count, SelectedProfile?.Number.ToString() ?? "")
    };

    private static CobraLightingSettings CreateSampleLighting(int profile) =>
        new(CobraLightingMode.Breathing, sampleColor, profile: profile);

    private CobraLightingSettings? CreateLightingSettings(int profile)
    {
        if (SelectedLightingMode is not { } mode || SelectedLightingDirection is not { } direction)
        {
            return null;
        }

        return new CobraLightingSettings(mode.Mode, new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B),
            Brightness, Speed, profile, direction.Value);
    }

    private CobraLightingSettings GetLightingBaseline(int profile) =>
        appliedLighting.GetValueOrDefault((SelectedDevice?.DevicePath ?? "", profile)) ?? CreateSampleLighting(profile);

    private void UpdateChangeState()
    {
        if (SelectedProfile is { } profile)
        {
            CobraLightingSettings? current = CreateLightingSettings(profile.Number);
            IsLightingDirty = current is null || current != GetLightingBaseline(profile.Number);
        }
        else
        {
            IsLightingDirty = false;
        }

        HasPendingLighting = IsLightingDirty && SelectedDevice?.SupportsCapturedLighting == true &&
            SelectedProfile is not null && SelectedLightingMode is not null && SelectedLightingDirection is not null;
        HasPendingPollingRate = SelectedDevice is { SupportsDpi: true } device && SelectedProfile is { } selected &&
            GetPendingPollingRate(device, selected).HasValue;
        RefreshUnsavedState();
    }

    // ---------------------------------------------------------------- Commands

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }
        IsBusy = true;
        HasError = false;
        SetStatus(() => localizer["Status_Looking"]);
        try
        {
            string? previousPath = SelectedDevice?.DevicePath;
            CobraDiscovery result = await devices.DiscoverAsync(lifetime.Token);
            Devices.Clear();
            foreach (CobraDeviceInfo device in result.Devices)
            {
                Devices.Add(device);
            }
            // Restart the reader even when refreshing the same selected device.
            SelectedDevice = null;
            SelectedDevice = Devices.FirstOrDefault(d => d.DevicePath == previousPath)
                             ?? Devices.FirstOrDefault();
            if (result.Warnings.Count > 0)
            {
                HasError = true;
                string warning = result.Warnings[0];
                SetStatus(() => localizer.Format("Status_InspectWarning", warning));
            }
            else if (SelectedDevice is null)
            {
                SetStatus(() => localizer["Status_NoInterface"]);
            }
            else if (!Devices.Any(d => d.SupportsCapturedLighting))
            {
                SetStatus(() => localizer["Status_Fa60Only"]);
            }
            else
            {
                SetStatus(() => localizer["Status_Detected"]);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            SelectedDevice = null;
            Devices.Clear();
            ShowError("Error_Discovery", exception);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanRefresh() => !IsBusy;

    private int? GetPendingPollingRate(CobraDeviceInfo device, MouseProfileOption profile)
    {
        if (SelectedPollingRate is { } rate &&
            appliedPollingRates.GetValueOrDefault((device.DevicePath, profile.Number)) != rate.RateHz)
        {
            return rate.RateHz;
        }
        return null;
    }

    private bool CanApplyPerformance() => CanEditPerformance && SelectedDevice is { } device &&
        SelectedProfile is { } profile && (HasDpiEdits || GetPendingPollingRate(device, profile).HasValue);

    // Sends only edited DPI stages and/or a changed polling rate.
    [RelayCommand(CanExecute = nameof(CanApplyPerformance))]
    private Task ApplyPerformanceAsync() => SendPerformanceAsync(sendAll: false);

    private bool CanSendAllPerformance() => CanEditPerformance && DpiStages.Count > 0;

    // Force re-send: the full DPI table and the selected polling rate (if one is chosen), even when
    // unchanged, for example after reconnecting the mouse.
    [RelayCommand(CanExecute = nameof(CanSendAllPerformance))]
    private Task SendAllPerformanceAsync() => SendPerformanceAsync(sendAll: true);

    private async Task SendPerformanceAsync(bool sendAll)
    {
        bool allowed = sendAll ? CanSendAllPerformance() : CanApplyPerformance();
        if (!allowed || SelectedDevice is not { } device || SelectedProfile is not { } profile)
        {
            return;
        }

        IReadOnlyList<DpiStageViewModel> stages = DpiStages;
        bool sendDpi = sendAll || HasDpiEdits;
        int[]? dpiValues = sendDpi ? stages.Select(stage => stage.Dpi).ToArray() : null;
        RgbColor[]? stageColors = sendDpi ? stages.Select(stage => stage.WheelColor).ToArray() : null;
        byte enabledStageMask = CobraDpiProtocol.DefaultEnabledStageMask;
        if (sendDpi)
        {
            enabledStageMask = 0;
            foreach (DpiStageViewModel stage in stages)
            {
                if (stage.IsStageEnabled)
                {
                    enabledStageMask |= (byte)(1 << (stage.Number - 1));
                }
            }
        }
        int? rateHz = sendAll ? SelectedPollingRate?.RateHz : GetPendingPollingRate(device, profile);
        Func<string> selection = () => dpiValues is null ? localizer.Format("Perf_Sel_Rate", rateHz) :
            rateHz.HasValue ? localizer.Format("Perf_Sel_Both", rateHz) : localizer["Perf_Sel_Dpi"];
        int reportVersion = activeProfileReportVersion;
        IsBusy = true;
        HasError = false;
        SetStatus(() => localizer.Format("Perf_Sending", selection(), profile.Number));
        try
        {
            await devices.ApplyPerformanceAsync(device, profile.Number, dpiValues, rateHz, lifetime.Token, stageColors,
                enabledStageMask);
            RecordProfileWrite(device, profile.Number, reportVersion);
            if (dpiValues is not null && stageColors is not null)
            {
                for (int index = 0; index < dpiValues.Length; index++)
                {
                    stages[index].MarkApplied(dpiValues[index], stageColors[index],
                        (enabledStageMask & (1 << index)) != 0);
                }
                UpdateDpiEdits();
            }
            if (rateHz.HasValue)
            {
                appliedPollingRates[(device.DevicePath, profile.Number)] = rateHz.Value;
            }
            SetStatus(() => localizer.Format("Perf_Sent", selection(), profile.Number));
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ShowError("Error_Performance", exception);
        }
        finally
        {
            IsBusy = false;
            UpdateChangeState();
        }
    }

    // Sends the complete lighting report, even when unchanged ("Send all lighting").
    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (!CanApply || SelectedDevice is not { } device || SelectedLightingMode is not { } mode ||
            SelectedProfile is not { } profile || SelectedLightingDirection is not { } direction)
        {
            return;
        }
        RgbColor color = new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B);
        CobraLightingSettings settings = new(mode.Mode, color, Brightness, Speed, profile.Number, direction.Value);
        Func<string> selection = () => mode.Mode switch
        {
            CobraLightingMode.Static =>
                localizer.Format("Sel_Static", mode.Name, color, settings.Brightness, settings.Direction),
            CobraLightingMode.Breathing =>
                localizer.Format("Sel_Breathing", mode.Name, color, settings.Brightness, settings.Speed, settings.Direction),
            CobraLightingMode.StaticDpi =>
                localizer.Format("Sel_Brightness", mode.Name, settings.Brightness, GetDpiDirectionName(settings.Direction)),
            CobraLightingMode.BreathingDpi => localizer.Format("Sel_BrightnessSpeed", mode.Name, settings.Brightness,
                settings.Speed, GetDpiDirectionName(settings.Direction)),
            CobraLightingMode.Wave => localizer.Format("Sel_Speed", mode.Name, settings.Speed, settings.Direction),
            _ when mode.SupportsSpeed => localizer.Format("Sel_Animated", mode.Name, settings.Brightness,
                settings.Speed, settings.Direction),
            _ => localizer.Format("Sel_Plain", mode.Name, settings.Direction)
        };
        int reportVersion = activeProfileReportVersion;
        IsBusy = true;
        HasError = false;
        SetStatus(() => localizer.Format("Lighting_Applying", selection(), settings.Profile));
        try
        {
            await devices.ApplyLightingAsync(device, settings, lifetime.Token);
            RecordProfileWrite(device, settings.Profile, reportVersion);
            appliedLighting[(device.DevicePath, settings.Profile)] = settings;
            SetStatus(() => localizer.Format("Lighting_Sent", selection(), settings.Profile));
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ShowError("Error_Lighting", exception);
        }
        finally
        {
            IsBusy = false;
            UpdateChangeState();
        }
    }

    private bool CanApplyAll() => !IsBusy && PendingChangeCount > 0;

    // Primary Apply: sends dirty lighting first, then changed performance settings. Stops at the
    // first failure and reports which part failed.
    [RelayCommand(CanExecute = nameof(CanApplyAll))]
    private async Task ApplyAllAsync()
    {
        if (!CanApplyAll())
        {
            return;
        }

        List<Func<string>> sent = [];
        if (HasPendingLighting)
        {
            await ApplyCommand.ExecuteAsync(null);
            Func<string> lightingStatus = CaptureStatus();
            if (HasError || IsLightingDirty)
            {
                HasError = true;
                SetStatus(() => localizer.Format("ApplyAll_LightingFailed", lightingStatus()));
                return;
            }
            sent.Add(lightingStatus);
        }

        if ((HasDpiEdits || HasPendingPollingRate) && ApplyPerformanceCommand.CanExecute(null))
        {
            await ApplyPerformanceCommand.ExecuteAsync(null);
            Func<string> performanceStatus = CaptureStatus();
            if (HasError || HasDpiEdits || HasPendingPollingRate)
            {
                HasError = true;
                string failureKey = sent.Count > 0 ? "ApplyAll_PerfFailedAfterLighting" : "ApplyAll_PerfFailed";
                SetStatus(() => localizer.Format(failureKey, performanceStatus()));
                return;
            }
            sent.Add(performanceStatus);
        }

        if (sent.Count > 0)
        {
            SetStatus(() => string.Join(" ", sent.Select(part => part())));
        }
    }

    private bool CanReset() => !IsBusy && (IsPerformancePage
        ? HasDpiEdits || HasPendingPollingRate
        : IsLightingPage && IsLightingDirty);

    // Restores the selected page's settings for the current profile to their last applied values (or
    // the sample and factory values before the first Apply). The other page is left alone. Sends nothing.
    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset()
    {
        if (SelectedProfile is not { } profile)
        {
            return;
        }

        string statusKey;
        if (IsPerformancePage)
        {
            foreach (DpiStageViewModel stage in DpiStages)
            {
                stage.Reset();
            }
            if (SelectedDevice is { SupportsDpi: true } device)
            {
                int? appliedRate = appliedPollingRates.TryGetValue((device.DevicePath, profile.Number), out int rate)
                    ? rate
                    : null;
                SelectedPollingRate = PollingRates.FirstOrDefault(option => option.RateHz == appliedRate);
            }
            statusKey = "Status_ResetPerformance";
        }
        else
        {
            LoadLightingSelection(GetLightingBaseline(profile.Number));
            statusKey = "Status_ResetLighting";
        }
        UpdateChangeState();
        HasError = false;
        SetStatus(() => localizer.Format(statusKey, profile.Number));
    }

    [RelayCommand]
    private void ChoosePreset(object? parameter)
    {
        if (RgbColor.TryParse(parameter as string, out RgbColor color))
        {
            SelectedColor = Color.FromRgb(color.Red, color.Green, color.Blue);
        }
    }

    // The context is a resource key such as "Error_Lighting"; the exception message itself is not translated.
    private void ShowError(string contextKey, Exception exception)
    {
        HasError = true;
        string message = exception.Message;
        bool isPermissionError = exception is UnauthorizedAccessException;
        SetStatus(() =>
        {
            string text = localizer.Format("Error_Format", localizer[contextKey], message);
            return isPermissionError ? $"{text} {localizer["Error_PermissionsHint"]}" : text;
        });
    }

    public void Dispose()
    {
        localizer.CultureChanged -= OnCultureChanged;
        lifetime.Cancel();
        batteryLifetime?.Dispose();
    }

    private TaskCompletionSource<UnsavedChangesDecision>? leaveCompletion;
    private int toastVersion;

    public Func<string, Task<UnsavedChangesDecision>>? ConfirmUnsavedChanges { get; set; }

    public bool IsCurrentPageDirty => (IsLightingPage && IsLightingDirty) ||
        (IsPerformancePage && HasPerformancePending);
    public bool HasUnsavedChanges => IsLightingDirty || HasPerformancePending;
    public bool NeedsSelection => SelectedDevice is null || SelectedProfile is null;
    public bool IsConnected => SelectedDevice is not null;
    public string ConnectionText => localizer[IsConnected ? "Connection_Connected" : "Connection_Disconnected"];
    public string UnsavedChangesText => localizer[IsLightingPage ? "Unsaved_Lighting" : "Unsaved_Performance"];
    public string ApplyPageLabel => localizer.Format("Unsaved_Apply", SelectedProfile?.Name ?? "");
    public string LeavePrompt => localizer.Format("Unsaved_Prompt", SelectedProfile?.Name ?? "");
    public string SavedToastText => localizer.Format("Unsaved_Saved", SavedProfileName);

    // The picker keeps the old selection until the leave decision has completed.
    public MouseProfileOption? ProfileSelection
    {
        get => SelectedProfile;
        set => ChangeProfileCommand.Execute(value);
    }

    public CobraDeviceInfo? DeviceSelection
    {
        get => SelectedDevice;
        set => ChangeDeviceCommand.Execute(value);
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPageCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyProfileSwitchCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChangeProfileCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChangeDeviceCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshSelectionCommand))]
    [NotifyPropertyChangedFor(nameof(CanChangeSelection))]
    [NotifyPropertyChangedFor(nameof(CanSelectActiveProfile))]
    private bool isResolvingChanges;

    [ObservableProperty]
    private bool isConfirmationOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SavedToastText))]
    private string savedProfileName = "";

    [ObservableProperty]
    private bool isSavedToastVisible;

    [ObservableProperty]
    private bool isSavedToastShown;

    public bool CanChangeSelection => !IsBusy && !IsResolvingChanges;

    private bool CanApplyPage() => !IsResolvingChanges && IsCurrentPageDirty &&
        (IsLightingPage ? CanApply && !IsHexInputInvalid : CanApplyPerformance());

    [RelayCommand(CanExecute = nameof(CanApplyPage))]
    private async Task ApplyPageAsync()
    {
        if (!CanApplyPage())
        {
            return;
        }
        string profileName = SelectedProfile?.Name ?? "";
        if (IsLightingPage)
        {
            await ApplyCommand.ExecuteAsync(null);
        }
        else
        {
            await ApplyPerformanceCommand.ExecuteAsync(null);
        }
        if (!HasError && !IsCurrentPageDirty)
        {
            _ = ShowSavedToastAsync(profileName);
        }
    }

    private async Task ShowSavedToastAsync(string profileName)
    {
        int version = ++toastVersion;
        SavedProfileName = profileName;
        IsSavedToastVisible = true;
        IsSavedToastShown = true;
        try
        {
            await Task.Delay(1800, lifetime.Token);
            if (version != toastVersion)
            {
                return;
            }
            IsSavedToastShown = false;
            await Task.Delay(200, lifetime.Token);
            if (version == toastVersion)
            {
                IsSavedToastVisible = false;
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
    }

    private void HideSavedToast()
    {
        toastVersion++;
        IsSavedToastShown = false;
        IsSavedToastVisible = false;
    }

    [RelayCommand]
    private void ConfirmLeave(UnsavedChangesDecision decision) => leaveCompletion?.TrySetResult(decision);

    // A single prompt covers both pages. Failed writes leave the original selection and edits intact.
    public async Task<bool> ResolveUnsavedChangesAsync()
    {
        if (IsBusy || IsResolvingChanges)
        {
            return false;
        }
        if (!HasUnsavedChanges)
        {
            return true;
        }
        IsResolvingChanges = true;
        try
        {
            UnsavedChangesDecision decision;
            if (ConfirmUnsavedChanges is not null)
            {
                decision = await ConfirmUnsavedChanges(SelectedProfile?.Name ?? "");
            }
            else
            {
                leaveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
                IsConfirmationOpen = true;
                decision = await leaveCompletion.Task;
                IsConfirmationOpen = false;
            }
            if (decision == UnsavedChangesDecision.Cancel)
            {
                return false;
            }
            if (decision == UnsavedChangesDecision.Apply)
            {
                if ((IsLightingDirty && (!CanApply || IsHexInputInvalid)) ||
                    (HasPerformancePending && !CanApplyPerformance()))
                {
                    HasError = true;
                    SetStatus(() => localizer["Unsaved_CannotApply"]);
                    return false;
                }
                await ApplyAllCommand.ExecuteAsync(null);
                return !HasError && !HasUnsavedChanges;
            }
            AppPage page = SelectedPage;
            SelectedPage = AppPage.Lighting;
            ResetCommand.Execute(null);
            SelectedPage = AppPage.Performance;
            ResetCommand.Execute(null);
            SelectedPage = page;
            return true;
        }
        finally
        {
            IsConfirmationOpen = false;
            leaveCompletion = null;
            IsResolvingChanges = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanChangeSelection))]
    private async Task ChangeProfileAsync(MouseProfileOption? profile)
    {
        if (!CanChangeSelection)
        {
            return;
        }
        if (profile != SelectedProfile && await ResolveUnsavedChangesAsync())
        {
            SelectedProfile = profile;
            RestoreAppliedSelection();
        }
        OnPropertyChanged(nameof(ProfileSelection));
    }

    [RelayCommand(CanExecute = nameof(CanChangeSelection))]
    private async Task ChangeDeviceAsync(CobraDeviceInfo? device)
    {
        if (!CanChangeSelection)
        {
            return;
        }
        if (device != SelectedDevice && await ResolveUnsavedChangesAsync())
        {
            SelectedDevice = device;
            RestoreAppliedSelection();
        }
        OnPropertyChanged(nameof(DeviceSelection));
    }

    [RelayCommand(CanExecute = nameof(CanChangeSelection))]
    private async Task RefreshSelectionAsync()
    {
        if (await ResolveUnsavedChangesAsync())
        {
            await RefreshCommand.ExecuteAsync(null);
            RestoreAppliedSelection();
        }
    }

    private void RestoreAppliedSelection()
    {
        HideSavedToast();
        if (SelectedProfile is { } profile)
        {
            LoadLightingSelection(GetLightingBaseline(profile.Number));
            foreach (DpiStageViewModel stage in DpiStages)
            {
                stage.Reset();
            }
            int? appliedRate = SelectedDevice is { } device &&
                appliedPollingRates.TryGetValue((device.DevicePath, profile.Number), out int rate) ? rate : null;
            SelectedPollingRate = System.Linq.Enumerable.FirstOrDefault(PollingRates, option => option.RateHz == appliedRate);
        }
        UpdateChangeState();
        HasError = false;
    }

    private void RefreshUnsavedState()
    {
        OnPropertyChanged(nameof(IsCurrentPageDirty));
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(UnsavedChangesText));
        if (IsCurrentPageDirty)
        {
            HideSavedToast();
        }
        ApplyPageCommand.NotifyCanExecuteChanged();
    }
}
