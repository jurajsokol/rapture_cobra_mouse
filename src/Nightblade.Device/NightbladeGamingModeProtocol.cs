using static Nightblade.Device.NightbladeFeatureProtocol;

namespace Nightblade.Device;

internal static class NightbladeGamingModeProtocol
{
    private const byte UploadGamingMode = 0x17;
    private const byte UnboundHotKey = 10;

    public static Task WriteAsync(INightbladeFeatureConnection connection, NightbladeGamingModeSettings settings,
        CancellationToken cancellationToken)
    {
        byte[] payload = new byte[PayloadLength];
        payload[0] = UnboundHotKey;
        if (settings.Enabled)
        {
            payload[1] = 1;
            payload[2] = Convert.ToByte(settings.DisableAltTab);
            payload[3] = Convert.ToByte(settings.DisableAltF4);
            payload[4] = Convert.ToByte(settings.DisableWindowsKey);
        }

        payload[^2] = 0xAA;
        payload[^1] = 0x55;
        return UploadAsync(connection, UploadGamingMode, payload, cancellationToken);
    }
}
