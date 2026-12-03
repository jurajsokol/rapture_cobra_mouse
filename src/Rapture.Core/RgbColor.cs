namespace Rapture.Core;

public readonly record struct RgbColor(byte Red, byte Green, byte Blue)
{
    public override string ToString() => $"#{Red:X2}{Green:X2}{Blue:X2}";

    public static bool TryParse(string? text, out RgbColor color)
    {
        color = default;
        var hex = text?.Trim();
        if (hex?.StartsWith('#') == true) hex = hex[1..];
        if (hex is not { Length: 6 } || !uint.TryParse(hex,
                System.Globalization.NumberStyles.AllowHexSpecifier,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
            return false;

        color = new((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }
}
