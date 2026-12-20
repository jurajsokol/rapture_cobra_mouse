using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

public sealed partial class ButtonMappingOption : ObservableObject
{
    public ButtonMappingOption(ButtonRegion region, string name, ButtonActionOption defaultAction)
    {
        Region = region;
        this.name = name;
        SelectedAction = defaultAction;
    }

    public int Number => (int)Region + 1;

    public ButtonRegion Region { get; }

    [ObservableProperty]
    private string name;

    [ObservableProperty]
    public partial ButtonActionOption SelectedAction { get; internal set; }
}
