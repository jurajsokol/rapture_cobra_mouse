namespace Rapture.Core;

public interface ICobraDeviceService
{
    Task<CobraDiscovery> DiscoverAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<CobraBatteryStatus> WatchBatteryAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default);
    Task ApplyColorAsync(CobraDeviceInfo device, RgbColor color,
        CancellationToken cancellationToken = default);
}
