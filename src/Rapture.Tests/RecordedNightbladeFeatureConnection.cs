using Nightblade.Device;

namespace Rapture.Tests;

internal sealed class RecordedNightbladeFeatureConnection(params byte[][] responses) : INightbladeFeatureConnection
{
    private readonly Queue<byte[]> replies = new(responses);

    public List<byte[]> Requests { get; } = new();

    public void SetFeature(byte[] report)
    {
        Requests.Add((byte[])report.Clone());
    }

    public void GetFeature(byte[] report)
    {
        replies.Dequeue().CopyTo(report, 0);
    }

    public void Dispose()
    {
    }
}
