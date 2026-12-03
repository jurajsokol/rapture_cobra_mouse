using HidSharp;
using Rapture.Core;

namespace Rapture.Hid;

internal sealed class HidFeatureReportConnection(HidStream stream) : IFeatureReportConnection
{
    // Preserve the short report lengths seen on the USB bus. Do not pad to
    // GetMaxFeatureReportLength(), or use output-report Write().
    public void SetFeature(byte[] report) => stream.SetFeature(report, 0, report.Length);
    public void Dispose() => stream.Dispose();
}
