using Microsoft.Extensions.DependencyInjection;
using Nightblade.Device;
using Nightblade.Services;
using Nightblade.ViewModels;
using Nightblade.Views;
using Rapture.Ui;

namespace Nightblade;

// The app's composition root. Everything is a singleton: there is one window, and the pages keep their
// state while the user navigates between them.
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddNightblade(this IServiceCollection services)
    {
        // Platform services.
        services.AddSingleton<INightbladeDeviceService, NightbladeDeviceService>();
        services.AddSingleton<INightbladeSettingsStore, JsonNightbladeSettingsStore>();
        // Shared UI services (theme switching).
        services.AddRaptureUi();

        // State shared by the window and its pages.
        services.AddSingleton<INavigationService, NavigationService>();

        // Pages.
        services.AddSingleton<LightingPageViewModel>();
        services.AddSingleton<KeyMappingPageViewModel>();
        services.AddSingleton<GamingModePageViewModel>();
        services.AddSingleton<LightingPageView>();
        services.AddSingleton<KeyMappingPageView>();
        services.AddSingleton<GamingModePageView>();

        // Window.
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
