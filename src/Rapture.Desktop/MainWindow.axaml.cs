using Avalonia.Controls;
using Rapture.Desktop.ViewModels;
using Rapture.Hid;

namespace Rapture.Desktop
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            MainWindowViewModel viewModel = new MainWindowViewModel(new HidCobraDeviceService());
            DataContext = viewModel;
            Opened += async (_, _) => await viewModel.RefreshAsync();
            Closed += (_, _) => viewModel.Dispose();
        }
    }
}
