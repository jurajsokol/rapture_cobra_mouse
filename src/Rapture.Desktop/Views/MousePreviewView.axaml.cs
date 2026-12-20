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
    private ButtonRegion? pointerButtonRegion;

    public MousePreviewView()
    {
        InitializeComponent();
    }

    private void OnButtonRegionPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Button { CommandParameter: ButtonRegion region })
        {
            pointerButtonRegion = region;
            UpdateButtonRegionLabel();
        }
    }

    private void OnButtonRegionPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is Button { CommandParameter: ButtonRegion region } && pointerButtonRegion == region)
        {
            pointerButtonRegion = null;
            UpdateButtonRegionLabel();
        }
    }

    private void OnButtonRegionGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod != NavigationMethod.Pointer && sender is Button { CommandParameter: ButtonRegion region })
        {
            focusedButtonRegion = region;
            UpdateButtonRegionLabel();
        }
    }

    private void OnButtonRegionLostFocus(object? sender, RoutedEventArgs e)
    {
        focusedButtonRegion = null;
        UpdateButtonRegionLabel();
    }

    private void UpdateButtonRegionLabel()
    {
        if (viewModel is { } lightingPage)
        {
            lightingPage.HoveredButtonRegion = pointerButtonRegion ?? focusedButtonRegion;
        }
    }
}
