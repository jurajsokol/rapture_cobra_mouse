using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Converters;

public sealed class DeviceNameConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is CobraDeviceInfo device ? DeviceDisplay.GetName(device) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
