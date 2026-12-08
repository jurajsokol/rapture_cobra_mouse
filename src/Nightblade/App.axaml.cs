using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Nightblade.Device;
using System;

namespace Nightblade
{
    public partial class App : Application
    {
        public IServiceProvider ServiceProvider { get; }

        public App() : base()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<INightbladeDeviceService, NightbladeDeviceService>();
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton(provider => new MainWindow
            {
                DataContext = provider.GetRequiredService<MainWindowViewModel>()
            });
            ServiceProvider = services.BuildServiceProvider();
        }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
