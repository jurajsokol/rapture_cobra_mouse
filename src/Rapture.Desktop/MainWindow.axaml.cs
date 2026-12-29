using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Rapture.Desktop.ViewModels;
using Rapture.Desktop.Views;
using Rapture.Ui.Controls;
using Rapture.Ui.Services;
using System.ComponentModel;

namespace Rapture.Desktop
{
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel viewModel;
        private readonly IThemeService themeService;
        private bool canClose;

        public MainWindow(MainWindowViewModel viewModel, IThemeService themeService, LightingPageView lightingPageView,
            PerformancePageView performancePageView, ProfilesPageView profilesPageView,
            ButtonMappingPageView buttonMappingPageView, MacrosPageView macrosPageView)
        {
            InitializeComponent();
            WindowChrome.UseCustomTitleBar(this);
            this.viewModel = viewModel;
            this.themeService = themeService;
            DataContext = viewModel;
            // Each page view brings its own view model; the window only decides which page is visible.
            LightingPageHost.Content = lightingPageView;
            PerformancePageHost.Content = performancePageView;
            ProfilesPageHost.Content = profilesPageView;
            MacrosPageHost.Content = macrosPageView;
            ButtonMappingPageHost.Content = buttonMappingPageView;
            Deactivated += (_, _) => macrosPageView.StopRecording();
            MacrosPageHost.PropertyChanged += (_, change) =>
            {
                if (change.Property == IsVisibleProperty && !MacrosPageHost.IsVisible)
                {
                    macrosPageView.StopRecording();
                }
            };
            ApplyTheme();
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            // Tunnel so Escape reaches the handler before a focused control can mark it handled.
            AddHandler(KeyDownEvent, OnConfirmationKeyDown, RoutingStrategies.Tunnel);
            Opened += async (_, _) => await viewModel.RefreshAsync();
            Closing += OnWindowClosing;
            Closed += (_, _) =>
            {
                viewModel.PropertyChanged -= OnViewModelPropertyChanged;
                viewModel.Dispose();
            };
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainWindowViewModel.IsDarkTheme))
            {
                ApplyTheme();
            }
            if (e.PropertyName == nameof(MainWindowViewModel.IsConfirmationOpen) && viewModel.IsConfirmationOpen)
            {
                CancelLeaveButton.Focus();
            }
        }

        private async void OnWindowClosing(object? sender, WindowClosingEventArgs e)
        {
            if (canClose || (!viewModel.HasUnsavedChanges && !viewModel.Session.IsBusy))
            {
                return;
            }
            e.Cancel = true;
            if (await viewModel.ResolveUnsavedChangesAsync())
            {
                canClose = true;
                Avalonia.Threading.Dispatcher.UIThread.Post(Close);
            }
        }

        // Switches the app's theme variant. This only changes the UI and never sends anything to the mouse.
        private void ApplyTheme()
        {
            themeService.ApplyTheme(viewModel.IsDarkTheme ? AppTheme.Dark : AppTheme.Light);
        }

        // Escape cancels the unsaved-changes prompt.
        private void OnConfirmationKeyDown(object? sender, KeyEventArgs e)
        {
            if (viewModel.IsConfirmationOpen && e.Key == Key.Escape)
            {
                viewModel.ConfirmLeaveCommand.Execute(UnsavedChangesDecision.Cancel);
                e.Handled = true;
            }
        }
    }
}
