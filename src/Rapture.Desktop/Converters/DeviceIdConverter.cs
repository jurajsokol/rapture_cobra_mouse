using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Converters;

public sealed class DeviceIdConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is CobraDeviceInfo device ? DeviceDisplay.GetId(device) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
