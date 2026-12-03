using System.Linq;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;
using Rapture.Desktop.Localization;

namespace Rapture.Desktop.ViewModels;

public sealed partial class DpiStageViewModel : ObservableObject
{
    private readonly ILocalizer localizer;

    public static AvaloniaList<double> Ticks { get; } = new(
        Enumerable.Range(1, CobraDpiProtocol.HighRangeThreshold / 100).Select(step => (double)step * 100)
            .Concat(Enumerable.Range(CobraDpiProtocol.HighRangeThreshold / 200 + 1,
                    (CobraDpiProtocol.MaximumDpi - CobraDpiProtocol.HighRangeThreshold) / 200)
                .Select(step => (double)step * 200)));

    public DpiStageViewModel(int number, int dpi, ILocalizer localizer)
    {
        Number = number;
        this.dpi = dpi;
        appliedDpi = dpi;
        this.localizer = localizer;
    }

    public int Number { get; }
    public string Name => localizer.Format("DpiStage_Name", Number);
    public string ShortName => localizer.Format("DpiStage_ShortName", Number);

    // Call after the language changes so the bound names are read again.
    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(ShortName));
    }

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
