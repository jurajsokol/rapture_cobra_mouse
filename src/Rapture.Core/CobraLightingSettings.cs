namespace Rapture.Core;

public sealed record CobraLightingSettings
{
    public const int MinimumBrightness = 1;
    public const int MaximumBrightness = 8;
    public const int MinimumSpeed = 1;
    public const int MaximumSpeed = 8;
    public const int DefaultSpeed = 2;

    public CobraLightingSettings(CobraLightingMode mode, RgbColor color,
        int brightness = MaximumBrightness, int speed = DefaultSpeed)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }
        if (brightness is < MinimumBrightness or > MaximumBrightness)
        {
            throw new ArgumentOutOfRangeException(nameof(brightness), "Brightness must be between 1 and 8.");
        }
        if (speed is < MinimumSpeed or > MaximumSpeed)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), "Speed must be between 1 and 8.");
        }

        Mode = mode;
        Color = color;
        Brightness = brightness;
        Speed = speed;
    }

    public CobraLightingMode Mode { get; }
    public RgbColor Color { get; }
    public int Brightness { get; }
    public int Speed { get; }

    // The vendor speed slider is inverted in byte 4 of the lighting report.
    public byte ReportSpeed => (byte)(9 - Speed);

    // The vendor builder forces maximum brightness for animated effects.
    public byte ReportBrightness => Mode is CobraLightingMode.Off or CobraLightingMode.Static
        ? (byte)Brightness : (byte)MaximumBrightness;
}
