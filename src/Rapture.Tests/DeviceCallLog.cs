using Rapture.Core;

namespace Rapture.Tests;

// Records the settings calls made by the view models, in order.
internal sealed class DeviceCallLog
{
    public List<string> Calls { get; } = [];

    public List<CobraLightingSettings> Lighting { get; } = [];

    public List<(int Profile, IReadOnlyList<int>? DpiStages, int? RateHz)> Performance { get; } = [];

    public List<(CobraDeviceInfo Device, int Profile, IReadOnlyDictionary<ButtonRegion, ButtonAction> Mapping,
        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding> Macros)> ButtonMappings
        { get; } = [];

    public Exception? LightingFailure { get; set; }

    public Exception? PerformanceFailure { get; set; }

    public Exception? ButtonMappingFailure { get; set; }

    public StubCobraDeviceService CreateService() => new()
    {
        ApplyLighting = (_, settings, _) =>
        {
            Calls.Add("lighting");
            Lighting.Add(settings);
            return LightingFailure is null ? Task.CompletedTask : Task.FromException(LightingFailure);
        },
        ApplyPerformance = (_, profile, dpiStages, rateHz, _) =>
        {
            Calls.Add("performance");
            Performance.Add((profile, dpiStages?.ToArray(), rateHz));
            return PerformanceFailure is null ? Task.CompletedTask : Task.FromException(PerformanceFailure);
        },
        ApplyButtonMappings = (device, profile, mappings, macros, _) =>
        {
            Calls.Add("mapping");
            ButtonMappings.Add((device, profile, new Dictionary<ButtonRegion, ButtonAction>(mappings),
                macros?.ToDictionary() ?? new Dictionary<ButtonRegion, CobraMacroBinding>()));
            return ButtonMappingFailure is null ? Task.CompletedTask : Task.FromException(ButtonMappingFailure);
        }
    };
}
