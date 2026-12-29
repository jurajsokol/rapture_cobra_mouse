using Rapture.Core;
using System.Runtime.CompilerServices;

namespace Rapture.Tests;

internal sealed class StubCobraDeviceService : ICobraDeviceService
{
    public Func<CancellationToken, Task<CobraDiscovery>> Discover { get; set; } =
        _ => Task.FromResult(new CobraDiscovery([], []));

    public Func<CobraDeviceInfo, RgbColor, CancellationToken, Task> Apply { get; set; } =
        (_, _, _) => Task.CompletedTask;

    public Func<CobraDeviceInfo, CobraLightingSettings, CancellationToken, Task>? ApplyLighting { get; set; }
    public Func<CobraDeviceInfo, int, CancellationToken, Task> SwitchProfile { get; set; } =
        (_, _, _) => Task.CompletedTask;

    public Func<CobraDeviceInfo, int, IReadOnlyList<int>?, int?, CancellationToken, Task> ApplyPerformance { get; set; } =
        (_, _, _, _, _) => Task.CompletedTask;
    public Func<CobraDeviceInfo, int, IReadOnlyList<int>?, int?, IReadOnlyList<RgbColor>?, byte, CancellationToken, Task>?
        ApplyPerformanceWithColors { get; set; }
    public Func<CobraDeviceInfo, int, IReadOnlyDictionary<ButtonRegion, ButtonAction>,
        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding>?, CancellationToken, Task>
        ApplyButtonMappings { get; set; } = (_, _, _, _, _) => Task.CompletedTask;

    public Task<CobraDiscovery> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Discover(cancellationToken);

    public Func<CobraDeviceInfo, CancellationToken, IAsyncEnumerable<CobraBatteryStatus>> WatchBattery
        { get; set; } = (_, token) => WaitForBatteryAsync(token);
    public Func<CobraDeviceInfo, CancellationToken, IAsyncEnumerable<CobraDeviceStatus>>? WatchDevice { get; set; }

    public IAsyncEnumerable<CobraBatteryStatus> WatchBatteryAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default) => WatchBattery(device, cancellationToken);

    public IAsyncEnumerable<CobraDeviceStatus> WatchDeviceAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default) =>
        WatchDevice?.Invoke(device, cancellationToken) ?? WrapBatteryAsync(device, cancellationToken);

    private async IAsyncEnumerable<CobraDeviceStatus> WrapBatteryAsync(CobraDeviceInfo device,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (CobraBatteryStatus battery in WatchBatteryAsync(device, cancellationToken))
        {
            yield return new CobraDeviceStatus(Battery: battery);
        }
    }

    public Task SwitchProfileAsync(CobraDeviceInfo device, int profile, CancellationToken cancellationToken = default) =>
        SwitchProfile(device, profile, cancellationToken);

    private static async IAsyncEnumerable<CobraBatteryStatus> WaitForBatteryAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        yield break;
    }

    public Task ApplyColorAsync(CobraDeviceInfo device, RgbColor color,
        CancellationToken cancellationToken = default) =>
        Apply(device, color, cancellationToken);

    public Task ApplyLightingAsync(CobraDeviceInfo device, CobraLightingSettings settings,
        CancellationToken cancellationToken = default) =>
        ApplyLighting?.Invoke(device, settings, cancellationToken) ?? Apply(device, settings.Color, cancellationToken);

    public Task ApplyPollingRateAsync(CobraDeviceInfo device, int profile, int rateHz,
        CancellationToken cancellationToken = default) =>
        ApplyPerformanceAsync(device, profile, null, rateHz, cancellationToken);

    public Task ApplyPerformanceAsync(CobraDeviceInfo device, int profile, IReadOnlyList<int>? dpiStages, int? rateHz,
        CancellationToken cancellationToken = default, IReadOnlyList<RgbColor>? stageColors = null,
        byte enabledStageMask = CobraDpiProtocol.DefaultEnabledStageMask) =>
        ApplyPerformanceWithColors?.Invoke(device, profile, dpiStages, rateHz, stageColors, enabledStageMask, cancellationToken) ??
        ApplyPerformance(device, profile, dpiStages, rateHz, cancellationToken);

    public Task ApplyButtonMappingsAsync(CobraDeviceInfo device, int profile,
        IReadOnlyDictionary<ButtonRegion, ButtonAction> mappings, CancellationToken cancellationToken = default,
        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding>? macros = null) =>
        ApplyButtonMappings(device, profile, mappings, macros, cancellationToken);
}
