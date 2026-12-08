namespace Nightblade.Device;

internal interface INightbladeFeatureConnection : IDisposable
{
    void SetFeature(byte[] report);
    void GetFeature(byte[] report);
}
