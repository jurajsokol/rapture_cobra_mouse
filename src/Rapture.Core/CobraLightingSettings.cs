namespace Rapture.Core;

public sealed record CobraLightingSettings
{
    public const int MinimumBrightness = 1;
    public const int MaximumBrightness = 8;
    public const int MinimumSpeed = 1;
    public const int MaximumSpeed = 8;
    public const int DefaultSpeed = 2;
    public const int DefaultDirection = 1;
    public const int MinimumProfile = 1;
    public const int MaximumProfile = 5;

    public CobraLightingSettings(CobraLightingMode mode, RgbColor color,
        int brightness = MaximumBrightness, int speed = DefaultSpeed, int profile = MinimumProfile,
        int direction = DefaultDirection)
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
        ValidateProfile(profile);
        if (direction is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(direction), "Direction must be 0 or 1.");
        }

        Mode = mode;
        Color = color;
        Brightness = brightness;
        Speed = speed;
        Profile = profile;
        Direction = direction;
    }

    public CobraLightingMode Mode { get; }
    public RgbColor Color { get; }
    public int Brightness { get; }
    public int Speed { get; }
    public int Profile { get; }
    public int Direction { get; }

    internal static void ValidateProfile(int profile)
    {
        if (profile is < MinimumProfile or > MaximumProfile)
        {
            throw new ArgumentOutOfRangeException(nameof(profile), "Profile must be between 1 and 5.");
        }
    }

    // The vendor speed slider is inverted in byte 4 of the lighting report.
    public byte ReportSpeed => (byte)(9 - Speed);

    // Both DPI modes carry the stored brightness, including Breathing (DPI).
    public byte ReportBrightness => Mode is CobraLightingMode.Off or CobraLightingMode.Static or
        CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi
        ? (byte)Brightness : (byte)MaximumBrightness;
}
