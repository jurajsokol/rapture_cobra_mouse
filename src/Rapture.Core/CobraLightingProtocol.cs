namespace Rapture.Core;

/// <summary>Profile 1 / Breathing sequence from mouse.pcapng, frames 1705–1708.</summary>
public static class CobraLightingProtocol
{
    public static TimeSpan ReportDelay => TimeSpan.FromMilliseconds(400);

    public static byte[] CreatePreparationReport() => [0x0c, 0x04, 0x01, 0x05];

    // Unknown parameters are preserved from the captured template. Do not expose
    // effects, brightness, profiles, or other controls until separately validated.
    public static byte[] CreateLightingReport(RgbColor color) =>
        [0x05, 0x0d, 0x01, 0x02, 0x07, 0x08,
         color.Red, color.Green, color.Blue, 0x01, 0x01, 0x00, 0x00];
}
