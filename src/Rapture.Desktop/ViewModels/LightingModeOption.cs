using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

// A selectable lighting mode. Options are equal when their modes are equal, so renaming one for a new
// language keeps the current selection.
public sealed partial class LightingModeOption : ObservableObject, IEquatable<LightingModeOption>
{
    public LightingModeOption(CobraLightingMode mode, string name)
    {
        Mode = mode;
        this.name = name;
    }

    public CobraLightingMode Mode { get; }

    [ObservableProperty]
    private string name;

    public bool SupportsColor => Mode is CobraLightingMode.Static or CobraLightingMode.Breathing;
    public bool SupportsBrightness => Mode is CobraLightingMode.Static or CobraLightingMode.StaticDpi or
        CobraLightingMode.BreathingDpi;
    public bool SupportsSpeed => Mode is CobraLightingMode.Breathing or CobraLightingMode.Neon or
        CobraLightingMode.CycleBreathing or CobraLightingMode.BreathingDpi or CobraLightingMode.Wave or
        CobraLightingMode.MarqueeMixedColor;

    public bool Equals(LightingModeOption? other) => other is not null && Mode == other.Mode;

    public override bool Equals(object? obj) => Equals(obj as LightingModeOption);

    public override int GetHashCode() => Mode.GetHashCode();
}
