using System.Linq;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

public sealed partial class DpiStageViewModel : ObservableObject
{
    public static AvaloniaList<double> Ticks { get; } = new(
        Enumerable.Range(1, CobraDpiProtocol.HighRangeThreshold / 100).Select(step => (double)step * 100)
            .Concat(Enumerable.Range(CobraDpiProtocol.HighRangeThreshold / 200 + 1,
                    (CobraDpiProtocol.MaximumDpi - CobraDpiProtocol.HighRangeThreshold) / 200)
                .Select(step => (double)step * 200)));

    public DpiStageViewModel(int number, int dpi)
    {
        Number = number;
        this.dpi = dpi;
        appliedDpi = dpi;
    }

    public int Number { get; }
    public string Name => $"DPI stage {Number}";
    public string ShortName => $"Stage {Number}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private int dpi;

    // Last value sent to the mouse (or the factory value before the first send).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private int appliedDpi;

    public bool HasEdits => Dpi != AppliedDpi;

    public void MarkApplied(int value) => AppliedDpi = value;

    // Restores the last applied value. Sends nothing.
    public void Reset() => Dpi = AppliedDpi;
}
