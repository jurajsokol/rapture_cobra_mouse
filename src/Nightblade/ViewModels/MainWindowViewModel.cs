using System;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nightblade.Services;
using Rapture.Ui.Services;

namespace Nightblade.ViewModels;

// The window shell: title bar (theme toggle, device status), tab navigation and the pages.
public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly INavigationService navigation;
    private readonly INightbladeSettingsStore settingsStore;
    private readonly IThemeService themeService;
    private NightbladeSettings settings;
    private bool isDisposed;

    public MainWindowViewModel(LightingPageViewModel lightingPage, KeyMappingPageViewModel keyMappingPage,
        INavigationService navigation, INightbladeSettingsStore settingsStore, IThemeService themeService)
    {
        this.navigation = navigation;
        this.settingsStore = settingsStore;
        this.themeService = themeService;
        LightingPage = lightingPage;
        KeyMappingPage = keyMappingPage;
        settings = settingsStore.Load();

        // Set on the backing field on purpose, so loading the saved theme does not save it again.
#pragma warning disable MVVMTK0034
        isDarkTheme = settings.Theme != AppTheme.Light;
#pragma warning restore MVVMTK0034
        ApplyTheme();

        lightingPage.PropertyChanged += OnLightingPagePropertyChanged;
        navigation.NavigationRequested += OnNavigationRequested;
    }

    public LightingPageViewModel LightingPage { get; }

    public KeyMappingPageViewModel KeyMappingPage { get; }

    // ---------------------------------------------------------------- Theme

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeToggleLabel))]
    private bool isDarkTheme = true;

    public string ThemeToggleLabel => IsDarkTheme ? "Switch to light theme" : "Switch to dark theme";

    partial void OnIsDarkThemeChanged(bool value)
    {
        ApplyTheme();
        SaveSettings(settings with { Theme = value ? AppTheme.Dark : AppTheme.Light });
    }

    // Changes only the app theme. Sends nothing to the keyboard.
    [RelayCommand]
    private void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
    }

    private void ApplyTheme()
    {
        themeService.ApplyTheme(IsDarkTheme ? AppTheme.Dark : AppTheme.Light);
    }

    private void SaveSettings(NightbladeSettings updated)
    {
        if (updated != settings)
        {
            settings = updated;
            settingsStore.Save(updated);
        }
    }

    // ---------------------------------------------------------------- Pages

    // The tab page shown in the main area. Switching pages only changes the UI; it sends nothing.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPageIndex))]
    [NotifyPropertyChangedFor(nameof(IsLightingPage))]
    [NotifyPropertyChangedFor(nameof(IsKeyMappingPage))]
    [NotifyPropertyChangedFor(nameof(IsGamingModePage))]
    private AppPage selectedPage;

    // Indexes that are not pages are ignored.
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

    public bool IsGamingModePage => SelectedPage == AppPage.GamingMode;

    public bool IsKeyMappingPage => SelectedPage == AppPage.KeyMapping;

    [RelayCommand]
    private void ShowPage(AppPage page)
    {
        SelectedPage = page;
    }

    private void OnNavigationRequested(object? sender, AppPage page)
    {
        SelectedPage = page;
    }

    // ---------------------------------------------------------------- Device status

    // The keyboard has no connection monitor; the status follows the last "Read device info" result.
    public bool IsDeviceVerified => LightingPage.HasDeviceInfo;

    public string ConnectionText => IsDeviceVerified
        ? "GK600 found and verified"
        : "Keyboard not verified yet. Use Read device info on the Lighting page.";

    private void OnLightingPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LightingPageViewModel.HasDeviceInfo))
        {
            OnPropertyChanged(nameof(IsDeviceVerified));
            OnPropertyChanged(nameof(ConnectionText));
        }
    }

    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }

        isDisposed = true;
        LightingPage.PropertyChanged -= OnLightingPagePropertyChanged;
        navigation.NavigationRequested -= OnNavigationRequested;
    }
}
