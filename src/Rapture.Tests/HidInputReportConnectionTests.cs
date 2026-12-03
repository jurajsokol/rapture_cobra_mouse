using NUnit.Framework;
using Rapture.Core;
using Rapture.Hid;

namespace Rapture.Tests;

public class HidInputReportConnectionTests
{
    [Test]
    public void TimeoutIsIdleAndTheNextReportCanStillBeRead()
    {
        byte[] payload = Convert.FromHexString("030040010A");
        using ThrowOnceReadStream stream = new(payload, new TimeoutException("Operation timed out (1000 ms)."));
        using HidInputReportConnection connection = new(stream);
        byte[] report = new byte[CobraBatteryProtocol.ReportLength];

        Assert.That(connection.Read(report), Is.Null);
        Assert.That(connection.Read(report), Is.EqualTo(payload.Length));
        Assert.That(report, Is.EqualTo(payload));
        Assert.That(connection.Read(report), Is.Zero);
    }

    [Test]
    public void DisconnectErrorsAreNotTreatedAsIdle()
    {
        using ThrowOnceReadStream stream = new([], new IOException("Disconnected"));
        using HidInputReportConnection connection = new(stream);
        Assert.Throws<IOException>(() => connection.Read(new byte[CobraBatteryProtocol.ReportLength]));
    }

    [Test]
    public void DisposeClosesTheStream()
    {
        using MemoryStream stream = new();
        HidInputReportConnection connection = new(stream);
        connection.Dispose();
        Assert.That(stream.CanRead, Is.False);
    }

    [Test]
    public async Task IdleReadCancellationClosesTheConnection()
    {
        using CancellationTokenSource cancellation = new();
        QueuedInputConnection connection = new(null, Convert.FromHexString("030040010A"));
        CobraBatteryMonitor monitor = new(_ => new CancelAfterReadConnection(connection, cancellation));
        await using IAsyncEnumerator<CobraBatteryStatus> reader = monitor.WatchAsync(
            new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134), cancellation.Token).GetAsyncEnumerator();

        Assert.ThrowsAsync<OperationCanceledException>(async () => await reader.MoveNextAsync());
        Assert.That(connection.ReadCount, Is.EqualTo(1));
        Assert.That(connection.IsDisposed, Is.True);
    }
}
