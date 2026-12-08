using HidSharp;

namespace Nightblade.Device;

internal sealed class HidSharpFeatureConnection(HidStream stream) : INightbladeFeatureConnection
{
    public void SetFeature(byte[] report) => stream.SetFeature(report);

    public void GetFeature(byte[] report) => stream.GetFeature(report);

    public void Dispose() => stream.Dispose();
}
