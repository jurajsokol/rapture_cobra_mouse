using Rapture.Core;

namespace Rapture.Tests;

// Records every lighting and performance call a view model makes, in order.
internal sealed class DeviceCallLog
{
    public List<string> Calls { get; } = [];

    public List<CobraLightingSettings> Lighting { get; } = [];

    public List<(int Profile, IReadOnlyList<int>? DpiStages, int? RateHz)> Performance { get; } = [];

    public Exception? LightingFailure { get; set; }

    public Exception? PerformanceFailure { get; set; }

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
        }
    };
}
