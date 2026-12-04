using System;
using System.Globalization;
using System.Linq;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
        dpiInput = FormatDpi(dpi);
        this.localizer = localizer;
    }

    public int Number { get; }
    public string Name => localizer.Format("DpiStage_Name", Number);
    public string ShortName => localizer.Format("DpiStage_ShortName", Number);
    public string InputName => localizer.Format("DpiStage_InputName", Number);

    // Call after the language changes so the bound names are read again.
    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(ShortName));
        OnPropertyChanged(nameof(InputName));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private int dpi;

    partial void OnDpiChanged(int value)
    {
        DpiInput = FormatDpi(value);
    }

    // Last value sent to the mouse (or the factory value before the first send).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private int appliedDpi;

    public bool HasEdits => Dpi != AppliedDpi;

    // Text of the stage's number field. A committed number snaps to the nearest DPI value the mouse
    // supports; text that is not a number is replaced by the current DPI.
    [ObservableProperty]
    private string dpiInput;

    partial void OnDpiInputChanged(string value)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed))
        {
            Dpi = Snap(typed);
        }
        DpiInput = FormatDpi(Dpi);
    }

    // Commits the number field, for example when Enter is pressed.
    [RelayCommand]
    private void CommitDpiInput(string? text)
    {
        DpiInput = text ?? "";
    }

    public void MarkApplied(int value) => AppliedDpi = value;

    // Restores the last applied value. Sends nothing.
    public void Reset() => Dpi = AppliedDpi;

    // The supported DPI value nearest to the given one: 100 DPI steps through 5000, then 200 DPI
    // steps through 10000 (the slider ticks). A value halfway between two steps goes up.
    public static int Snap(int value)
    {
        double nearest = Ticks[0];
        foreach (double tick in Ticks)
        {
            if (Math.Abs(tick - value) <= Math.Abs(nearest - value))
            {
                nearest = tick;
            }
        }
        return (int)nearest;
    }

    private static string FormatDpi(int value) => value.ToString(CultureInfo.InvariantCulture);
}
