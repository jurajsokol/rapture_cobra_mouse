using NUnit.Framework;
using Rapture.Core;

namespace Rapture.Tests;

public class CobraMacroProtocolTests
{
    private static readonly CobraDeviceInfo device = new("test-fa60", 0xfa60, 0x1101, 134);
    private static readonly CobraMacro tap = new("A", [new(4, true, 10), new(4, false, 0)]);

    [Test]
    public void EncodesPreviousDelayReleaseBitAndExtensionsInTheVendorLayout()
    {
        CobraMacro macro = new("Test", [
            new(0xe0, true, 254), new(0xf1, true, 255), new(0xf1, false, 51199),
            new(0xe0, false, 400), new(4, true, 1), new(4, false, 65535)
        ], 0xffffffff);
        byte[] report = CobraMacroProtocol.CreateReport(120, new(macro, 0, 255));

        // Vendor builder 0x00412070. The last event has no following delay on the wire.
        Assert.That(Convert.ToHexString(report), Is.EqualTo((
            "09817800000000FF" + "54657374" + new string('0', 32) +
            "09" + "00E07FF101039BF1FF03E3E0020300048004").PadRight(258, '0')));
    }

    [Test]
    public void LimitsTheSingleByteNameWithoutOverwritingTheCount()
    {
        CobraMacro macro = tap with { Name = "Ž1234567890123456789012" };
        byte[] report = CobraMacroProtocol.CreateReport(1, new(macro));
        Assert.That(report[8..28], Is.EqualTo("?123456789012345678\0"u8.ToArray()));
        Assert.That(report[28], Is.EqualTo(2));
    }

    [TestCase(0, 0, 1)]
    [TestCase(121, 0, 1)]
    [TestCase(1, -1, 1)]
    [TestCase(1, 3, 1)]
    [TestCase(1, 0, 0)]
    [TestCase(1, 0, 256)]
    public void RejectsUnsupportedHeaderFields(int id, int mode, int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CobraMacroProtocol.CreateReport((byte)id, new(tap, mode, count)));
    }

    [Test]
    public void UsesTheLastTwoBytesWithoutTruncatingARelease()
    {
        byte[] report = CobraMacroProtocol.CreateReport(1, new(RepeatedTap(46, 4)));
        Assert.That(report[28], Is.EqualTo(50));
        Assert.That(report[127..], Is.EqualTo(new byte[] { 0x80, 4 }));
    }

    [TestCase(46, 5, 400)]
    [TestCase(24, 11, 400)]
    [TestCase(2, 1, 51200)]
    public void InvalidSecondMacroPreventsOpeningTheConnection(int steps, int extensions, int delay)
    {
        CobraLightingController controller = new(_ => throw new AssertionException("Opened HID connection"));
        Dictionary<ButtonRegion, CobraMacroBinding> bindings = new()
        {
            [ButtonRegion.Right] = new(tap),
            [ButtonRegion.Rear] = new(RepeatedTap(steps, extensions, (ushort)delay))
        };
        Assert.ThrowsAsync<InvalidDataException>(() =>
            controller.ApplyButtonMappingsAsync(device, 1, Mappings(bindings), macros: bindings));
    }

    [Test]
    public async Task SendsPacedDefinitionsBeforeTheirMatchingProfileAssignments()
    {
        List<string> writes = [];
        CobraLightingController controller = new(_ => new RecordingConnection(writes), (duration, _) =>
        {
            writes.Add($"wait {duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });
        Dictionary<ButtonRegion, CobraMacroBinding> bindings = new()
        {
            [ButtonRegion.Rear] = new(tap, 2),
            [ButtonRegion.Upper] = new(tap, 1)
        };
        await controller.ApplyButtonMappingsAsync(device, 5, Mappings(bindings), macros: bindings);

        string payload = "41".PadRight(40, '0') + "0200048504".PadRight(202, '0');
        Assert.That(writes, Is.EqualTo(new[]
        {
            "0C040505", "wait 400",
            "0981200100000001" + payload, "wait 400",
            "0981230200000001" + payload, "wait 400",
            "084D05" +
            "0200000300000400000600001200230D00001200200F00000800001000000A0000090000" +
            "0200000300000400000600000500000D00000E00000F00000800001000000A0000090000" +
            "0000", "wait 400", "dispose"
        }));
    }

    [Test]
    public void FailedDefinitionAbortsBeforeButtonTable()
    {
        List<string> writes = [];
        CobraLightingController controller = new(_ => new RecordingConnection(writes) { FailReportId = 9 },
            (_, _) => Task.CompletedTask);
        Dictionary<ButtonRegion, CobraMacroBinding> bindings = new() { [ButtonRegion.Right] = new(tap) };
        Assert.ThrowsAsync<IOException>(() =>
            controller.ApplyButtonMappingsAsync(device, 1, Mappings(bindings), macros: bindings));
        Assert.That(writes, Has.Count.EqualTo(3));
        Assert.That(writes[0], Is.EqualTo("0C040105"));
        Assert.That(writes[1], Does.StartWith("098102"));
        Assert.That(writes[2], Is.EqualTo("dispose"));
    }

    private static CobraMacro RepeatedTap(int steps, int extensions, ushort delay = 400) =>
        new("Test", Enumerable.Range(0, steps).Select(index =>
            new CobraMacroStep(4, index % 2 == 0, index < extensions ? delay : (ushort)0)).ToArray());

    private static Dictionary<ButtonRegion, ButtonAction> Mappings(Dictionary<ButtonRegion, CobraMacroBinding> bindings) =>
        Enum.GetValues<ButtonRegion>().ToDictionary(button => button,
            button => bindings.ContainsKey(button) ? ButtonAction.Macro : ButtonAction.Default);
}
