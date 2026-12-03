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

    public Task<CobraDiscovery> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Discover(cancellationToken);

    public Func<CobraDeviceInfo, CancellationToken, IAsyncEnumerable<CobraBatteryStatus>> WatchBattery
        { get; set; } = (_, token) => WaitForBatteryAsync(token);

    public IAsyncEnumerable<CobraBatteryStatus> WatchBatteryAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default) => WatchBattery(device, cancellationToken);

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
}
