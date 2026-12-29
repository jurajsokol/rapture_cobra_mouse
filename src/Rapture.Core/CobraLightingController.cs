namespace Rapture.Core;

/// <summary>Serializes profile switches and settings updates on the configuration interface.</summary>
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

    public Task SwitchProfileAsync(CobraDeviceInfo device, int profile, CancellationToken cancellationToken = default)
    {
        if (!device.SupportsProfileSwitch)
        {
            throw new NotSupportedException("Profile switching is currently available on the FA60 connection.");
        }

        CobraLightingSettings.ValidateProfile(profile);
        // The vendor profile picker sends the preparation report by itself.
        return ApplySettingsAsync(device, profile, [], cancellationToken);
    }

    public async Task ApplyLightingAsync(CobraDeviceInfo device, CobraLightingSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!device.SupportsCapturedLighting)
        {
            throw new NotSupportedException("Lighting is currently supported on the captured FA60 connection.");
        }

        await ApplySettingsAsync(device, settings.Profile, [CobraLightingProtocol.CreateLightingReport(settings)],
            cancellationToken).ConfigureAwait(false);
    }

    public Task ApplyPollingRateAsync(CobraDeviceInfo device, int profile, int rateHz,
        CancellationToken cancellationToken = default)
    {
        if (!device.SupportsPollingRate)
        {
            throw new NotSupportedException("Polling rate control is currently available on the FA60 connection.");
        }

        return ApplyPerformanceAsync(device, profile, null, rateHz, cancellationToken);
    }

    public Task ApplyPerformanceAsync(CobraDeviceInfo device, int profile, IReadOnlyList<int>? dpiStages, int? rateHz,
        CancellationToken cancellationToken = default, IReadOnlyList<RgbColor>? stageColors = null,
        byte enabledStageMask = CobraDpiProtocol.DefaultEnabledStageMask)
    {
        if (dpiStages is null && (stageColors is not null || enabledStageMask != CobraDpiProtocol.DefaultEnabledStageMask))
        {
            throw new ArgumentException("Stage colors and enable flags require DPI values.", nameof(dpiStages));
        }
        if ((dpiStages is not null && !device.SupportsDpi) || (rateHz.HasValue && !device.SupportsPollingRate))
        {
            throw new NotSupportedException("Performance settings are currently available on the FA60 connection.");
        }

        List<byte[]> reports = new(2);
        if (dpiStages is not null)
        {
            reports.Add(CobraDpiProtocol.CreateReport(profile, dpiStages, stageColors, enabledStageMask));
        }
        if (rateHz is int rate)
        {
            reports.Add(CobraPollingRateProtocol.CreateReport(profile, rate));
        }
        if (reports.Count == 0)
        {
            throw new ArgumentException("Choose DPI stages or a polling rate to apply.");
        }
        return ApplySettingsAsync(device, profile, reports, cancellationToken);
    }

    public Task ApplyButtonMappingsAsync(CobraDeviceInfo device, int profile,
        IReadOnlyDictionary<ButtonRegion, ButtonAction> mappings, CancellationToken cancellationToken = default,
        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding>? macros = null)
    {
        if (!device.SupportsButtonMapping)
        {
            throw new NotSupportedException("Button mapping is currently available on the FA60 connection.");
        }

        byte[] mapping = CobraButtonMappingProtocol.CreateReport(profile, mappings, macros);
        List<byte[]> reports = [];
        if (macros is not null)
        {
            foreach ((ButtonRegion button, CobraMacroBinding binding) in macros.OrderBy(pair => pair.Key))
            {
                reports.Add(CobraMacroProtocol.CreateReport(CobraMacroProtocol.AssignmentId(profile, button), binding));
            }
        }
        reports.Add(mapping);
        return ApplySettingsAsync(device, profile, reports, cancellationToken);
    }

    private async Task ApplySettingsAsync(CobraDeviceInfo device, int profile, IReadOnlyList<byte[]> reports,
        CancellationToken cancellationToken)
    {
        await updates.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using IFeatureReportConnection connection = openConnection(device);
                cancellationToken.ThrowIfCancellationRequested();
                connection.SetFeature(CobraLightingProtocol.CreatePreparationReport(profile));

                // Once the first report is sent, complete the sequence even if the UI
                // closes. Cancellation is honored before starting or while queued.
                await reportDelay(CobraLightingProtocol.ReportDelay, CancellationToken.None)
                    .ConfigureAwait(false);
                foreach (byte[] report in reports)
                {
                    connection.SetFeature(report);
                    await reportDelay(CobraLightingProtocol.ReportDelay, CancellationToken.None)
                        .ConfigureAwait(false);
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            updates.Release();
        }
    }
}
