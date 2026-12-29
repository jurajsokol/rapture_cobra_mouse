namespace Rapture.Core;

public interface ICobraDeviceService
{
    Task<CobraDiscovery> DiscoverAsync(CancellationToken cancellationToken = default);
    IAsyncEnumerable<CobraBatteryStatus> WatchBatteryAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default);
    IAsyncEnumerable<CobraDeviceStatus> WatchDeviceAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default);
    Task SwitchProfileAsync(CobraDeviceInfo device, int profile, CancellationToken cancellationToken = default);
    Task ApplyColorAsync(CobraDeviceInfo device, RgbColor color,
        CancellationToken cancellationToken = default);
    Task ApplyLightingAsync(CobraDeviceInfo device, CobraLightingSettings settings,
        CancellationToken cancellationToken = default);
    Task ApplyPollingRateAsync(CobraDeviceInfo device, int profile, int rateHz,
        CancellationToken cancellationToken = default);
    Task ApplyPerformanceAsync(CobraDeviceInfo device, int profile, IReadOnlyList<int>? dpiStages, int? rateHz,
        CancellationToken cancellationToken = default, IReadOnlyList<RgbColor>? stageColors = null,
        byte enabledStageMask = CobraDpiProtocol.DefaultEnabledStageMask);
    Task ApplyButtonMappingsAsync(CobraDeviceInfo device, int profile, IReadOnlyDictionary<ButtonRegion, ButtonAction> mappings,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding>? macros = null);
}
