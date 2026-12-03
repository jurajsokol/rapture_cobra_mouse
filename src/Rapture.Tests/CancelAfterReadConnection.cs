using Rapture.Core;

namespace Rapture.Tests;

internal sealed class CancelAfterReadConnection(
    IInputReportConnection connection, CancellationTokenSource cancellation) : IInputReportConnection
{
    public int? Read(byte[] report)
    {
        int? result = connection.Read(report);
        cancellation.Cancel();
        return result;
    }

    public void Dispose() => connection.Dispose();
}
