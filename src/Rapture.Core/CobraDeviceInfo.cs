namespace Rapture.Core;

public sealed record CobraDeviceInfo(
    string DevicePath, int ProductId, int DeviceVersion, int MaxFeatureReportLength)
{
    public const int VendorId = 0x1d57;
    private bool hasFa60Configuration => ProductId == 0xfa60 && MaxFeatureReportLength == 134;
    public bool SupportsCapturedLighting => hasFa60Configuration;
    public bool SupportsPollingRate => hasFa60Configuration;
    public bool SupportsDpi => hasFa60Configuration;
    public bool SupportsProfileSwitch => hasFa60Configuration;
    public bool SupportsButtonMapping => hasFa60Configuration;
    public string DisplayName => $"COBRA STEALTH · {VendorId:X4}:{ProductId:X4}";
    public string SupportDescription => SupportsCapturedLighting
        ? "Lighting control available"
        : "Detected · this connection still needs a lighting capture";
}

