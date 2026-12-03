using Rapture.Core;

namespace Rapture.Tests;

internal sealed class StubCobraDeviceService : ICobraDeviceService
{
    public Func<CancellationToken, Task<CobraDiscovery>> Discover { get; set; } =
        _ => Task.FromResult(new CobraDiscovery([], []));

    public Func<CobraDeviceInfo, RgbColor, CancellationToken, Task> Apply { get; set; } =
        (_, _, _) => Task.CompletedTask;

    public Task<CobraDiscovery> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Discover(cancellationToken);

    public Task ApplyColorAsync(CobraDeviceInfo device, RgbColor color,
        CancellationToken cancellationToken = default) =>
        Apply(device, color, cancellationToken);
}
