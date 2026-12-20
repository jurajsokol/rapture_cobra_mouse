using System;
using Avalonia.Media;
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

    [ObservableProperty]
    private string description = string.Empty;

    public Geometry Icon => Geometry.Parse(Mode switch
    {
        CobraLightingMode.Off => "M12 1 V10 M6 4 A10 10 0 1 0 18 4",
        CobraLightingMode.Static => "M2 12 A10 10 0 1 0 22 12 A10 10 0 1 0 2 12",
        CobraLightingMode.Breathing => "M0 10 Q6 -5 12 10 T24 10",
        CobraLightingMode.Neon => "M1 15 A11 11 0 0 1 23 15 M5 15 A7 7 0 0 1 19 15",
        CobraLightingMode.CycleBreathing => "M3 9 A10 10 0 0 1 21 7 L21 1 M21 15 A10 10 0 0 1 3 17 L3 23",
        CobraLightingMode.StaticDpi => "M2 18 L8 12 L13 16 L22 4 M15 4 H22 V11",
        CobraLightingMode.BreathingDpi => "M0 12 H6 L10 3 L15 21 L19 12 H24",
        CobraLightingMode.Wave => "M0 7 Q6 0 12 7 T24 7 M0 16 Q6 9 12 16 T24 16",
        _ => "M0 3 L7 10 L0 17 M9 3 L16 10 L9 17 M18 3 L25 10 L18 17"
    });

    public bool SupportsColor => Mode is CobraLightingMode.Static or CobraLightingMode.Breathing;
    public bool SupportsBrightness => Mode is not (CobraLightingMode.Off or CobraLightingMode.Wave);
    public bool SupportsSpeed => Mode is CobraLightingMode.Breathing or CobraLightingMode.Neon or
        CobraLightingMode.CycleBreathing or CobraLightingMode.BreathingDpi or CobraLightingMode.Wave or
        CobraLightingMode.MarqueeMixedColor;

    public bool Equals(LightingModeOption? other) => other is not null && Mode == other.Mode;

    public override bool Equals(object? obj) => Equals(obj as LightingModeOption);

    public override int GetHashCode() => Mode.GetHashCode();
}
