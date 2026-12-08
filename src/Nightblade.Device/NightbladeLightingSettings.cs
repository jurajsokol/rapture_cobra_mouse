namespace Nightblade.Device;

public sealed record NightbladeLightingSettings(
    NightbladeLightingMode ActiveMode,
    IReadOnlyList<NightbladeLightingEffect> Effects,
    IReadOnlyDictionary<int, NightbladeRgbColor> KeyColors);
