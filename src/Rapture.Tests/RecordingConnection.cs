using Rapture.Core;

namespace Rapture.Tests;

internal sealed class RecordingConnection(List<string> actions, bool failFirstReport = false)
    : IFeatureReportConnection
{
    public byte? FailReportId { get; init; }

    public void SetFeature(byte[] report)
    {
        actions.Add(Convert.ToHexString(report));
        if (failFirstReport || report[0] == FailReportId)
        {
            throw new IOException("Simulated HID transfer failure");
        }
    }
    public void Dispose() => actions.Add("dispose");
}
