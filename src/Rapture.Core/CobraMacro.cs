using System.Buffers.Binary;
using System.Text;

namespace Rapture.Core;

public sealed record CobraMacro(string Name, IReadOnlyList<CobraMacroStep> Steps, uint Metadata = 0)
{
    public const int MaxSteps = 46;
    public const int FileSize = 240;
    private static readonly UnicodeEncoding unicode = new(false, false, true);

    public static CobraMacro Decode(ReadOnlySpan<byte> file)
    {
        if (file.Length != FileSize)
        {
            throw new InvalidDataException("Expected a 240-byte Cobra macro.");
        }
        int count = BinaryPrimitives.ReadInt32LittleEndian(file[52..]);
        if (count is < 1 or > MaxSteps)
        {
            throw new InvalidDataException("Invalid macro length.");
        }
        string name = unicode.GetString(file[..48]).Split('\0')[0];
        CobraMacroStep[] steps = new CobraMacroStep[count];
        for (int index = 0; index < count; index++)
        {
            ReadOnlySpan<byte> entry = file[(56 + index * 4)..];
            if (entry[1] is not (1 or 2))
            {
                throw new InvalidDataException("Invalid key state.");
            }
            steps[index] = new(entry[0], entry[1] == 1, BinaryPrimitives.ReadUInt16LittleEndian(entry[2..]));
        }
        CobraMacro macro = new(name, steps, BinaryPrimitives.ReadUInt32LittleEndian(file[48..]));
        macro.Validate();
        return macro;
    }

    public byte[] Encode()
    {
        Validate();
        byte[] file = new byte[FileSize];
        unicode.GetBytes(Name, file.AsSpan(0, 48));
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(48), Metadata);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(52), Steps.Count);
        for (int index = 0; index < Steps.Count; index++)
        {
            CobraMacroStep step = Steps[index];
            Span<byte> entry = file.AsSpan(56 + index * 4);
            entry[0] = step.Code;
            entry[1] = step.Pressed ? (byte)1 : (byte)2;
            BinaryPrimitives.WriteUInt16LittleEndian(entry[2..], step.DelayMs);
        }
        return file;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 23 || Name.Any(char.IsControl))
        {
            throw new InvalidDataException("Enter a macro name of 1–23 characters.");
        }
        if (Steps.Count is < 1 or > MaxSteps)
        {
            throw new InvalidDataException("A macro needs 1–46 events.");
        }
        HashSet<byte> held = [];
        foreach (CobraMacroStep step in Steps)
        {
            if (step.Code is < 4 or > 0x73 and < 0xe0 or > 0xe7 and < 0xf1 or > 0xf5)
            {
                throw new InvalidDataException("Unsupported key code.");
            }
            if (!(step.Pressed ? held.Add(step.Code) : held.Remove(step.Code)))
            {
                throw new InvalidDataException("Check the order of key presses and releases.");
            }
        }
        if (held.Count != 0)
        {
            throw new InvalidDataException("Release all pressed keys before saving.");
        }
    }
}
