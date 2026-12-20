using Avalonia.Controls;
using Avalonia.Interactivity;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Views;

public partial class LightingPageView : UserControl
{
    private readonly LightingPageViewModel? viewModel;

    // Used by the XAML previewer and loader only; the app creates the view through dependency injection.
    public LightingPageView()
    {
        InitializeComponent();
    }

    public LightingPageView(LightingPageViewModel viewModel)
        : this()
    {
        this.viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OnHexLostFocus(object? sender, RoutedEventArgs e) => viewModel?.CommitColor();

    private void OnColorPickerClosed(object? sender, System.EventArgs e) => viewModel?.CommitColor();
}
