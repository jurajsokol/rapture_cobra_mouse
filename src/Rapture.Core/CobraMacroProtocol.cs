using System.Text;

namespace Rapture.Core;

public static class CobraMacroProtocol
{
    // The vendor scans 24 assignments per profile and starts numbering at 1.
    private const byte maximumAssignmentId = CobraLightingSettings.MaximumProfile * 24;

    // Reserve a stable ID for each editable button so applying a profile never
    // renumbers another profile's assignments. The vendor rebuilds all five.
    internal static byte AssignmentId(int profile, ButtonRegion button) =>
        checked((byte)((profile - 1) * 7 + (int)button + 1));

    public static byte[] CreateReport(byte id, CobraMacroBinding binding)
    {
        ArgumentOutOfRangeException.ThrowIfZero(id);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(id, maximumAssignmentId);
        if (binding.RepeatMode is < 0 or > 2 || binding.RepeatCount is < 1 or > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(binding));
        }
        CobraMacro macro = binding.Macro;
        macro.Validate();
        byte[] report = new byte[129];
        report[0] = 0x09;
        report[1] = 0x81;
        report[2] = id;
        report[3] = (byte)binding.RepeatMode;
        report[7] = (byte)binding.RepeatCount;
        // The firmware name field is single-byte. Keep the full Unicode name locally.
        Encoding.ASCII.GetBytes(macro.Name.AsSpan(0, Math.Min(19, macro.Name.Length)), report.AsSpan(8, 20));

        int offset = 29;
        int delay = 0;
        int extensions = 0;
        foreach (CobraMacroStep step in macro.Steps)
        {
            // Files store delay after this event. Reports encode it before the next.
            if (delay > 254)
            {
                if (++extensions > 10 || delay / 200 > byte.MaxValue)
                {
                    throw new InvalidDataException("Too many long delays or a delay exceeds 51,199 ms.");
                }
                Append((byte)(delay / 200), 3);
                delay %= 200;
            }
            Append((byte)((delay / 2) | (step.Pressed ? 0 : 0x80)), step.Code);
            delay = step.DelayMs;
        }
        return report;

        void Append(byte timing, byte code)
        {
            if (offset + 2 > report.Length)
            {
                throw new InvalidDataException("The macro exceeds 50 encoded events including long delays.");
            }
            report[offset++] = timing;
            report[offset++] = code;
            report[28]++;
        }
    }
}
