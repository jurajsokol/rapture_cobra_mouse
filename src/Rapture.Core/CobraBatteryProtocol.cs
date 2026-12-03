namespace Rapture.Core;

public static class CobraBatteryProtocol
{
    public const int ReportLength = 5;

    public static bool TryParse(ReadOnlySpan<byte> report, out CobraBatteryStatus? status)
    {
        status = null;
        if (report.Length != ReportLength || report[0] != 0x03 || report[1] != 0x00)
        {
            return false;
        }

        // Vendor monitor dispatches a little-endian event code and value.
        if (report[2] == 0x40)
        {
            int? percentage = DecodeLevel(report[4]);
            status = new CobraBatteryStatus(percentage, report[3] != 0);
            return true;
        }

        if (report[2] == 0x60 && report[4] == 0 && DecodeLevel(report[3]) is int level)
        {
            status = new CobraBatteryStatus(level, null);
            return true;
        }

        return false;
    }

    private static int? DecodeLevel(byte level) => level is >= 1 and <= 10 ? level * 10 : null;
}
