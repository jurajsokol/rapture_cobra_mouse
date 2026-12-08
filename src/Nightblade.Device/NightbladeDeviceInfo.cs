namespace Nightblade.Device;

public sealed record NightbladeDeviceInfo(ushort VendorId, ushort ProductId, ushort Revision, uint Checksum);
