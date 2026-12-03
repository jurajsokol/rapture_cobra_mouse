namespace Rapture.Core;

/// <summary>Profile 1 lighting reports, based on the vendor builder and captured Breathing sequence.</summary>
public static class CobraLightingProtocol
{
    public static TimeSpan ReportDelay => TimeSpan.FromMilliseconds(400);

    public static byte[] CreatePreparationReport() => [0x0c, 0x04, 0x01, 0x05];

    // Preserve the original color-only entry point for the CLI and capture checks.
    public static byte[] CreateLightingReport(RgbColor color) =>
        CreateLightingReport(new CobraLightingSettings(CobraLightingMode.Breathing, color));

    // Keep direction and unknown parameters from the captured template.
    public static byte[] CreateLightingReport(CobraLightingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return [0x05, 0x0d, 0x01, (byte)settings.Mode, settings.ReportSpeed, settings.ReportBrightness,
            settings.Color.Red, settings.Color.Green, settings.Color.Blue, 0x01, 0x01, 0x00, 0x00];
    }
}
