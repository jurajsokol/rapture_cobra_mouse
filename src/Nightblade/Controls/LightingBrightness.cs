using System;
using Avalonia.Media;

namespace Nightblade.Controls;

// Maps the effect brightness (1..16, values outside are clamped) to the intensity the preview draws at.
//
// Glow (the light around the keycaps): brightness / 16, so 1 -> 6.25 %, 8 -> 50 %, 16 -> 100 %, like the device.
// Legends: rise linearly in sRGB from a 30 % floor at brightness 1 to 100 % at 16 (4 -> 44 %, 8 -> 63 %,
// 12 -> 81 %). They follow the slider like the glow, but the floor keeps the small legends legible at the lowest
// brightness, where the glow alone would leave them almost black on the dark keycaps.
internal static class LightingBrightness
{
    public const int Minimum = 1;
    public const int Maximum = 16;
    public const double LegendFloor = 0.3;

    public static double GlowScale(int brightness) => Clamp(brightness) / (double)Maximum;

    public static double LegendScale(int brightness) =>
        LegendFloor + (1 - LegendFloor) * (Clamp(brightness) - Minimum) / (Maximum - Minimum);

    public static Color Scale(Color color, double scale) =>
        Color.FromRgb(ScaleChannel(color.R, scale), ScaleChannel(color.G, scale), ScaleChannel(color.B, scale));

    private static int Clamp(int brightness) => Math.Clamp(brightness, Minimum, Maximum);

    // Truncates, so the glow matches the previous integer formula (channel * brightness / 16).
    private static byte ScaleChannel(byte channel, double scale) => (byte)(channel * Math.Clamp(scale, 0, 1));
}
