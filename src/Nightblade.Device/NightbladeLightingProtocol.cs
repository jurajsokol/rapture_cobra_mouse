using static Nightblade.Device.NightbladeFeatureProtocol;

namespace Nightblade.Device;

internal static class NightbladeLightingProtocol
{
    public const int KeyCount = 144;

    private const byte UploadLighting = 0x13;
    private const byte ActivateLighting = 0xF0;
    private const byte BeginLightingSync = 0xF1;
    private const int LightingSyncDelayMs = 600;
    private const int PageCount = 18;
    private const int EffectRecordSize = 16;
    private const int KeyRecordSize = 4;
    private const int KeyColorsOffset = 0x200;
    private const int ActiveEffectOffset = 0x440;

    public static async Task SynchronizeAsync(INightbladeFeatureConnection connection,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        connection.SetFeature(CreateRequest(BeginLightingSync));

        // Complete the pair once the keyboard has received the first command.
        await Task.Delay(LightingSyncDelayMs).ConfigureAwait(false);
        connection.SetFeature(CreateRequest(ActivateLighting));
    }

    public static async Task WriteAsync(INightbladeFeatureConnection connection, byte[] payload,
        CancellationToken cancellationToken)
    {
        await UploadAsync(connection, UploadLighting, payload, cancellationToken, pageDelayMs: 8).ConfigureAwait(false);
        connection.SetFeature(CreateRequest(ActivateLighting));
    }

    public static byte[] Encode(NightbladeLightingSettings settings)
    {
        byte[] payload = new byte[PageCount * PayloadLength];
        Span<byte> activeEffect = payload.AsSpan(ActiveEffectOffset, EffectRecordSize);
        SetEffectMarker(activeEffect);
        if (settings.ActiveMode == NightbladeLightingMode.Off)
        {
            return payload;
        }

        bool activeEffectFound = false;
        foreach (NightbladeLightingEffect effect in settings.Effects)
        {
            int slot = effect.Mode switch
            {
                >= NightbladeLightingMode.Static and <= NightbladeLightingMode.Shuttle => (int)effect.Mode - 1,
                NightbladeLightingMode.Custom => 19,
                _ => throw new ArgumentOutOfRangeException(nameof(settings), "Unknown GK600 lighting effect.")
            };
            Span<byte> record = payload.AsSpan(slot * EffectRecordSize, EffectRecordSize);
            if (record[0] != 0)
            {
                throw new ArgumentException("Duplicate GK600 lighting effect.", nameof(settings));
            }

            EncodeEffect(effect, record);
            if (effect.Mode == settings.ActiveMode)
            {
                record.CopyTo(activeEffect);
                activeEffectFound = true;
            }
        }

        if (!activeEffectFound)
        {
            throw new ArgumentException("The selected GK600 lighting effect is missing.", nameof(settings));
        }

        for (int index = 0; index < KeyCount; index++)
        {
            int offset = KeyColorsOffset + index * KeyRecordSize;
            payload[offset] = (byte)NightbladeLightingMode.Custom;
            if (settings.KeyColors.TryGetValue(index, out NightbladeRgbColor color))
            {
                EncodeColor(color, payload.AsSpan(offset + 1, 3));
            }
        }

        return payload;
    }

    private static void EncodeEffect(NightbladeLightingEffect effect, Span<byte> record)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(effect.Brightness, (byte)16);
        record[0] = (byte)effect.Mode;
        record[9] = effect.Brightness;
        SetEffectMarker(record);
        if (effect.Mode == NightbladeLightingMode.Custom)
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(effect.Speed, (byte)16);
        EncodeColor(effect.Color, record.Slice(1, 3));
        record[8] = effect.Multicolor ? (byte)1 : (byte)0;
        record[10] = effect.Speed;
        record[11] = (byte)effect.Direction;
    }

    private static void EncodeColor(NightbladeRgbColor color, Span<byte> bytes)
    {
        bytes[0] = color.R;
        bytes[1] = color.G;
        bytes[2] = color.B;
    }

    private static void SetEffectMarker(Span<byte> record)
    {
        record[14] = 0xAA;
        record[15] = 0x55;
    }
}
