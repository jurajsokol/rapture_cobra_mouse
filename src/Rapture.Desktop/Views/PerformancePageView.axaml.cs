using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Views;

public partial class PerformancePageView : UserControl
{
    // Used by the XAML previewer and loader only; the app creates the view through dependency injection.
    public PerformancePageView()
    {
        InitializeComponent();
        // Tunnel so Enter reaches the handler before the text box can mark it handled.
        AddHandler(KeyDownEvent, OnDpiInputKeyDown, RoutingStrategies.Tunnel);
    }

    public PerformancePageView(PerformancePageViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    // Enter in a DPI stage's number field commits it (focus leaving the field commits it too).
    private void OnDpiInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.Source is TextBox { DataContext: DpiStageViewModel stage } textBox &&
            textBox.Classes.Contains("dpiInput"))
        {
            stage.CommitDpiInputCommand.Execute(textBox.Text);
            textBox.Text = stage.DpiInput;
            textBox.CaretIndex = textBox.Text?.Length ?? 0;
            e.Handled = true;
        }
    }
}
