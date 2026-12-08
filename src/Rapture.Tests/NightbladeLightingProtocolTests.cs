using System.Buffers.Binary;
using Nightblade.Device;
using NUnit.Framework;

namespace Rapture.Tests;

public class NightbladeLightingProtocolTests
{
    [Test]
    public void EncodesEffectBrightnessSpeedDirectionAndRgbInTheVendorLayout()
    {
        NightbladeLightingEffect effect = new(NightbladeLightingMode.Scrolling, 6, 12, new(0x10, 0x20, 0x30),
            true, NightbladeLightingDirection.Down);
        byte[] payload = NightbladeLightingProtocol.Encode(new(effect.Mode, [effect],
            new Dictionary<int, NightbladeRgbColor>()));

        byte[] record = Convert.FromHexString("0A1020300000000001060C030000AA55");
        Assert.That(payload, Has.Length.EqualTo(1152));
        Assert.That(payload[0x90..0xA0], Is.EqualTo(record));
        Assert.That(payload[0x440..0x450], Is.EqualTo(record));
        Assert.That(payload[0x450..], Is.All.Zero);
    }

    [Test]
    public void EncodesPerKeyColorsAndUsesBlackForUnpaintedKeys()
    {
        NightbladeLightingEffect effect = new(NightbladeLightingMode.Custom, 16, 0, default);
        Dictionary<int, NightbladeRgbColor> colors = new()
        {
            [1] = new(0xFF, 0, 0x55),
            [143] = new(0, 0x22, 0xFF)
        };
        byte[] payload = NightbladeLightingProtocol.Encode(new(effect.Mode, [effect], colors));

        byte[] record = Convert.FromHexString("8000000000000000001000000000AA55");
        Assert.That(payload[0x130..0x140], Is.EqualTo(record));
        Assert.That(payload[0x200..0x208], Is.EqualTo(Convert.FromHexString("8000000080FF0055")));
        Assert.That(payload[0x43C..0x440], Is.EqualTo(Convert.FromHexString("800022FF")));
        Assert.That(payload[0x440..0x450], Is.EqualTo(record));
    }

    [Test]
    public void OffUsesTheVendorOffBlock()
    {
        byte[] payload = EncodeOff();

        Assert.That(payload[0x44E..0x450], Is.EqualTo(new byte[] { 0xAA, 0x55 }));
        Assert.That(payload.Select(value => (int)value).Sum(), Is.EqualTo(0xFF));
    }

    [Test]
    public async Task WritesAllPagesAndVerifiesChecksumBeforeActivation()
    {
        byte[] payload = EncodeOff();
        using RecordedNightbladeFeatureConnection connection = new(Report("0004130001"), ChecksumReply(0xFF));
        await NightbladeLightingProtocol.WriteAsync(connection, payload, CancellationToken.None);

        Assert.That(connection.Requests, Has.Count.EqualTo(21));
        Assert.That(connection.Requests[0], Is.EqualTo(Report("0004130000000000001200")));
        Assert.That(connection.Requests.Skip(1).Take(18).SelectMany(report => report.Skip(1)), Is.EqualTo(payload));
        Assert.That(connection.Requests[19], Is.EqualTo(Report("000402")));
        Assert.That(connection.Requests[20], Is.EqualTo(Report("0004F0")));
    }

    [Test]
    public void DoesNotActivateWhenTheChecksumDiffers()
    {
        using RecordedNightbladeFeatureConnection connection = new(Report("0004130001"), ChecksumReply(0x100));
        Assert.ThrowsAsync<IOException>(async () =>
            await NightbladeLightingProtocol.WriteAsync(connection, EncodeOff(), CancellationToken.None));

        Assert.That(connection.Requests, Has.Count.EqualTo(20));
        Assert.That(connection.Requests[^1], Is.EqualTo(Report("000402")));
    }

    [Test]
    public void DoesNotSendPagesWhenTheKeyboardRejectsTheUploadHeader()
    {
        using RecordedNightbladeFeatureConnection connection = new(Report("0004130002"));
        Assert.ThrowsAsync<IOException>(async () =>
            await NightbladeLightingProtocol.WriteAsync(connection, EncodeOff(), CancellationToken.None));

        Assert.That(connection.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task SynchronizationCompletesTheVendorCommandPairAfterItStarts()
    {
        using CancellationTokenSource cancellation = new();
        using RecordedNightbladeFeatureConnection connection = new();
        Task sync = NightbladeLightingProtocol.SynchronizeAsync(connection, cancellation.Token);

        cancellation.Cancel();
        await sync;

        Assert.That(connection.Requests, Is.EqualTo(new[] { Report("0004F1"), Report("0004F0") }));
    }

    [Test]
    public void DoesNotBeginSynchronizationWhenAlreadyCancelled()
    {
        using RecordedNightbladeFeatureConnection connection = new();
        Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await NightbladeLightingProtocol.SynchronizeAsync(connection, new CancellationToken(canceled: true)));

        Assert.That(connection.Requests, Is.Empty);
    }

    private static byte[] EncodeOff() => NightbladeLightingProtocol.Encode(new(NightbladeLightingMode.Off, [],
        new Dictionary<int, NightbladeRgbColor>()));

    private static byte[] Report(string beginning)
    {
        byte[] report = new byte[65];
        Convert.FromHexString(beginning).CopyTo(report, 0);
        return report;
    }

    private static byte[] ChecksumReply(uint checksum)
    {
        byte[] reply = Report("0004020001");
        BinaryPrimitives.WriteUInt32LittleEndian(reply.AsSpan(5, 4), checksum);
        return reply;
    }
}
