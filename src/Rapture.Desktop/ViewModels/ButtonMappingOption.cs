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
    [NotifyPropertyChangedFor(nameof(IsMacro))]
    public partial ButtonActionOption SelectedAction { get; internal set; }

    public bool IsMacro => SelectedAction.Macro is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesCount))]
    private int repeatMode;

    [ObservableProperty]
    private int repeatCount = 1;

    public bool UsesCount => RepeatMode == 0;

    public CobraMacroBinding? Binding => SelectedAction.Macro is { } macro
        ? new(macro, RepeatMode, UsesCount ? RepeatCount : 1)
        : null;
}
