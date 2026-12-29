using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Rapture.Desktop;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Desktop.Views;
using Rapture.Ui.Services;

namespace Rapture.Tests;

// The app's composition root (ServiceCollectionExtensions.AddRaptureDesktop). The views themselves need a
// running Avalonia app, so these tests check their registrations and constructors without creating them.
public class DependencyInjectionTests
{
    private static readonly (Type View, Type ViewModel)[] pages =
    [
        (typeof(LightingPageView), typeof(LightingPageViewModel)),
        (typeof(PerformancePageView), typeof(PerformancePageViewModel)),
        (typeof(ProfilesPageView), typeof(ProfilesPageViewModel)),
        (typeof(MacrosPageView), typeof(MacrosPageViewModel)),
        (typeof(ButtonMappingPageView), typeof(ButtonMappingPageViewModel))
    ];

    [Test]
    public void EveryRegistrationCanBeConstructed()
    {
        IServiceCollection services = MainWindowViewModelFactory.CreateServices(new StubCobraDeviceService());

        // ValidateOnBuild checks that every registered service, the window and views included, has a
        // constructor whose dependencies are all registered.
        Assert.DoesNotThrow(() =>
        {
            using ServiceProvider provider = services.BuildServiceProvider(
                new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        });
    }

    [Test]
    public void WindowAndPagesAreSingletons()
    {
        ServiceCollection services = new();
        services.AddRaptureDesktop();

        Type[] expected =
        [
            typeof(MainWindow), typeof(MainWindowViewModel), typeof(IDeviceSession), typeof(INavigationService),
            .. pages.Select(page => page.View), .. pages.Select(page => page.ViewModel)
        ];
        foreach (Type type in expected)
        {
            ServiceDescriptor? descriptor = services.LastOrDefault(service => service.ServiceType == type);
            Assert.That(descriptor, Is.Not.Null, $"{type.Name} is not registered.");
            Assert.That(descriptor!.Lifetime, Is.EqualTo(ServiceLifetime.Singleton), type.Name);
        }
    }

    [Test]
    public void MainWindowViewModelComposesThePageViewModelsFromTheContainer()
    {
        using ServiceProvider provider = MainWindowViewModelFactory.CreateServices(new StubCobraDeviceService())
            .BuildServiceProvider();

        MainWindowViewModel viewModel = provider.GetRequiredService<MainWindowViewModel>();

        Assert.That(viewModel.LightingPage, Is.SameAs(provider.GetRequiredService<LightingPageViewModel>()));
        Assert.That(viewModel.PerformancePage, Is.SameAs(provider.GetRequiredService<PerformancePageViewModel>()));
        Assert.That(viewModel.ProfilesPage, Is.SameAs(provider.GetRequiredService<ProfilesPageViewModel>()));
        Assert.That(viewModel.ButtonMappingPage, Is.SameAs(provider.GetRequiredService<ButtonMappingPageViewModel>()));
        Assert.That(viewModel.Session, Is.SameAs(provider.GetRequiredService<IDeviceSession>()));
        Assert.That(viewModel.LightingPage.Session, Is.SameAs(viewModel.Session));
        Assert.That(viewModel.PerformancePage.Session, Is.SameAs(viewModel.Session));
        Assert.That(viewModel.ProfilesPage.Session, Is.SameAs(viewModel.Session));
    }

    [Test]
    public void EachPageViewTakesItsViewModelFromTheContainer()
    {
        foreach ((Type view, Type viewModel) in pages)
        {
            ConstructorInfo[] constructors = view.GetConstructors();
            // The container uses the constructor with the most parameters it can satisfy.
            ConstructorInfo injected = constructors.OrderByDescending(ctor => ctor.GetParameters().Length).First();
            Assert.That(injected.GetParameters().Select(parameter => parameter.ParameterType),
                Is.EqualTo(new[] { viewModel }), view.Name);
        }

        ConstructorInfo window = typeof(MainWindow).GetConstructors().Single();
        Assert.That(window.GetParameters().Select(parameter => parameter.ParameterType), Is.EqualTo(new[]
        {
            typeof(MainWindowViewModel), typeof(IThemeService), typeof(LightingPageView), typeof(PerformancePageView),
            typeof(ProfilesPageView), typeof(ButtonMappingPageView), typeof(MacrosPageView)
        }));
    }

    [Test]
    public void LightingPageCanOpenThePerformancePageThroughNavigation()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.SelectedPage = AppPage.Lighting;

        viewModel.LightingPage.OpenPerformanceCommand.Execute(null);

        Assert.That(viewModel.SelectedPage, Is.EqualTo(AppPage.Performance));
        Assert.That(viewModel.IsPerformancePage, Is.True);
    }
}
