using Microsoft.Extensions.DependencyInjection;
using Rapture.Core;
using Rapture.Desktop;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

// Builds the main window view model and its pages through the app's real composition, with the mouse,
// the settings store and the localizer replaced. Without a localizer the texts are in English, whatever the
// system language is; without a store nothing is written to disk.
internal static class MainWindowViewModelFactory
{
    public static MainWindowViewModel Create(ICobraDeviceService devices, IAppSettingsStore? settingsStore = null,
        ILocalizer? localizer = null)
    {
        ServiceProvider provider = CreateServices(devices, settingsStore, localizer).BuildServiceProvider();
        return provider.GetRequiredService<MainWindowViewModel>();
    }

    public static IServiceCollection CreateServices(ICobraDeviceService devices,
        IAppSettingsStore? settingsStore = null, ILocalizer? localizer = null)
    {
        ServiceCollection services = new();
        services.AddRaptureDesktop();
        // The last registration of a service wins.
        services.AddSingleton<ICobraDeviceService>(devices);
        services.AddSingleton<IAppSettingsStore>(settingsStore ?? new InMemoryAppSettingsStore());
        services.AddSingleton<ILocalizer>(localizer ?? new LocalizationService());
        return services;
    }
}
