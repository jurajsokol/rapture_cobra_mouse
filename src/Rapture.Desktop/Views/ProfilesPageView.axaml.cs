using Avalonia.Controls;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Views;

public partial class ProfilesPageView : UserControl
{
    // Used by the XAML previewer and loader only; the app creates the view through dependency injection.
    public ProfilesPageView()
    {
        InitializeComponent();
    }

    public ProfilesPageView(ProfilesPageViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }
}
