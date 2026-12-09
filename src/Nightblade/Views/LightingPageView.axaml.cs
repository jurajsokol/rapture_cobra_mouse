using Avalonia.Controls;
using Nightblade.ViewModels;

namespace Nightblade.Views;

public partial class LightingPageView : UserControl
{
    // Used by the XAML previewer and loader only; the app creates the view through dependency injection.
    public LightingPageView()
    {
        InitializeComponent();
    }

    public LightingPageView(LightingPageViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }
}
