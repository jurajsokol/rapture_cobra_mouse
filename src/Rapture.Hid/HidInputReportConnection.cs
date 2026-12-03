using Rapture.Core;

namespace Rapture.Hid;

internal sealed class HidInputReportConnection(Stream stream) : IInputReportConnection
{
    public int? Read(byte[] report)
    {
        try
        {
            return stream.Read(report, 0, report.Length);
        }
        catch (TimeoutException)
        {
            // An idle read is expected. Handle it at the synchronous transport
            // boundary so it does not escape into an asynchronously awaited task.
            return null;
        }
    }

    public void Dispose() => stream.Dispose();
}
