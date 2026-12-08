namespace Nightblade.Device;

public sealed record NightbladeLightingEffect(
    NightbladeLightingMode Mode,
    byte Brightness,
    byte Speed,
    NightbladeRgbColor Color,
    bool Multicolor = false,
    NightbladeLightingDirection Direction = NightbladeLightingDirection.Right);
