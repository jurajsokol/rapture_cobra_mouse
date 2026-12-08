using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using System;

namespace Rapture.Desktop
{
    public partial class App : Application
    {
        public IServiceProvider ServiceProvider { get; }
        public App() : base()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddRaptureDesktop();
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
                // Applies the saved language (or the system language) before the view models build their texts.
                ILocalizer localizer = ServiceProvider.GetRequiredService<ILocalizer>();
                localizer.SetLanguage(ServiceProvider.GetRequiredService<IAppSettingsStore>().Load().Language);
                desktop.MainWindow = ServiceProvider.GetRequiredService<MainWindow>();
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
