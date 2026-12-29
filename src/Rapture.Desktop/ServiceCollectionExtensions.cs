using Microsoft.Extensions.DependencyInjection;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Desktop.Views;
using Rapture.Hid;
using Rapture.Ui;

namespace Rapture.Desktop;

// The app's composition root. Everything is a singleton: there is one window, and the pages keep their
// editors and unapplied changes while the user navigates between them.
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRaptureDesktop(this IServiceCollection services)
    {
        // Platform services.
        services.AddSingleton<ICobraDeviceService, HidCobraDeviceService>();
        services.AddSingleton<IAppSettingsStore, JsonAppSettingsStore>();
        // XAML text ({loc:Tr}) uses LocalizationService.Instance, so the view models must share it.
        services.AddSingleton<ILocalizer>(_ => LocalizationService.Instance);
        // Shared UI services (theme switching).
        services.AddRaptureUi();

        // State shared by the window and its pages.
        services.AddSingleton<IDeviceSession, DeviceSession>();
        services.AddSingleton<INavigationService, NavigationService>();

        // Pages.
        services.AddSingleton<LightingPageViewModel>();
        services.AddSingleton<PerformancePageViewModel>();
        services.AddSingleton<ProfilesPageViewModel>();
        services.AddSingleton<MacroLibrary>();
        services.AddSingleton<MacrosPageViewModel>();
        services.AddSingleton<MacrosPageView>();
        services.AddSingleton<ButtonMappingPageViewModel>();
        services.AddSingleton<LightingPageView>();
        services.AddSingleton<PerformancePageView>();
        services.AddSingleton<ProfilesPageView>();
        services.AddSingleton<ButtonMappingPageView>();

        // Window.
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
