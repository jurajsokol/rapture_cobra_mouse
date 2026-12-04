using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Desktop.ViewModels;
using Rapture.Hid;

namespace Rapture.Desktop
{
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel viewModel;
        private ButtonRegion? focusedButtonRegion;
        private bool canClose;

        public MainWindow()
            : this(CreateViewModel())
        {
        }

        // Applies the saved language (or the system language) before the view model builds its texts.
        private static MainWindowViewModel CreateViewModel()
        {
            JsonAppSettingsStore settingsStore = new();
            LocalizationService.Instance.SetLanguage(settingsStore.Load().Language);
            return new MainWindowViewModel(new HidCobraDeviceService(), settingsStore, LocalizationService.Instance);
        }

        public MainWindow(MainWindowViewModel viewModel)
        {
            InitializeComponent();
            this.viewModel = viewModel;
            DataContext = viewModel;
            ApplyTheme();
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            // Tunnel so Enter reaches the handler before the text box can mark it handled.
            AddHandler(KeyDownEvent, OnDpiInputKeyDown, RoutingStrategies.Tunnel);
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
            if (canClose || (!viewModel.HasUnsavedChanges && !viewModel.IsBusy))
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

        // Enter in a DPI stage's number field commits it (focus leaving the field commits it too).
        private void OnDpiInputKeyDown(object? sender, KeyEventArgs e)
        {
            if (viewModel.IsConfirmationOpen && e.Key == Key.Escape)
            {
                viewModel.ConfirmLeaveCommand.Execute(UnsavedChangesDecision.Cancel);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Enter && e.Source is TextBox { DataContext: DpiStageViewModel stage } textBox &&
                textBox.Classes.Contains("dpiInput"))
            {
                stage.CommitDpiInputCommand.Execute(textBox.Text);
                textBox.Text = stage.DpiInput;
                textBox.CaretIndex = textBox.Text?.Length ?? 0;
                e.Handled = true;
            }
        }

        private void OnStageColorHexLostFocus(object? sender, RoutedEventArgs e)
        {
            if (sender is TextBox { DataContext: DpiStageViewModel stage })
            {
                stage.RestoreWheelColorHex();
            }
        }

        private void OnButtonRegionPointerEntered(object? sender, PointerEventArgs e)
        {
            if (sender is Button { CommandParameter: ButtonRegion region })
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
            if (sender is Button { CommandParameter: ButtonRegion region })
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
