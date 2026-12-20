using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Rapture.Desktop.Views;

// Cache the surface response. Only the strip brush and brightness animate.
internal static class DeskReflection
{
    public static ImageBrush Mask { get; } = CreateMask();

    private static ImageBrush CreateMask()
    {
        const int width = 360;
        const int height = 160;
        WriteableBitmap bitmap = new(new PixelSize(width, height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);
        using ILockedFramebuffer frame = bitmap.Lock();
        Random grain = new(714);
        byte[] row = new byte[width * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                double texture = 0.92 + grain.NextDouble() * 0.16;
                double light = Illumination(Math.Abs(x + 0.5 - width / 2), y + 0.5);
                row[x * 4 + 3] = (byte)(255 * Math.Clamp(light * texture, 0, 1));
            }
            Marshal.Copy(row, 0, frame.Address + y * frame.RowBytes, row.Length);
        }
        return new ImageBrush(bitmap) { Stretch = Stretch.Fill };
    }

    private static double Illumination(double x, double y)
    {
        // RearArc is approximately a 128px radius in the 677 x 580 artwork.
        // Leave a narrow contact shadow where the housing shields the desk.
        double distance = Math.Sqrt(x * x + (y + 18) * (y + 18)) - 128;
        if (distance <= 0)
        {
            return 0;
        }

        double visibility = 1 - Math.Exp(-distance / 9);
        double spill = 0.24 / (1 + Math.Pow(distance / 31, 2));
        // Broader reflections from the two shoulders, elongated along the rim.
        double shoulder = (x - 83) / 37;
        double offset = (distance - 13) / 20;
        double reflection = 0.44 * Math.Exp(-shoulder * shoulder - offset * offset);
        double fade = Smooth(y / 78) * Smooth((160 - y) / 32) * Smooth((180 - x) / 54);
        return (spill + reflection) * visibility * fade;
    }

    private static double Smooth(double value)
    {
        double t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
