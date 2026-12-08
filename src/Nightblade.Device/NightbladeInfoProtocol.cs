using System.Buffers.Binary;
using static Nightblade.Device.NightbladeFeatureProtocol;

namespace Nightblade.Device;

internal static class NightbladeInfoProtocol
{
    public const ushort VendorId = 0x0C45;
    public const ushort ProductId = 0x8006;
    public const ushort SupportedRevision = 0x0151;

    private const byte ReadDeviceInfo = 0x05;
    private const int ReplyDelayMs = 8;

    public static async Task<NightbladeDeviceInfo> ReadAsync(INightbladeFeatureConnection connection,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        connection.SetFeature(CreateRequest(ReadDeviceInfo, pageCount: 2));
        byte[] firstPage = await ReadReplyAsync(connection, ReadDeviceInfo, ReplyDelayMs, cancellationToken)
            .ConfigureAwait(false);
        if (IsReply(firstPage, ReadDeviceInfo, Acknowledged))
        {
            firstPage = await ReadReportAsync(connection, ReplyDelayMs, cancellationToken).ConfigureAwait(false);
        }

        ushort vendorId = BinaryPrimitives.ReadUInt16LittleEndian(firstPage.AsSpan(5, 2));
        ushort productId = BinaryPrimitives.ReadUInt16LittleEndian(firstPage.AsSpan(7, 2));
        ushort revision = BinaryPrimitives.ReadUInt16LittleEndian(firstPage.AsSpan(9, 2));
        if (vendorId != VendorId || productId != ProductId || revision != SupportedRevision)
        {
            throw new IOException("The GK600 returned an unexpected device information report.");
        }

        byte[] secondPage = await ReadReportAsync(connection, ReplyDelayMs, cancellationToken).ConfigureAwait(false);
        uint expectedChecksum = SumBytes(firstPage.AsSpan(1)) + SumBytes(secondPage.AsSpan(1));
        uint checksum = await VerifyChecksumAsync(connection, expectedChecksum, ReplyDelayMs, cancellationToken)
            .ConfigureAwait(false);

        return new NightbladeDeviceInfo(vendorId, productId, revision, checksum);
    }
}
