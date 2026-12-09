using NUnit.Framework;
using Rapture.Core;

namespace Rapture.Tests;

public class CobraButtonMappingTests
{
    private static readonly CobraDeviceInfo device = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task SendsPreparationAndAllTwentyFourAssignmentsForTheSelectedProfile()
    {
        List<string> writes = [];
        CobraLightingController controller = new(_ => new RecordingConnection(writes),
            (_, _) => Task.CompletedTask);
        Dictionary<ButtonRegion, ButtonAction> mappings = DefaultMappings();
        mappings[ButtonRegion.Left] = ButtonAction.Disabled;
        mappings[ButtonRegion.Rear] = ButtonAction.LeftClick;
        mappings[ButtonRegion.Upper] = ButtonAction.DpiDown;
        mappings[ButtonRegion.Lower] = ButtonAction.DpiUp;

        await controller.ApplyButtonMappingsAsync(device, 3, mappings);

        Assert.That(writes, Is.EqualTo(new[]
        {
            "0C040305",
            "084D03" +
            "0100000300000400000600000200000D00000F00000E00000800001000000A0000090000" +
            "0200000300000400000600000500000D00000E00000F00000800001000000A0000090000" +
            "0000",
            "dispose"
        }));
    }

    [Test]
    public void RejectsMappingsWithoutAnEditableLeftClickBeforeOpeningTheDevice()
    {
        CobraLightingController controller = new(_ => throw new AssertionException("Opened the HID connection."));
        Dictionary<ButtonRegion, ButtonAction> mappings = DefaultMappings();
        mappings[ButtonRegion.Left] = ButtonAction.RightClick;

        Assert.That(() => controller.ApplyButtonMappingsAsync(device, 1, mappings),
            Throws.ArgumentException.With.Message.Contains("left click"));
    }

    private static Dictionary<ButtonRegion, ButtonAction> DefaultMappings() =>
        Enum.GetValues<ButtonRegion>().ToDictionary(button => button, _ => ButtonAction.Default);
}
