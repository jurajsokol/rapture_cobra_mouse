namespace Rapture.Core;

public static class CobraButtonMappingProtocol
{
    private const byte reportId = 0x08;
    private const int reportLength = 77;
    private const int headerLength = 3;
    private const int assignmentLength = 3;
    private const byte leftClick = 0x02;

    // The full table has 24 entries. Keep the vendor defaults for the slots that this editor does not expose.
    private static ReadOnlySpan<byte> FactoryOperations =>
    [
        0x02, 0x03, 0x04, 0x06, 0x05, 0x0d, 0x0e, 0x0f, 0x08, 0x10, 0x0a, 0x09,
        0x02, 0x03, 0x04, 0x06, 0x05, 0x0d, 0x0e, 0x0f, 0x08, 0x10, 0x0a, 0x09
    ];

    private static readonly ButtonRegion[] editableButtons = Enum.GetValues<ButtonRegion>();

    public static bool IsLeftClick(ButtonRegion button, ButtonAction action) =>
        GetOperation(ButtonSlot(button), action) == leftClick;

    public static byte[] CreateReport(int profile, IReadOnlyDictionary<ButtonRegion, ButtonAction> mappings,
        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding>? macros = null)
    {
        CobraLightingSettings.ValidateProfile(profile);
        ArgumentNullException.ThrowIfNull(mappings);
        if (mappings.Count != editableButtons.Length)
        {
            throw new ArgumentException("Supply an assignment for each of the seven mouse buttons.", nameof(mappings));
        }

        byte[] report = new byte[reportLength];
        report[0] = reportId;
        report[1] = reportLength;
        report[2] = (byte)profile;
        for (int slot = 0; slot < FactoryOperations.Length; slot++)
        {
            report[AssignmentOffset(slot)] = FactoryOperations[slot];
        }

        if ((macros?.Count ?? 0) != mappings.Values.Count(action => action == ButtonAction.Macro))
        {
            throw new ArgumentException("Supply one macro per macro assignment.", nameof(macros));
        }
        bool hasLeftClick = false;
        foreach (ButtonRegion button in editableButtons)
        {
            if (!mappings.TryGetValue(button, out ButtonAction action))
            {
                throw new ArgumentException($"The assignment for {button} is missing.", nameof(mappings));
            }
            int slot = ButtonSlot(button);
            byte operation = GetOperation(slot, action);
            report[AssignmentOffset(slot)] = operation;
            if (action == ButtonAction.Macro)
            {
                if (macros?.ContainsKey(button) != true)
                {
                    throw new ArgumentException("Missing macro assignment.", nameof(macros));
                }
                report[AssignmentOffset(slot) + 2] = CobraMacroProtocol.AssignmentId(profile, button);
            }
            hasLeftClick |= operation == leftClick;
        }
        if (!hasLeftClick)
        {
            throw new ArgumentException("At least one programmable button must perform a left click.", nameof(mappings));
        }
        return report;
    }

    private static int AssignmentOffset(int slot) => headerLength + assignmentLength * slot;

    private static int ButtonSlot(ButtonRegion button) => button switch
    {
        ButtonRegion.Left => 0,
        ButtonRegion.Right => 1,
        ButtonRegion.Wheel => 2,
        ButtonRegion.Front => 3,
        ButtonRegion.Rear => 4,
        ButtonRegion.Upper => 6,
        ButtonRegion.Lower => 7,
        _ => throw new ArgumentOutOfRangeException(nameof(button))
    };

    private static byte GetOperation(int slot, ButtonAction action) => action switch
    {
        ButtonAction.Default => FactoryOperations[slot],
        ButtonAction.LeftClick => leftClick,
        ButtonAction.RightClick => 0x03,
        ButtonAction.MiddleClick => 0x04,
        ButtonAction.Back => 0x05,
        ButtonAction.Forward => 0x06,
        ButtonAction.DpiUp => 0x0e,
        ButtonAction.DpiDown => 0x0f,
        ButtonAction.Macro => 0x12,
        ButtonAction.Disabled => 0x01,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
}
