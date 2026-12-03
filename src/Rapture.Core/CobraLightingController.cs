namespace Rapture.Core;

/// <summary>Serializes entire update pairs, with transport supplied by the caller.</summary>
public sealed class CobraLightingController(
    Func<CobraDeviceInfo, IFeatureReportConnection> openConnection,
    Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    private readonly SemaphoreSlim updates = new(1, 1);
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    public async Task ApplyAsync(CobraDeviceInfo device, RgbColor color,
        CancellationToken cancellationToken = default)
    {
        if (!device.SupportsCapturedLighting)
            throw new NotSupportedException("Lighting is currently supported on the captured FA60 connection.");

        await updates.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using IFeatureReportConnection connection = openConnection(device);
                cancellationToken.ThrowIfCancellationRequested();
                connection.SetFeature(CobraLightingProtocol.CreatePreparationReport());

                // Once the first report is sent, complete its pair even if the UI
                // closes. Cancellation is honored before starting or while queued.
                await _delay(CobraLightingProtocol.ReportDelay, CancellationToken.None)
                    .ConfigureAwait(false);
                connection.SetFeature(CobraLightingProtocol.CreateLightingReport(color));
                await _delay(CobraLightingProtocol.ReportDelay, CancellationToken.None)
                    .ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            updates.Release();
        }
    }
}
