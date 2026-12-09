using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Views;

public partial class LightingPageView : UserControl
{
    private readonly LightingPageViewModel? viewModel;
    private ButtonRegion? focusedButtonRegion;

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

    private void OnButtonRegionPointerEntered(object? sender, PointerEventArgs e)
    {
        if (viewModel is not null && sender is Button { CommandParameter: ButtonRegion region })
        {
            viewModel.HoveredButtonRegion = region;
        }
    }

    private void OnButtonRegionPointerExited(object? sender, PointerEventArgs e)
    {
        if (viewModel is not null)
        {
            viewModel.HoveredButtonRegion = focusedButtonRegion;
        }
    }

    private void OnButtonRegionGotFocus(object? sender, RoutedEventArgs e)
    {
        if (viewModel is not null && sender is Button { CommandParameter: ButtonRegion region })
        {
            focusedButtonRegion = region;
            viewModel.HoveredButtonRegion = region;
        }
    }

    private void OnButtonRegionLostFocus(object? sender, RoutedEventArgs e)
    {
        focusedButtonRegion = null;
        if (viewModel is not null)
        {
            viewModel.HoveredButtonRegion = null;
        }
    }
}
