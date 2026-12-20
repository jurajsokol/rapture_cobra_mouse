using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Views;

public partial class MousePreviewView : UserControl
{
    private LightingPageViewModel? viewModel => (DataContext as MainWindowViewModel)?.LightingPage;
    private ButtonRegion? focusedButtonRegion;

    public MousePreviewView()
    {
        InitializeComponent();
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
