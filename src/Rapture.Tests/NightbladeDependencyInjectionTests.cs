using Microsoft.Extensions.DependencyInjection;
using Nightblade;
using Nightblade.Services;
using Nightblade.ViewModels;
using Nightblade.Views;
using NUnit.Framework;
using Rapture.Ui.Services;

namespace Rapture.Tests;

// The keyboard app's composition root (Nightblade ServiceCollectionExtensions.AddNightblade). The views need a
// running Avalonia app, so this only checks the registrations and constructors without creating them.
public class NightbladeDependencyInjectionTests
{
    [Test]
    public void EveryRegistrationCanBeConstructed()
    {
        ServiceCollection services = new();
        services.AddNightblade();

        Assert.DoesNotThrow(() =>
        {
            using ServiceProvider provider = services.BuildServiceProvider(
                new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        });
    }

    [Test]
    public void WindowPagesAndSharedServicesAreSingletons()
    {
        ServiceCollection services = new();
        services.AddNightblade();

        Type[] expected =
        [
            typeof(MainWindow), typeof(MainWindowViewModel), typeof(INavigationService), typeof(IThemeService),
            typeof(INightbladeSettingsStore), typeof(LightingPageViewModel), typeof(KeyMappingPageViewModel), typeof(GamingModePageViewModel),
            typeof(LightingPageView), typeof(KeyMappingPageView), typeof(GamingModePageView)
        ];
        foreach (Type type in expected)
        {
            ServiceDescriptor? descriptor = services.LastOrDefault(service => service.ServiceType == type);
            Assert.That(descriptor, Is.Not.Null, $"{type.Name} is not registered.");
            Assert.That(descriptor!.Lifetime, Is.EqualTo(ServiceLifetime.Singleton), type.Name);
        }
    }
}
