using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Hid;
using System;

namespace Rapture.Desktop
{
    public partial class App : Application
    {
        public IServiceProvider ServiceProvider { get; }
        public App() : base()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<MainWindow>();
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<JsonAppSettingsStore>();
            services.AddTransient<ICobraDeviceService, HidCobraDeviceService>();
            services.AddSingleton(_ => LocalizationService.Instance);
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
                LocalizationService.Instance.SetLanguage(ServiceProvider.GetRequiredService<JsonAppSettingsStore>().Load().Language);
                desktop.MainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}