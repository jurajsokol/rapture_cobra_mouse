using Microsoft.Extensions.DependencyInjection;
using Rapture.Ui.Services;

namespace Rapture.Ui;

// Registers the shared UI services.
public static class RaptureUiServiceCollectionExtensions
{
    public static IServiceCollection AddRaptureUi(this IServiceCollection services)
    {
        services.AddSingleton<IThemeService, ThemeService>();
        return services;
    }
}
