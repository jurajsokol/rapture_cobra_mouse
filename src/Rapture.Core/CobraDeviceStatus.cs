namespace Rapture.Core;

/// <summary>A device notification carrying either battery information or an active profile number.</summary>
public sealed record CobraDeviceStatus(CobraBatteryStatus? Battery = null, int? ActiveProfile = null);
