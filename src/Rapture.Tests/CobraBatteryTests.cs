using NUnit.Framework;
using Rapture.Core;

namespace Rapture.Tests;

public class CobraBatteryTests
{
    private static readonly CobraDeviceInfo device = new("test-fa60", 0xfa60, 0x1101, 134);

    // Existing capture frames 19, 977, 1709, 1847 and 2739.
    [TestCase("030040010A", 100, true)]
    [TestCase("0300400001", 10, false)]
    [TestCase("0300400105", 50, true)]
    [TestCase("0300400208", 80, true)]
    [TestCase("0300600700", 70, null)]
    [TestCase("0300400100", null, true)]
    [TestCase("03004000FF", null, false)]
    public void DecodesBatteryEvents(string hex, int? percentage, bool? isAwake)
    {
        Assert.That(CobraBatteryProtocol.TryParse(Convert.FromHexString(hex), out CobraBatteryStatus? status), Is.True);
        Assert.That(status, Is.EqualTo(new CobraBatteryStatus(percentage, isAwake)));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    [TestCase(8)]
    [TestCase(9)]
    [TestCase(10)]
    public void DecodesEveryBatteryStep(int level)
    {
        Assert.That(CobraBatteryProtocol.TryParse([3, 0, 0x40, 1, (byte)level], out CobraBatteryStatus? status), Is.True);
        Assert.That(status!.Percentage, Is.EqualTo(level * 10));
    }

    [TestCase("")]
    [TestCase("03004001")]
    [TestCase("030040010A00")]
    [TestCase("040040010A")]
    [TestCase("030140010A")]
    [TestCase("0300100100")]
    [TestCase("0300600000")]
    [TestCase("0300600B00")]
    [TestCase("0300600101")]
    public void IgnoresMalformedOrUnrelatedReports(string hex)
    {
        Assert.That(CobraBatteryProtocol.TryParse(Convert.FromHexString(hex), out CobraBatteryStatus? status), Is.False);
        Assert.That(status, Is.Null);
    }

    [Test]
    public async Task ListenerSkipsUnrelatedReportsAndTimeoutsThenClosesOnCancellation()
    {
        QueuedInputConnection connection = new(null,
            Convert.FromHexString("0300100100"), Convert.FromHexString("030040010A"));
        CobraBatteryMonitor monitor = new(_ => connection);
        using CancellationTokenSource cancellation = new();
        await using IAsyncEnumerator<CobraBatteryStatus> reader = monitor.WatchAsync(device, cancellation.Token).GetAsyncEnumerator();
        Assert.That(await reader.MoveNextAsync(), Is.True);
        Assert.That(reader.Current, Is.EqualTo(new CobraBatteryStatus(100, true)));
        Assert.That(connection.ReadCount, Is.EqualTo(3));
        cancellation.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(async () => await reader.MoveNextAsync());
        Assert.That(connection.IsDisposed, Is.True);
    }

    [Test]
    public async Task ListenerClosesAfterConsumerStops()
    {
        QueuedInputConnection connection = new(Convert.FromHexString("030040010A"));
        CobraBatteryMonitor monitor = new(_ => connection);
        await foreach (CobraBatteryStatus status in monitor.WatchAsync(device))
        {
            Assert.That(status.Percentage, Is.EqualTo(100));
            break;
        }
        Assert.That(connection.IsDisposed, Is.True);
    }

    [Test]
    public void CancelledListenerDoesNotOpenDevice()
    {
        CobraBatteryMonitor monitor = new(_ => throw new AssertionException("Device opened"));
        Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (CobraBatteryStatus status in monitor.WatchAsync(device, new CancellationToken(true)))
            {
                Assert.Fail("Unexpected battery event");
            }
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DisconnectClosesConnectionAndIsReported(bool throws)
    {
        QueuedInputConnection connection = throws ? new(new IOException("Disconnected")) : new();
        CobraBatteryMonitor monitor = new(_ => connection);
        Assert.CatchAsync<IOException>(async () =>
        {
            await foreach (CobraBatteryStatus status in monitor.WatchAsync(device))
            {
                Assert.Fail("Unexpected battery event");
            }
        });
        Assert.That(connection.IsDisposed, Is.True);
    }
}
