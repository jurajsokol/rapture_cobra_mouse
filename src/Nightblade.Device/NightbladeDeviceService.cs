using HidSharp;
using HidSharp.Reports;

namespace Nightblade.Device;

public sealed class NightbladeDeviceService : INightbladeDeviceService
{
    private readonly SemaphoreSlim deviceLock = new(1);

    public Task<NightbladeDeviceInfo?> ReadInfoAsync(CancellationToken cancellationToken = default) =>
        WithDeviceAsync<NightbladeDeviceInfo?>(async connection =>
            await NightbladeInfoProtocol.ReadAsync(connection, cancellationToken).ConfigureAwait(false),
            missingDeviceResult: null, cancellationToken);

    public Task<bool> ApplyGamingModeAsync(NightbladeGamingModeSettings settings,
        CancellationToken cancellationToken = default) =>
        WithDeviceAsync(async connection =>
        {
            await NightbladeGamingModeProtocol.WriteAsync(connection, settings, cancellationToken).ConfigureAwait(false);
            return true;
        }, missingDeviceResult: false, cancellationToken);

    public Task<bool> ApplyLightingAsync(NightbladeLightingSettings settings, CancellationToken cancellationToken = default)
    {
        byte[] payload = NightbladeLightingProtocol.Encode(settings);
        return WithDeviceAsync(async connection =>
        {
            await NightbladeLightingProtocol.WriteAsync(connection, payload, cancellationToken).ConfigureAwait(false);
            return true;
        }, missingDeviceResult: false, cancellationToken);
    }

    public Task<bool> SynchronizeLightingAsync(CancellationToken cancellationToken = default) =>
        WithDeviceAsync(async connection =>
        {
            await NightbladeLightingProtocol.SynchronizeAsync(connection, cancellationToken).ConfigureAwait(false);
            return true;
        }, missingDeviceResult: false, cancellationToken);

    private Task<T> WithDeviceAsync<T>(Func<INightbladeFeatureConnection, Task<T>> operation, T missingDeviceResult,
        CancellationToken cancellationToken) =>
        Task.Run(async () =>
        {
            await deviceLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                HidDevice[] devices = DeviceList.Local.GetHidDevices(NightbladeInfoProtocol.VendorId,
                    NightbladeInfoProtocol.ProductId).Where(IsConfigurationCollection).ToArray();
                if (devices.Length == 0)
                {
                    return missingDeviceResult;
                }

                if (devices.Length > 1)
                {
                    throw new IOException("More than one GK600 configuration interface was found. Connect one keyboard and try again.");
                }

                cancellationToken.ThrowIfCancellationRequested();
                using INightbladeFeatureConnection connection = OperatingSystem.IsWindows()
                    ? new WindowsNightbladeFeatureConnection(devices[0].DevicePath)
                    : new HidSharpFeatureConnection(devices[0].Open());
                return await operation(connection).ConfigureAwait(false);
            }
            finally
            {
                deviceLock.Release();
            }
        }, cancellationToken);

    private static bool IsConfigurationCollection(HidDevice device)
    {
        if (device.ReleaseNumberBcd != NightbladeInfoProtocol.SupportedRevision ||
            (OperatingSystem.IsWindows() && !device.DevicePath.Contains("&mi_00#", StringComparison.OrdinalIgnoreCase)) ||
            device.GetMaxFeatureReportLength() != NightbladeFeatureProtocol.ReportLength)
        {
            return false;
        }

        ReportDescriptor descriptor = device.GetReportDescriptor();
        return descriptor.DeviceItems.Any(item => item.Usages.GetAllValues().Contains(0x00010006u)) &&
            descriptor.FeatureReports.Any(report => report.ReportID == 0 &&
                report.Length == NightbladeFeatureProtocol.ReportLength);
    }
}
