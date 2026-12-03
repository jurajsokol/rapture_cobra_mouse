using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Hid;

namespace Rapture.Desktop
{
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel viewModel;
        private string? focusedButtonRegion;

        public MainWindow()
            : this(new MainWindowViewModel(new HidCobraDeviceService(), new JsonAppSettingsStore()))
        {
        }

        public MainWindow(MainWindowViewModel viewModel)
        {
            InitializeComponent();
            this.viewModel = viewModel;
            DataContext = viewModel;
            ApplyTheme();
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Opened += async (_, _) => await viewModel.RefreshAsync();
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
        }

        // Switches the app's theme variant. This only changes the UI and never sends anything to the mouse.
        private void ApplyTheme()
        {
            if (Application.Current is { } application)
            {
                application.RequestedThemeVariant = viewModel.IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
            }
        }

        private void OnButtonRegionPointerEntered(object? sender, PointerEventArgs e)
        {
            if (sender is Button { CommandParameter: string region })
            {
                viewModel.HoveredButtonRegion = region;
            }
        }

        private void OnButtonRegionPointerExited(object? sender, PointerEventArgs e)
        {
            viewModel.HoveredButtonRegion = focusedButtonRegion;
        }

        private void OnButtonRegionGotFocus(object? sender, RoutedEventArgs e)
        {
            if (sender is Button { CommandParameter: string region })
            {
                focusedButtonRegion = region;
                viewModel.HoveredButtonRegion = region;
            }
        }

        private void OnButtonRegionLostFocus(object? sender, RoutedEventArgs e)
        {
            focusedButtonRegion = null;
            viewModel.HoveredButtonRegion = null;
        }
    }
}
