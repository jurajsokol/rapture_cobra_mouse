using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

public sealed partial class ButtonActionOption : ObservableObject
{
    public ButtonActionOption(ButtonAction action, string name)
    {
        Action = action;
        this.name = name;
    }

    public ButtonAction Action { get; }

    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private bool isAvailable = true;
}
