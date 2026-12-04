using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Rapture.Desktop.ViewModels;

// A selectable polling rate. Options are equal when their rates are equal, so renaming one for a new
// language keeps the current selection.
public sealed partial class PollingRateOption : ObservableObject, IEquatable<PollingRateOption>
{
    public PollingRateOption(int rateHz, string description)
    {
        RateHz = rateHz;
        this.description = description;
    }

    public int RateHz { get; }

    public string Name => $"{RateHz} Hz";

    // Time between two reports: 8, 4, 2 or 1 ms for the supported rates.
    public int IntervalMilliseconds => 1000 / RateHz;

    [ObservableProperty]
    private string description;

    public bool Equals(PollingRateOption? other) => other is not null && RateHz == other.RateHz;

    public override bool Equals(object? obj) => Equals(obj as PollingRateOption);

    public override int GetHashCode() => RateHz;
}
