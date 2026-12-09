using Avalonia.Controls;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Views;

public partial class ButtonMappingPageView : UserControl
{
    public ButtonMappingPageView()
    {
        InitializeComponent();
    }

    public ButtonMappingPageView(ButtonMappingPageViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }
}
