namespace Rapture.Core;

public interface IFeatureReportConnection : IDisposable
{
    void SetFeature(byte[] report);
}
