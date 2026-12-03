using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Rapture.Core;

namespace Rapture.Tests;

internal sealed class BatteryEventSource(bool ignoreCancellation = false)
{
    private readonly Channel<CobraBatteryStatus> events = Channel.CreateUnbounded<CobraBatteryStatus>();
    public CancellationToken CancellationToken { get; private set; }

    public void Publish(CobraBatteryStatus status) => events.Writer.TryWrite(status);
    public void Complete(Exception? exception = null) => events.Writer.TryComplete(exception);

    public async IAsyncEnumerable<CobraBatteryStatus> WatchAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        CancellationToken = cancellationToken;
        await foreach (CobraBatteryStatus status in events.Reader.ReadAllAsync(
            ignoreCancellation ? CancellationToken.None : cancellationToken))
        {
            yield return status;
        }
    }
}
