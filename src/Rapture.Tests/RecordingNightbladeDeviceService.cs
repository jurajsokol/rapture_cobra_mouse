using Nightblade.Device;

namespace Rapture.Tests;

internal sealed class RecordingNightbladeDeviceService : INightbladeDeviceService
{
    public List<NightbladeGamingModeSettings> Writes { get; } = new();
    public bool Connected { get; set; } = true;

    public Task<bool> ApplyGamingModeAsync(NightbladeGamingModeSettings settings,
        CancellationToken cancellationToken = default)
    {
        Writes.Add(settings);
        return Task.FromResult(Connected);
    }

    public Task<NightbladeDeviceInfo?> ReadInfoAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> ApplyLightingAsync(NightbladeLightingSettings settings,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<bool> SynchronizeLightingAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
