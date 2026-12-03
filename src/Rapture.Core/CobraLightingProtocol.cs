namespace Rapture.Core;

/// <summary>Lighting reports, based on the vendor builder and captured profile 1 Breathing sequence.</summary>
public static class CobraLightingProtocol
{
    public static TimeSpan ReportDelay => TimeSpan.FromMilliseconds(400);

    public static byte[] CreatePreparationReport(int profile = CobraLightingSettings.MinimumProfile)
    {
        CobraLightingSettings.ValidateProfile(profile);
        return [0x0c, 0x04, (byte)profile, 0x05];
    }

    // Preserve the original color-only entry point for the CLI and capture checks.
    public static byte[] CreateLightingReport(RgbColor color) =>
        CreateLightingReport(new CobraLightingSettings(CobraLightingMode.Breathing, color));

    // Keep unknown parameters from the captured template; direction defaults to captured value 1.
    public static byte[] CreateLightingReport(CobraLightingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return [0x05, 0x0d, (byte)settings.Profile, (byte)settings.Mode, settings.ReportSpeed, settings.ReportBrightness,
            settings.Color.Red, settings.Color.Green, settings.Color.Blue, 0x01, (byte)settings.Direction, 0x00, 0x00];
    }
}
