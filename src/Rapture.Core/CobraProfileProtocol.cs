namespace Rapture.Core;

public static class CobraProfileProtocol
{
    public static bool TryParseActiveProfile(ReadOnlySpan<byte> report, out int profile)
    {
        profile = 0;
        if (report.Length != CobraBatteryProtocol.ReportLength ||
            report[0] != 0x03 || report[1] != 0x00 || report[2] != 0x80 || report[4] != 0x00 ||
            report[3] is < CobraLightingSettings.MinimumProfile or > CobraLightingSettings.MaximumProfile)
        {
            return false;
        }

        profile = report[3];
        return true;
    }
}
