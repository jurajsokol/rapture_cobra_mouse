namespace Rapture.Core;

public static class CobraPollingRateProtocol
{
    public static IReadOnlyList<int> Rates { get; } = Array.AsReadOnly(new[] { 125, 250, 500, 1000 });

    public static byte[] CreateReport(int profile, int rateHz)
    {
        CobraLightingSettings.ValidateProfile(profile);
        byte interval = rateHz switch
        {
            125 => 8,
            250 => 4,
            500 => 2,
            1000 => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(rateHz), "Choose a supported polling rate.")
        };
        return [0x06, 0x09, (byte)profile, interval, 0, 0, 0, 0, 0];
    }
}
