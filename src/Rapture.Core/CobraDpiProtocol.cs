namespace Rapture.Core;

public static class CobraDpiProtocol
{
    public const int MinimumDpi = 100;
    public const int MaximumDpi = 10000;
    public const int HighRangeThreshold = 5000;
    public const int DefaultStartingStage = 3;
    public const int DefaultEnabledStageCount = 5;
    public const int StageCount = 8;
    public const byte DefaultEnabledStageMask = (1 << DefaultEnabledStageCount) - 1;
    public static IReadOnlyList<int> DefaultStages { get; } = Array.AsReadOnly<int>(
        [800, 1200, 2000, 3200, 5000, 5000, 5000, 5000]);
    public static IReadOnlyList<RgbColor> DefaultStageColors { get; } = Array.AsReadOnly<RgbColor>(
    [
        new(255, 0, 0), new(0, 255, 0), new(0, 0, 255), new(255, 0, 255), new(0, 255, 255),
        new(255, 0, 255), new(255, 128, 0), new(255, 255, 255)
    ]);

    // Sensitivity codes used by the vendor's DPI report for both axes.
    private static readonly byte[] sensitivityCodes =
    [
        4, 4, 6, 8, 11, 13, 15, 18, 20, 22,
        25, 27, 29, 32, 34, 36, 39, 41, 43, 46,
        48, 50, 52, 55, 57, 59, 62, 64, 66, 69,
        71, 73, 76, 78, 80, 83, 85, 87, 90, 92,
        94, 97, 99, 101, 104, 106, 108, 111, 113, 115
    ];

    public static byte[] CreateReport(int profile, IReadOnlyList<int> stages,
        IReadOnlyList<RgbColor>? stageColors = null, byte enabledStageMask = DefaultEnabledStageMask)
    {
        CobraLightingSettings.ValidateProfile(profile);
        ArgumentNullException.ThrowIfNull(stages);
        if (stages.Count is not (DefaultEnabledStageCount or StageCount))
        {
            throw new ArgumentException("Provide five or eight DPI stages.", nameof(stages));
        }
        if (stageColors is not null && stageColors.Count != stages.Count)
        {
            throw new ArgumentException("Provide one wheel color for each DPI stage.", nameof(stageColors));
        }

        if ((enabledStageMask & (1 << (DefaultStartingStage - 1))) == 0)
        {
            throw new ArgumentException("The starting DPI stage must be enabled.", nameof(enabledStageMask));
        }

        byte[] report = new byte[50];
        report[0] = 0x04;
        report[1] = 0x32;
        report[2] = (byte)profile;
        report[3] = report[4] = StageCount;
        report[5] = enabledStageMask;
        report[24] = DefaultStartingStage;
        report[49] = 3;
        byte highRangeMask = 0;
        // Five-stage callers use the vendor defaults for the remaining slots.
        for (int index = 0; index < StageCount; index++)
        {
            int dpi = index < stages.Count ? stages[index] : DefaultStages[index];
            if (dpi is < MinimumDpi or > MaximumDpi || dpi % 100 != 0 ||
                (dpi > HighRangeThreshold && dpi % 200 != 0))
            {
                throw new ArgumentOutOfRangeException(nameof(stages), dpi,
                    "Use 100 DPI steps through 5000, then 200 DPI steps through 10000.");
            }

            int codeIndex = dpi / 100 - 1;
            if (dpi > HighRangeThreshold)
            {
                codeIndex = dpi / 200 - 1;
                highRangeMask |= (byte)(1 << index);
            }
            report[8 + index] = report[16 + index] = sensitivityCodes[codeIndex];
            RgbColor color = stageColors is not null && index < stageColors.Count
                ? stageColors[index]
                : DefaultStageColors[index];
            int colorOffset = 25 + index * 3;
            report[colorOffset] = color.Red;
            report[colorOffset + 1] = color.Green;
            report[colorOffset + 2] = color.Blue;
        }
        report[6] = report[7] = highRangeMask;
        return report;
    }
}
