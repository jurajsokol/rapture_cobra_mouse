using System.Buffers.Binary;

namespace Nightblade.Device;

internal static class NightbladeFeatureProtocol
{
    public const int PayloadLength = 64;
    public const int ReportLength = PayloadLength + 1;
    public const byte ReadChecksum = 0x02;
    public const byte Pending = 0x00;
    public const byte Acknowledged = 0x01;

    private const byte CommandPrefix = 0x04;
    private const int ReplyAttempts = 5;

    public static byte[] CreateRequest(byte command, ushort pageCount = 0)
    {
        byte[] report = new byte[ReportLength];
        report[1] = CommandPrefix;
        report[2] = command;
        BinaryPrimitives.WriteUInt16LittleEndian(report.AsSpan(9, 2), pageCount);
        return report;
    }

    public static async Task<byte[]> ReadReplyAsync(INightbladeFeatureConnection connection, byte command,
        int delayMs, CancellationToken cancellationToken, int? firstDelayMs = null)
    {
        for (int attempt = 0; attempt < ReplyAttempts; attempt++)
        {
            int replyDelayMs = attempt == 0 ? firstDelayMs ?? delayMs : delayMs;
            byte[] report = await ReadReportAsync(connection, replyDelayMs, cancellationToken).ConfigureAwait(false);
            if (!IsReply(report, command, Pending))
            {
                return report;
            }
        }

        throw new IOException("The GK600 did not finish responding. Try again.");
    }

    public static async Task<byte[]> ReadReportAsync(INightbladeFeatureConnection connection, int delayMs,
        CancellationToken cancellationToken)
    {
        await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
        byte[] report = new byte[ReportLength];
        connection.GetFeature(report);
        if (report[0] != 0)
        {
            throw new IOException("The GK600 returned an unexpected HID report ID.");
        }

        return report;
    }

    public static bool IsReply(byte[] report, byte command, byte status) =>
        report[1] == CommandPrefix && report[2] == command && report[4] == status;

    public static async Task<uint> VerifyChecksumAsync(INightbladeFeatureConnection connection,
        uint expectedChecksum, int delayMs, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        connection.SetFeature(CreateRequest(ReadChecksum));
        byte[] reply = await ReadReplyAsync(connection, ReadChecksum, delayMs, cancellationToken)
            .ConfigureAwait(false);
        if (!IsReply(reply, ReadChecksum, Acknowledged))
        {
            throw new IOException("The GK600 returned an unexpected checksum report.");
        }

        uint checksum = BinaryPrimitives.ReadUInt32LittleEndian(reply.AsSpan(5, 4));
        if (checksum != expectedChecksum)
        {
            throw new IOException($"GK600 checksum mismatch. Expected 0x{expectedChecksum:X8}, received 0x{checksum:X8}.");
        }

        return checksum;
    }

    private const int CommandDelayMs = 15;

    public static async Task UploadAsync(INightbladeFeatureConnection connection, byte command, byte[] payload,
        CancellationToken cancellationToken, int pageDelayMs = CommandDelayMs)
    {
        if (payload.Length == 0 || payload.Length % PayloadLength != 0)
        {
            throw new ArgumentException("Expected complete GK600 pages.", nameof(payload));
        }

        cancellationToken.ThrowIfCancellationRequested();
        connection.SetFeature(CreateRequest(command, checked((ushort)(payload.Length / PayloadLength))));

        // Complete the transaction once the keyboard has started preparing its flash.
        byte[] reply = await ReadReplyAsync(connection, command, CommandDelayMs, CancellationToken.None,
            firstDelayMs: 35 * ((payload.Length + 511) / 512))
            .ConfigureAwait(false);
        if (!IsReply(reply, command, Acknowledged))
        {
            throw new IOException($"The GK600 did not acknowledge upload command 0x{command:X2}.");
        }

        using WindowsHighResolutionTimer? pageTimer = WindowsHighResolutionTimer.TryCreate();
        byte[] report = new byte[ReportLength];
        for (int offset = 0; offset < payload.Length; offset += PayloadLength)
        {
            int delayMs = offset == 0 ? CommandDelayMs : pageDelayMs;
            if (pageTimer is null || !pageTimer.TryWait(delayMs))
            {
                await Task.Delay(CommandDelayMs).ConfigureAwait(false);
            }

            payload.AsSpan(offset, PayloadLength).CopyTo(report.AsSpan(1));
            connection.SetFeature(report);
        }

        // Keep the utility's flash settling time before reading the transfer checksum.
        await Task.Delay(2 * CommandDelayMs).ConfigureAwait(false);
        await VerifyChecksumAsync(connection, SumBytes(payload), CommandDelayMs, CancellationToken.None)
            .ConfigureAwait(false);
    }

    public static uint SumBytes(ReadOnlySpan<byte> bytes)
    {
        uint sum = 0;
        foreach (byte value in bytes)
        {
            sum += value;
        }

        return sum;
    }
}
