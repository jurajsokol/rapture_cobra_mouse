using HidSharp;
using HidSharp.Reports;
using Rapture.Core;

namespace Rapture.Hid;

public sealed class HidCobraDeviceService : ICobraDeviceService
{
    private readonly CobraLightingController lighting;

    public HidCobraDeviceService() => lighting = new(OpenConnection);

    public Task<CobraDiscovery> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            List<CobraDeviceInfo> devices = new List<CobraDeviceInfo>();
            List<string> warnings = new List<string>();
            foreach (var device in DeviceList.Local.GetHidDevices(CobraDeviceInfo.VendorId)
                         .Where(d => d.ProductID is 0xfa60 or 0xfa61))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    CobraDeviceInfo? info = InspectConfigurationCollection(device);
                    if (info is not null)
                        devices.Add(info);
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
        lighting.ApplyAsync(device, color, cancellationToken);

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
