using System.Globalization;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

// Splits CobraDeviceInfo.DisplayName into a product name and a VID:PID label for the device picker.
public static class DeviceDisplay
{
    private const string separator = " · ";

    public static string GetName(CobraDeviceInfo device)
    {
        int index = device.DisplayName.IndexOf(separator, System.StringComparison.Ordinal);
        string name = index < 0 ? device.DisplayName : device.DisplayName[..index];
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
    }

    public static string GetId(CobraDeviceInfo device) =>
        string.Create(CultureInfo.InvariantCulture, $"{CobraDeviceInfo.VendorId:X4}:{device.ProductId:X4}");
}
