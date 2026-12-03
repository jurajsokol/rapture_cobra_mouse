namespace Rapture.Core;

/// <summary>Serializes entire update pairs, with transport supplied by the caller.</summary>
public sealed class CobraLightingController(
    Func<CobraDeviceInfo, IFeatureReportConnection> openConnection,
    Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    private readonly SemaphoreSlim updates = new(1, 1);
    private readonly Func<TimeSpan, CancellationToken, Task> reportDelay = delay ?? Task.Delay;

    public Task ApplyAsync(CobraDeviceInfo device, RgbColor color,
        CancellationToken cancellationToken = default) =>
        ApplyLightingAsync(device, new CobraLightingSettings(CobraLightingMode.Breathing, color),
            cancellationToken);

    public async Task ApplyLightingAsync(CobraDeviceInfo device, CobraLightingSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!device.SupportsCapturedLighting)
        {
            throw new NotSupportedException("Lighting is currently supported on the captured FA60 connection.");
        }

        await updates.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using IFeatureReportConnection connection = openConnection(device);
                cancellationToken.ThrowIfCancellationRequested();
                connection.SetFeature(CobraLightingProtocol.CreatePreparationReport(settings.Profile));

                // Once the first report is sent, complete its pair even if the UI
                // closes. Cancellation is honored before starting or while queued.
                await reportDelay(CobraLightingProtocol.ReportDelay, CancellationToken.None)
                    .ConfigureAwait(false);
                connection.SetFeature(CobraLightingProtocol.CreateLightingReport(settings));
                await reportDelay(CobraLightingProtocol.ReportDelay, CancellationToken.None)
                    .ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            updates.Release();
        }
    }
}
