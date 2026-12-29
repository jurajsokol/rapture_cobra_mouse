using HidSharp;
using HidSharp.Reports;
using Rapture.Core;

namespace Rapture.Hid;

public sealed class HidCobraDeviceService : ICobraDeviceService
{
    private readonly CobraLightingController settingsController;
    private readonly CobraBatteryMonitor battery;

    public HidCobraDeviceService()
    {
        settingsController = new(OpenConnection);
        battery = new(OpenBatteryConnection);
    }

    public Task<CobraDiscovery> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            List<CobraDeviceInfo> devices = new List<CobraDeviceInfo>();
            List<string> warnings = new List<string>();
            foreach (HidDevice device in DeviceList.Local.GetHidDevices(CobraDeviceInfo.VendorId)
                         .Where(d => d.ProductID is 0xfa60 or 0xfa61))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    CobraDeviceInfo? info = InspectConfigurationCollection(device);
                    if (info is not null)
                    {
                        devices.Add(info);
                    }
                }
                catch (Exception exception) when (exception is IOException or
                           UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
                {
                    warnings.Add($"Could not inspect {device.ProductID:X4}: {exception.Message}");
                }
            }

            return new CobraDiscovery(devices.OrderByDescending(d => d.SupportsCapturedLighting)
                .ThenBy(d => d.DevicePath, StringComparer.Ordinal).ToArray(), warnings);
        }, cancellationToken);

    public Task ApplyColorAsync(CobraDeviceInfo device, RgbColor color,
        CancellationToken cancellationToken = default) =>
        settingsController.ApplyAsync(device, color, cancellationToken);

    public Task ApplyLightingAsync(CobraDeviceInfo device, CobraLightingSettings settings,
        CancellationToken cancellationToken = default) =>
        settingsController.ApplyLightingAsync(device, settings, cancellationToken);

    public Task ApplyPollingRateAsync(CobraDeviceInfo device, int profile, int rateHz,
        CancellationToken cancellationToken = default) =>
        settingsController.ApplyPollingRateAsync(device, profile, rateHz, cancellationToken);

    public Task ApplyPerformanceAsync(CobraDeviceInfo device, int profile, IReadOnlyList<int>? dpiStages, int? rateHz,
        CancellationToken cancellationToken = default, IReadOnlyList<RgbColor>? stageColors = null,
        byte enabledStageMask = CobraDpiProtocol.DefaultEnabledStageMask) =>
        settingsController.ApplyPerformanceAsync(device, profile, dpiStages, rateHz, cancellationToken, stageColors,
            enabledStageMask);

    public IAsyncEnumerable<CobraBatteryStatus> WatchBatteryAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default) => battery.WatchAsync(device, cancellationToken);

    public Task ApplyButtonMappingsAsync(CobraDeviceInfo device, int profile,
        IReadOnlyDictionary<ButtonRegion, ButtonAction> mappings, CancellationToken cancellationToken = default,
        IReadOnlyDictionary<ButtonRegion, CobraMacroBinding>? macros = null) =>
        settingsController.ApplyButtonMappingsAsync(device, profile, mappings, cancellationToken, macros);

    public IAsyncEnumerable<CobraDeviceStatus> WatchDeviceAsync(CobraDeviceInfo device,
        CancellationToken cancellationToken = default) => battery.WatchDeviceAsync(device, cancellationToken);

    public Task SwitchProfileAsync(CobraDeviceInfo device, int profile, CancellationToken cancellationToken = default) =>
        settingsController.SwitchProfileAsync(device, profile, cancellationToken);

    private static IInputReportConnection OpenBatteryConnection(CobraDeviceInfo expected)
    {
        if (expected.ProductId is not (0xfa60 or 0xfa61))
        {
            throw new NotSupportedException("Battery monitoring requires a Cobra configuration interface.");
        }

        HidDevice[] candidates = DeviceList.Local.GetHidDevices(CobraDeviceInfo.VendorId,
            expected.ProductId).ToArray();
        HidDevice configuration = candidates.FirstOrDefault(d =>
            string.Equals(d.DevicePath, expected.DevicePath, StringComparison.Ordinal))
            ?? throw new IOException("The selected mouse was disconnected. Refresh devices and try again.");
        if (InspectConfigurationCollection(configuration) != expected)
        {
            throw new IOException("The selected configuration interface changed. Refresh devices and try again.");
        }

        HidDevice[] monitors = candidates.Where(d =>
            HidCollectionIdentity.Matches(expected.DevicePath, d.DevicePath) &&
            d.GetMaxInputReportLength() == CobraBatteryProtocol.ReportLength &&
            d.GetReportDescriptor().DeviceItems.Any(item =>
                item.Usages.GetAllValues().Contains(0x000a0000u))).ToArray();
        if (monitors.Length != 1)
        {
            throw new IOException("Could not identify one battery monitoring collection for the selected mouse.");
        }

        HidStream stream = monitors[0].Open();
        stream.ReadTimeout = 1000;
        return new HidInputReportConnection(stream);
    }

    private static CobraDeviceInfo? InspectConfigurationCollection(HidDevice device)
    {
        int featureLength = device.GetMaxFeatureReportLength();
        if (featureLength == 0)
        { 
            return null;
        }

        // Windows exposes each top-level collection separately; Linux exposes the
        // interface through hidraw. Match the configuration usage in both cases.
        ReportDescriptor descriptor = device.GetReportDescriptor();
        if (!descriptor.DeviceItems.Any(item => item.Usages.GetAllValues().Contains(0x000b0000u)))
        { 
            return null;
        }

        return new(device.DevicePath, device.ProductID, device.ReleaseNumberBcd, featureLength);
    }

    private static IFeatureReportConnection OpenConnection(CobraDeviceInfo expected)
    {
        HidDevice device = DeviceList.Local.GetHidDevices(CobraDeviceInfo.VendorId, expected.ProductId)
            .FirstOrDefault(d => string.Equals(d.DevicePath, expected.DevicePath, StringComparison.Ordinal))
            ?? throw new IOException("The selected mouse was disconnected. Refresh devices and try again.");

        CobraDeviceInfo? actual = InspectConfigurationCollection(device);

        if (actual is null || !actual.SupportsCapturedLighting || actual != expected)
        { 
            throw new IOException("The selected configuration interface changed. Refresh devices and try again.");
        }

        HidStream stream = device.Open();
        stream.WriteTimeout = 3000;
        return new HidFeatureReportConnection(stream);
    }

}
