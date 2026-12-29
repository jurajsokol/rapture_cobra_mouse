namespace Nightblade.Device;

public interface INightbladeDeviceService
{
    Task<NightbladeDeviceInfo?> ReadInfoAsync(CancellationToken cancellationToken = default);
    Task<bool> ApplyGamingModeAsync(NightbladeGamingModeSettings settings, CancellationToken cancellationToken = default);
    Task<bool> ApplyLightingAsync(NightbladeLightingSettings settings, CancellationToken cancellationToken = default);
    Task<bool> SynchronizeLightingAsync(CancellationToken cancellationToken = default);
}
