using NUnit.Framework;
using Rapture.Core;

namespace Rapture.Tests;

public class CobraLightingTests
{
    private static readonly CobraDeviceInfo CapturedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    // Golden payloads from mouse.pcapng, SHA256 ef887abc...8cc35b.
    [TestCase("#FFB400", "050D01020708FFB40001010000")] // Frame 1707
    [TestCase("#FFFF00", "050D01020708FFFF0001010000")] // Frame 1845
    public void EncoderMatchesCapturedLighting(string hex, string capturedPayload)
    {
        Assert.That(RgbColor.TryParse(hex, out var color), Is.True);
        Assert.That(Convert.ToHexString(CobraLightingProtocol.CreateLightingReport(color)),
            Is.EqualTo(capturedPayload));
        Assert.That(Convert.ToHexString(CobraLightingProtocol.CreatePreparationReport()),
            Is.EqualTo("0C040105")); // Frames 1705 and 1843
    }

    [Test]
    public async Task SendsExactSequenceAndDelayBeforeClosing()
    {
        var actions = new List<string>();
        var connection = new RecordingConnection(actions);
        var controller = new CobraLightingController(_ => connection, (duration, _) =>
        {
            actions.Add($"delay:{duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });
        await controller.ApplyAsync(CapturedDevice, new(255, 180, 0));
        Assert.That(actions, Is.EqualTo(new[] {
            "0C040105", "delay:400", "050D01020708FFB40001010000", "delay:400", "dispose"
        }));
    }

    [Test]
    public void PreparationFailureStopsBeforeLightingAndClosesConnection()
    {
        var actions = new List<string>();
        var controller = new CobraLightingController(
            _ => new RecordingConnection(actions, failFirstReport: true), (_, _) => Task.CompletedTask);
        Assert.ThrowsAsync<IOException>(() => controller.ApplyAsync(CapturedDevice, new(255, 255, 0)));
        Assert.That(actions, Is.EqualTo(new[] { "0C040105", "dispose" }));
    }

    [Test]
    public void UnvalidatedTransportCannotBeOpened()
    {
        var opened = false;
        var controller = new CobraLightingController(_ =>
        {
            opened = true;
            throw new InvalidOperationException();
        });
        Assert.ThrowsAsync<NotSupportedException>(() => controller.ApplyAsync(
            new("test-fa61", 0xfa61, 0x1001, 129), new(1, 2, 3)));
        Assert.That(opened, Is.False);
    }

    [Test]
    public async Task ConcurrentUpdatesDoNotInterleave()
    {
        var connections = new List<List<string>>();
        var enteredDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDelay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayCalls = 0;
        var controller = new CobraLightingController(_ =>
        {
            var actions = new List<string>();
            connections.Add(actions);
            return new RecordingConnection(actions);
        }, async (_, _) =>
        {
            if (Interlocked.Increment(ref delayCalls) == 1)
            {
                enteredDelay.SetResult();
                await releaseDelay.Task;
            }
        });
        var first = controller.ApplyAsync(CapturedDevice, new(255, 180, 0));
        await enteredDelay.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = controller.ApplyAsync(CapturedDevice, new(255, 255, 0));
        var openedBeforeRelease = connections.Count;
        releaseDelay.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(openedBeforeRelease, Is.EqualTo(1));
        Assert.That(connections.SelectMany(x => x), Is.EqualTo(new[] {
            "0C040105", "050D01020708FFB40001010000", "dispose",
            "0C040105", "050D01020708FFFF0001010000", "dispose"
        }));
    }

    [Test]
    public void CancelledUpdateDoesNotOpenDevice()
    {
        var controller = new CobraLightingController(_ => throw new AssertionException("Device opened"));
        Assert.ThrowsAsync<TaskCanceledException>(() => controller.ApplyAsync(
            CapturedDevice, new(1, 2, 3), new CancellationToken(canceled: true)));
    }

}
