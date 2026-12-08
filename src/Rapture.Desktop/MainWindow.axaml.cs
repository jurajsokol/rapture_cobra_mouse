using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Rapture.Desktop.ViewModels;
using Rapture.Desktop.Views;
using System;
using System.ComponentModel;

namespace Rapture.Desktop
{
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel viewModel;
        private bool canClose;

        public MainWindow(MainWindowViewModel viewModel, LightingPageView lightingPageView,
            PerformancePageView performancePageView, ProfilesPageView profilesPageView)
        {
            InitializeComponent();
            if (OperatingSystem.IsWindows())
            {
                WindowDecorations = WindowDecorations.BorderOnly;
                ExtendClientAreaToDecorationsHint = true;
            }
            this.viewModel = viewModel;
            DataContext = viewModel;
            // Each page view brings its own view model; the window only decides which page is visible.
            LightingPageHost.Content = lightingPageView;
            PerformancePageHost.Content = performancePageView;
            ProfilesPageHost.Content = profilesPageView;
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

        private void OnCaptionMinimize(object? sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void OnCaptionMaximize(object? sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void OnCaptionClose(object? sender, RoutedEventArgs e)
        {
            Close();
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
            if (Application.Current is { } application)
            {
                application.RequestedThemeVariant = viewModel.IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
            }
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
