using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Ui.Services;

namespace Rapture.Desktop.ViewModels;

// The window shell: title bar (mouse, profile, language and theme pickers, battery), sidebar navigation,
// the floating unsaved-changes bar and the leave confirmation. It coordinates the page view models for
// Apply, Reset and unsaved-changes prompts; the pages own their editors.
public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly ICobraDeviceService devices;
    private readonly IDeviceSession session;
    private readonly INavigationService navigation;
    private readonly IAppSettingsStore settingsStore;
    private readonly ILocalizer localizer;
    private AppSettings appSettings;
    private TaskCompletionSource<UnsavedChangesDecision>? leaveCompletion;
    private int toastVersion;
    private bool isDisposed;

    public MainWindowViewModel(ICobraDeviceService devices, IDeviceSession session,
        LightingPageViewModel lightingPage, PerformancePageViewModel performancePage,
        ProfilesPageViewModel profilesPage, ButtonMappingPageViewModel buttonMappingPage,
        INavigationService navigation, IAppSettingsStore settingsStore, ILocalizer localizer)
    {
        this.devices = devices;
        this.session = session;
        this.navigation = navigation;
        this.settingsStore = settingsStore;
        this.localizer = localizer;
        LightingPage = lightingPage;
        PerformancePage = performancePage;
        ProfilesPage = profilesPage;
        ButtonMappingPage = buttonMappingPage;
        appSettings = settingsStore.Load();

        // The language names are not translated; each language is shown in its own language.
        Languages = Array.AsReadOnly<LanguageOption>(
        [
            new(null, localizer["Language_System"]),
            new(SupportedLanguages.English, "English"),
            new(SupportedLanguages.Czech, "Čeština"),
            new(SupportedLanguages.Slovak, "Slovenčina")
        ]);

        // The initial selections are set on the backing fields on purpose, so no change handlers run and
        // nothing is saved yet.
#pragma warning disable MVVMTK0034
        // The app has already applied the saved language before it creates this view model.
        string? savedLanguage = SupportedLanguages.IsSupported(appSettings.Language) ? appSettings.Language : null;
        selectedLanguage = Languages.Single(language => language.Code == savedLanguage);
        selectedPage = Enum.IsDefined(appSettings.Page) ? appSettings.Page : AppPage.Lighting;
#pragma warning restore MVVMTK0034

        // Loading the theme only changes the UI; it never sends anything to the mouse.
        IsDarkTheme = appSettings.Theme != AppTheme.Light;

        session.PropertyChanged += OnSessionPropertyChanged;
        session.SelectedDeviceChanged += OnSelectedDeviceChanged;
        session.SelectedProfileChanged += OnSelectedProfileChanged;
        lightingPage.PropertyChanged += OnLightingPagePropertyChanged;
        lightingPage.ChangeStateUpdated += OnPageChangeStateUpdated;
        performancePage.ChangeStateUpdated += OnPageChangeStateUpdated;
        buttonMappingPage.PropertyChanged += OnButtonMappingPagePropertyChanged;
        navigation.NavigationRequested += OnNavigationRequested;
        localizer.CultureChanged += OnCultureChanged;
    }

    public IDeviceSession Session => session;

    public LightingPageViewModel LightingPage { get; }

    public PerformancePageViewModel PerformancePage { get; }

    public ProfilesPageViewModel ProfilesPage { get; }

    public ButtonMappingPageViewModel ButtonMappingPage { get; }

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
        SaveSettings(appSettings with { Language = value.Code });
    }

    // The pages subscribed before this view model (they are its constructor arguments), so their options
    // already have their new names when the status texts are rebuilt here.
    private void OnCultureChanged(object? sender, EventArgs e)
    {
        Languages[0].Name = localizer["Language_System"];
        session.RefreshLocalizedText();

        OnPropertyChanged(nameof(ThemeToggleLabel));
        OnPropertyChanged(nameof(SelectedDeviceName));
        OnPropertyChanged(nameof(DeviceDescription));
        OnPropertyChanged(nameof(BatteryDescription));
        OnPropertyChanged(nameof(BatteryShortText));
        OnPropertyChanged(nameof(ApplyAllLabel));
        OnPropertyChanged(nameof(UnsavedChangesText));
        OnPropertyChanged(nameof(ApplyPageLabel));
        OnPropertyChanged(nameof(ApplyButtonText));
        OnPropertyChanged(nameof(LeavePrompt));
        OnPropertyChanged(nameof(SavedToastText));
        OnPropertyChanged(nameof(ConnectionText));
    }

    private void SaveSettings(AppSettings updated)
    {
        if (updated != appSettings)
        {
            appSettings = updated;
            settingsStore.Save(updated);
        }
    }

    // ---------------------------------------------------------------- Theme

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeToggleLabel))]
    private bool isDarkTheme = true;

    public string ThemeToggleLabel =>
        IsDarkTheme ? localizer["Theme_SwitchToLight"] : localizer["Theme_SwitchToDark"];

    partial void OnIsDarkThemeChanged(bool value)
    {
        SaveSettings(appSettings with { Theme = value ? AppTheme.Dark : AppTheme.Light });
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
    [NotifyPropertyChangedFor(nameof(IsButtonMappingPage))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyPropertyChangedFor(nameof(IsMacrosPage))]
    [NotifyPropertyChangedFor(nameof(IsDeviceEditor))]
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

    public bool IsMacrosPage => SelectedPage == AppPage.Macros;
    public bool IsDeviceEditor => !IsMacrosPage && !IsProfilesPage;
    public bool IsLightingPage => SelectedPage == AppPage.Lighting;
    public bool IsPerformancePage => SelectedPage == AppPage.Performance;
    public bool IsProfilesPage => SelectedPage == AppPage.Profiles;
    public bool IsButtonMappingPage => SelectedPage == AppPage.ButtonMapping;

    partial void OnSelectedPageChanged(AppPage value)
    {
        HideSavedToast();
        RefreshUnsavedState();
        SaveSettings(appSettings with { Page = value });
    }

    [RelayCommand]
    private void ShowPage(AppPage page) => SelectedPage = page;

    private void OnNavigationRequested(object? sender, AppPage page)
    {
        SelectedPage = page;
    }

    // ---------------------------------------------------------------- Device, profile and battery

    public string SelectedDeviceName =>
        session.SelectedDevice is { } device ? DeviceDisplay.GetName(device) : localizer["Device_None"];
    public string SelectedDeviceId => session.SelectedDevice is { } device ? DeviceDisplay.GetId(device) : "";
    public bool SupportsLighting => session.SelectedDevice?.SupportsCapturedLighting == true;
    public string DeviceDescription => session.SelectedDevice is not { } device
        ? localizer["Device_NoneSelected"]
        : device.SupportsCapturedLighting
            ? localizer["Device_LightingAvailable"]
            : localizer["Device_NeedsCapture"];
    public bool IsConnected => session.SelectedDevice is not null;
    public string ConnectionText => localizer[IsConnected ? "Connection_Connected" : "Connection_Disconnected"];

    // The pickers keep the old selection until the leave decision has completed.
    public MouseProfileOption? ProfileSelection
    {
        get => session.SelectedProfile;
        set => ChangeProfileCommand.Execute(value);
    }

    public CobraDeviceInfo? DeviceSelection
    {
        get => session.SelectedDevice;
        set => ChangeDeviceCommand.Execute(value);
    }

    private string asleepSuffix => session.IsMouseAwake == false ? $" · {localizer["Battery_Asleep"]}" : "";

    public string BatteryDescription =>
        (session.BatteryPercentage is int percentage
            ? localizer.Format("Battery_Percent", percentage)
            : session.BatteryStatus) + asleepSuffix;

    // Compact top-bar text: the percentage when known, otherwise the waiting/stopped/unavailable text.
    public string BatteryShortText =>
        (session.BatteryPercentage is int percentage ? $"{percentage}%" : session.BatteryStatus) + asleepSuffix;

    public bool IsBatteryLow => session.BatteryPercentage is <= 20;

    public bool IsIdle => !session.IsBusy;

    private void OnSelectedDeviceChanged(object? sender, EventArgs e)
    {
        HideSavedToast();
        OnPropertyChanged(nameof(DeviceSelection));
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(ConnectionText));
        OnPropertyChanged(nameof(DeviceDescription));
        OnPropertyChanged(nameof(SelectedDeviceName));
        OnPropertyChanged(nameof(SelectedDeviceId));
        OnPropertyChanged(nameof(SupportsLighting));
    }

    private void OnSelectedProfileChanged(object? sender, EventArgs e)
    {
        HideSavedToast();
        OnPropertyChanged(nameof(ProfileSelection));
        OnPropertyChanged(nameof(ApplyPageLabel));
        OnPropertyChanged(nameof(LeavePrompt));
        OnPropertyChanged(nameof(ApplyAllLabel));
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(IDeviceSession.BatteryPercentage):
                OnPropertyChanged(nameof(BatteryDescription));
                OnPropertyChanged(nameof(BatteryShortText));
                OnPropertyChanged(nameof(IsBatteryLow));
                break;
            case nameof(IDeviceSession.IsMouseAwake):
            case nameof(IDeviceSession.BatteryStatus):
                OnPropertyChanged(nameof(BatteryDescription));
                OnPropertyChanged(nameof(BatteryShortText));
                break;
            case nameof(IDeviceSession.IsBusy):
                OnPropertyChanged(nameof(IsIdle));
                ApplyAllCommand.NotifyCanExecuteChanged();
                ResetCommand.NotifyCanExecuteChanged();
                RefreshCommand.NotifyCanExecuteChanged();
                NotifySelectionCommandsChanged();
                break;
            case nameof(IDeviceSession.IsResolvingChanges):
                NotifySelectionCommandsChanged();
                break;
        }
    }

    private void NotifySelectionCommandsChanged()
    {
        ApplyPageCommand.NotifyCanExecuteChanged();
        ChangeProfileCommand.NotifyCanExecuteChanged();
        ChangeDeviceCommand.NotifyCanExecuteChanged();
        RefreshSelectionCommand.NotifyCanExecuteChanged();
    }

    // ---------------------------------------------------------------- Change tracking

    // Number of settings reports Apply will send, excluding preparation reports.
    public int PendingChangeCount => LightingPage.LightingPendingCount + PerformancePage.PerformancePendingCount +
        (ButtonMappingPage.HasPendingChanges ? 1 : 0);

    public bool HasPendingChanges => PendingChangeCount > 0;

    public string ApplyAllLabel => PendingChangeCount switch
    {
        0 => localizer["ApplyAll_NoChanges"],
        int count => localizer.FormatCount("ApplyAll", count, count, session.SelectedProfile?.Number.ToString() ?? "")
    };

    public bool IsCurrentPageDirty => SelectedPage switch
    {
        AppPage.Lighting => LightingPage.IsLightingDirty,
        AppPage.Performance => PerformancePage.HasPerformancePending,
        AppPage.ButtonMapping => ButtonMappingPage.HasPendingChanges,
        _ => false
    };

    public bool HasUnsavedChanges => LightingPage.IsLightingDirty || PerformancePage.HasPerformancePending ||
        ButtonMappingPage.HasPendingChanges;
    public string UnsavedChangesText => localizer[SelectedPage switch
    {
        AppPage.Lighting => "Unsaved_Lighting",
        AppPage.ButtonMapping => "ButtonMapping_Unsaved",
        _ => "Unsaved_Performance"
    }];
    public string ApplyPageLabel => localizer.Format("Unsaved_Apply", session.SelectedProfile?.Name ?? "");
    public string ApplyButtonText => localizer[IsButtonMappingPage && ButtonMappingPage.HasPendingMacroUpload
        ? "Macro_Send" : "Apply_Changes"];
    public string LeavePrompt => localizer.Format("Unsaved_Prompt", session.SelectedProfile?.Name ?? "");
    public string SavedToastText => localizer.Format(MacroSent ? "Macro_Toast" : "Unsaved_Saved", SavedProfileName);

    private void OnPageChangeStateUpdated(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(PendingChangeCount));
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(ApplyAllLabel));
        ApplyAllCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
        RefreshUnsavedState();
    }

    private void OnLightingPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LightingPageViewModel.IsHexInputInvalid))
        {
            ApplyPageCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnButtonMappingPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ButtonMappingPageViewModel.HasPendingChanges)
            or nameof(ButtonMappingPageViewModel.HasPendingMacroUpload)
            or nameof(ButtonMappingPageViewModel.OverwriteConfirmed))
        {
            OnPageChangeStateUpdated(sender, e);
        }
    }

    private void RefreshUnsavedState()
    {
        OnPropertyChanged(nameof(IsCurrentPageDirty));
        OnPropertyChanged(nameof(ApplyButtonText));
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(UnsavedChangesText));
        if (IsCurrentPageDirty)
        {
            HideSavedToast();
        }
        ApplyPageCommand.NotifyCanExecuteChanged();
    }

    // ---------------------------------------------------------------- Commands

    private bool CanRefresh() => !session.IsBusy;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public async Task RefreshAsync()
    {
        if (session.IsBusy)
        {
            return;
        }
        session.IsBusy = true;
        session.HasError = false;
        session.SetStatus(() => localizer["Status_Looking"]);
        try
        {
            string? previousPath = session.SelectedDevice?.DevicePath;
            CobraDiscovery result = await devices.DiscoverAsync(session.Lifetime);
            session.Devices.Clear();
            foreach (CobraDeviceInfo device in result.Devices)
            {
                session.Devices.Add(device);
            }
            // Restart the reader even when refreshing the same selected device.
            session.SelectedDevice = null;
            session.SelectedDevice = session.Devices.FirstOrDefault(d => d.DevicePath == previousPath)
                                     ?? session.Devices.FirstOrDefault();
            if (result.Warnings.Count > 0)
            {
                session.HasError = true;
                string warning = result.Warnings[0];
                session.SetStatus(() => localizer.Format("Status_InspectWarning", warning));
            }
            else if (session.SelectedDevice is null)
            {
                session.SetStatus(() => localizer["Status_NoInterface"]);
            }
            else if (!session.Devices.Any(d => d.SupportsCapturedLighting))
            {
                session.SetStatus(() => localizer["Status_Fa60Only"]);
            }
            else
            {
                session.SetStatus(() => localizer["Status_Detected"]);
            }
        }
        catch (OperationCanceledException) when (session.Lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            session.SelectedDevice = null;
            session.Devices.Clear();
            session.ShowError("Error_Discovery", exception);
        }
        finally
        {
            session.IsBusy = false;
        }
    }

    private bool CanApplyAll() => !session.IsBusy && PendingChangeCount > 0 &&
        (!ButtonMappingPage.HasPendingMacroUpload || ButtonMappingPage.CanApply());

    // Primary Apply: sends dirty lighting, performance settings and button mappings in that order. Stops at the
    // first failure and reports which part failed.
    [RelayCommand(CanExecute = nameof(CanApplyAll))]
    private async Task ApplyAllAsync()
    {
        if (!CanApplyAll())
        {
            return;
        }

        List<Func<string>> sent = [];
        if (LightingPage.HasPendingLighting)
        {
            await LightingPage.ApplyCommand.ExecuteAsync(null);
            Func<string> lightingStatus = session.CaptureStatus();
            if (session.HasError || LightingPage.IsLightingDirty)
            {
                session.HasError = true;
                session.SetStatus(() => localizer.Format("ApplyAll_LightingFailed", lightingStatus()));
                return;
            }
            sent.Add(lightingStatus);
        }

        if ((PerformancePage.HasDpiEdits || PerformancePage.HasPendingPollingRate) &&
            PerformancePage.ApplyPerformanceCommand.CanExecute(null))
        {
            await PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);
            Func<string> performanceStatus = session.CaptureStatus();
            if (session.HasError || PerformancePage.HasDpiEdits || PerformancePage.HasPendingPollingRate)
            {
                session.HasError = true;
                string failureKey = sent.Count > 0 ? "ApplyAll_PerfFailedAfterLighting" : "ApplyAll_PerfFailed";
                session.SetStatus(() => localizer.Format(failureKey, performanceStatus()));
                return;
            }
            sent.Add(performanceStatus);
        }

        if (ButtonMappingPage.HasPendingChanges)
        {
            await ButtonMappingPage.ApplyCommand.ExecuteAsync(null);
            Func<string> mappingStatus = session.CaptureStatus();
            if (session.HasError || ButtonMappingPage.HasPendingChanges)
            {
                session.HasError = true;
                session.SetStatus(() => localizer.Format("ButtonMapping_ApplyAllFailed", mappingStatus()));
                return;
            }
            sent.Add(mappingStatus);
        }

        if (sent.Count > 0)
        {
            session.SetStatus(() => string.Join(" ", sent.Select(part => part())));
        }
    }

    private bool CanReset() => !session.IsBusy && IsCurrentPageDirty;

    // Restores the selected page's settings for the current profile to their last applied values (or
    // the sample and factory values before the first Apply). The other page is left alone. Sends nothing.
    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset()
    {
        if (CanReset())
        {
            ResetPage(SelectedPage);
        }
    }

    private void ResetPage(AppPage page)
    {
        if (session.SelectedProfile is not { } profile)
        {
            return;
        }

        string statusKey;
        if (page == AppPage.Performance)
        {
            PerformancePage.ResetToApplied();
            statusKey = "Status_ResetPerformance";
        }
        else if (page == AppPage.ButtonMapping)
        {
            ButtonMappingPage.ResetToApplied();
            statusKey = "ButtonMapping_Reset";
        }
        else
        {
            LightingPage.RestoreAppliedSelection();
            statusKey = "Status_ResetLighting";
        }
        session.HasError = false;
        session.SetStatus(() => localizer.Format(statusKey, profile.Number));
    }

    // ---------------------------------------------------------------- Unsaved changes

    public Func<string, Task<UnsavedChangesDecision>>? ConfirmUnsavedChanges { get; set; }

    [ObservableProperty]
    private bool isConfirmationOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SavedToastText))]
    private string savedProfileName = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SavedToastText))]
    private bool macroSent;

    [ObservableProperty]
    private bool isSavedToastVisible;

    [ObservableProperty]
    private bool isSavedToastShown;

    private bool CanApplyPage() => !session.IsResolvingChanges && IsCurrentPageDirty && (SelectedPage switch
    {
        AppPage.Lighting => LightingPage.CanApply && !LightingPage.IsHexInputInvalid,
        AppPage.Performance => PerformancePage.CanApplyPerformance(),
        AppPage.ButtonMapping => ButtonMappingPage.CanApply(),
        _ => false
    });

    [RelayCommand(CanExecute = nameof(CanApplyPage))]
    private async Task ApplyPageAsync()
    {
        if (!CanApplyPage())
        {
            return;
        }
        string profileName = session.SelectedProfile?.Name ?? "";
        bool sendingMacro = IsButtonMappingPage && ButtonMappingPage.HasPendingMacroUpload;
        if (IsLightingPage)
        {
            await LightingPage.ApplyCommand.ExecuteAsync(null);
        }
        else if (IsButtonMappingPage)
        {
            await ButtonMappingPage.ApplyCommand.ExecuteAsync(null);
        }
        else
        {
            await PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);
        }
        if (!session.HasError && !IsCurrentPageDirty)
        {
            MacroSent = sendingMacro;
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
            await Task.Delay(1800, session.Lifetime);
            if (version != toastVersion)
            {
                return;
            }
            IsSavedToastShown = false;
            await Task.Delay(200, session.Lifetime);
            if (version == toastVersion)
            {
                IsSavedToastVisible = false;
            }
        }
        catch (OperationCanceledException) when (session.Lifetime.IsCancellationRequested)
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

    // A single prompt covers all pending device settings. Failed writes keep the current selection.
    public async Task<bool> ResolveUnsavedChangesAsync()
    {
        if (session.IsBusy || session.IsResolvingChanges)
        {
            return false;
        }
        if (!HasUnsavedChanges)
        {
            return true;
        }
        session.IsResolvingChanges = true;
        try
        {
            UnsavedChangesDecision decision;
            if (ConfirmUnsavedChanges is not null)
            {
                decision = await ConfirmUnsavedChanges(session.SelectedProfile?.Name ?? "");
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
                if ((LightingPage.IsLightingDirty && (!LightingPage.CanApply || LightingPage.IsHexInputInvalid)) ||
                    (PerformancePage.HasPerformancePending && !PerformancePage.CanApplyPerformance()) ||
                    (ButtonMappingPage.HasPendingChanges && !ButtonMappingPage.CanApply()))
                {
                    session.HasError = true;
                    session.SetStatus(() => localizer["Unsaved_CannotApply"]);
                    return false;
                }
                await ApplyAllCommand.ExecuteAsync(null);
                return !session.HasError && !HasUnsavedChanges;
            }
            ResetPage(AppPage.Lighting);
            ResetPage(AppPage.Performance);
            if (ButtonMappingPage.HasPendingChanges)
            {
                ResetPage(AppPage.ButtonMapping);
            }
            return true;
        }
        finally
        {
            IsConfirmationOpen = false;
            leaveCompletion = null;
            session.IsResolvingChanges = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanChangeSelection))]
    private async Task ChangeProfileAsync(MouseProfileOption? profile)
    {
        if (!CanChangeSelection())
        {
            return;
        }
        if (profile != session.SelectedProfile && await ResolveUnsavedChangesAsync())
        {
            session.SelectedProfile = profile;
            RestoreAppliedSelection();
        }
        OnPropertyChanged(nameof(ProfileSelection));
    }

    [RelayCommand(CanExecute = nameof(CanChangeSelection))]
    private async Task ChangeDeviceAsync(CobraDeviceInfo? device)
    {
        if (!CanChangeSelection())
        {
            return;
        }
        if (device != session.SelectedDevice && await ResolveUnsavedChangesAsync())
        {
            session.SelectedDevice = device;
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

    private bool CanChangeSelection() => session.CanChangeSelection;

    private void RestoreAppliedSelection()
    {
        HideSavedToast();
        LightingPage.RestoreAppliedSelection();
        PerformancePage.RestoreAppliedSelection();
        session.HasError = false;
    }

    // Ends the session with the window: stops device calls in flight and detaches the pages.
    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }
        isDisposed = true;
        session.PropertyChanged -= OnSessionPropertyChanged;
        session.SelectedDeviceChanged -= OnSelectedDeviceChanged;
        session.SelectedProfileChanged -= OnSelectedProfileChanged;
        LightingPage.PropertyChanged -= OnLightingPagePropertyChanged;
        LightingPage.ChangeStateUpdated -= OnPageChangeStateUpdated;
        PerformancePage.ChangeStateUpdated -= OnPageChangeStateUpdated;
        ButtonMappingPage.PropertyChanged -= OnButtonMappingPagePropertyChanged;
        navigation.NavigationRequested -= OnNavigationRequested;
        localizer.CultureChanged -= OnCultureChanged;
        LightingPage.Dispose();
        PerformancePage.Dispose();
        ProfilesPage.Dispose();
        ButtonMappingPage.Dispose();
        session.Dispose();
    }
}
