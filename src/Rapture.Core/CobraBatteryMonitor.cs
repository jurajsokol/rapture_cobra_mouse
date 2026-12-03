using System.Runtime.CompilerServices;

namespace Rapture.Core;

/// <summary>Passively receives battery events without sending device commands.</summary>
public sealed class CobraBatteryMonitor(Func<CobraDeviceInfo, IInputReportConnection> openConnection)
{
    public async IAsyncEnumerable<CobraBatteryStatus> WatchAsync(CobraDeviceInfo device,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IInputReportConnection connection = await Task.Run(() => openConnection(device),
            cancellationToken).ConfigureAwait(false);
        byte[] report = new byte[CobraBatteryProtocol.ReportLength];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int? result = await Task.Run(() => connection.Read(report), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (result is not int length)
            {
                continue;
            }

            if (length == 0)
            {
                throw new EndOfStreamException("The mouse battery monitor disconnected.");
            }

            if (CobraBatteryProtocol.TryParse(report.AsSpan(0, length), out CobraBatteryStatus? status))
            {
                yield return status!;
            }
        }
    }
}
