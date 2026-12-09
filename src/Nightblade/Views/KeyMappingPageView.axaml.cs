using Avalonia.Controls;
using Nightblade.ViewModels;

namespace Nightblade.Views;

public partial class KeyMappingPageView : UserControl
{
    // Used by the XAML previewer and loader only; the app creates the view through dependency injection.
    public KeyMappingPageView()
    {
        InitializeComponent();
    }

    public KeyMappingPageView(KeyMappingPageViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }
}
