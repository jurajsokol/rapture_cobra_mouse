namespace Rapture.Core;

public sealed record CobraDiscovery(
    IReadOnlyList<CobraDeviceInfo> Devices, IReadOnlyList<string> Warnings);
