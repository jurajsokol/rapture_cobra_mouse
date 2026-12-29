using Avalonia.Controls;
using Nightblade.ViewModels;
using Nightblade.Views;
using Rapture.Ui.Controls;

namespace Nightblade
{
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel viewModel;

        public MainWindow(MainWindowViewModel viewModel, LightingPageView lightingPageView,
            KeyMappingPageView keyMappingPageView, GamingModePageView gamingModePageView)
        {
            InitializeComponent();
            WindowChrome.UseCustomTitleBar(this);
            this.viewModel = viewModel;
            DataContext = viewModel;
            // Each page view brings its own view model; the window only decides which page is visible.
            LightingPageHost.Content = lightingPageView;
            KeyMappingPageHost.Content = keyMappingPageView;
            GamingModePageHost.Content = gamingModePageView;
            Closed += (_, _) => this.viewModel.Dispose();
        }
    }
}
