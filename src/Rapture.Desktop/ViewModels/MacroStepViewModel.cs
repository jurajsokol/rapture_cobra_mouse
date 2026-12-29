using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

public sealed partial class MacroStepViewModel : ObservableObject
{
    public MacroStepViewModel(CobraMacroStep step)
    {
        key = MacroKey.Keys.Single(item => item.Code == step.Code);
        pressed = step.Pressed;
        delay = step.DelayMs;
    }

    [ObservableProperty]
    private MacroKey key;

    [ObservableProperty]
    private bool pressed;

    [ObservableProperty]
    private int delay;

    public CobraMacroStep ToStep() => new(Key.Code, Pressed, checked((ushort)Delay));
}
