using Avalonia.Controls;
using Nightblade.ViewModels;

namespace Nightblade.Views;

public partial class GamingModePageView : UserControl
{
    // Used by the XAML previewer and loader only; the app creates the view through dependency injection.
    public GamingModePageView()
    {
        InitializeComponent();
    }

    public GamingModePageView(GamingModePageViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }
}
