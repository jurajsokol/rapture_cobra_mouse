using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

public sealed record LightingModeOption(CobraLightingMode Mode, string Name)
{
    public bool SupportsColor => Mode is CobraLightingMode.Static or CobraLightingMode.Breathing;
    public bool SupportsBrightness => Mode == CobraLightingMode.Static;
    public bool SupportsSpeed => Mode is CobraLightingMode.Breathing or CobraLightingMode.Neon or
        CobraLightingMode.CycleBreathing or CobraLightingMode.Wave or CobraLightingMode.MarqueeMixedColor;
}
