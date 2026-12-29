using System.Buffers.Binary;
using Nightblade.Device;
using Nightblade.ViewModels;
using NUnit.Framework;

namespace Rapture.Tests;

public class NightbladeGamingModeTests
{
    [TestCase(true, true, false, false, 1, 0, 0)]
    [TestCase(true, false, true, false, 0, 1, 0)]
    [TestCase(true, false, false, true, 0, 0, 1)]
    [TestCase(true, true, true, true, 1, 1, 1)]
    [TestCase(false, true, true, true, 0, 0, 0)]
    public async Task WritesOnePageAndChecksChecksum(bool enabled, bool tab, bool f4, bool win,
        byte expectedTab, byte expectedF4, byte expectedWin)
    {
        byte[] header = new byte[65];
        header[1] = 4;
        header[2] = 0x17;
        header[9] = 1;
        byte[] page = new byte[65];
        page[1] = 10;
        page[2] = Convert.ToByte(enabled);
        page[3] = expectedTab;
        page[4] = expectedF4;
        page[5] = expectedWin;
        page[63] = 0xAA;
        page[64] = 0x55;
        byte[] query = new byte[65];
        query[1] = 4;
        query[2] = 2;
        byte[] checksum = [0, 4, 2, 0, 1, 0, 0, 0, 0];
        BinaryPrimitives.WriteInt32LittleEndian(checksum.AsSpan(5), page.Sum(value => (int)value));
        using RecordedNightbladeFeatureConnection connection = new([0, 4, 0x17, 0, 1], checksum);

        await NightbladeGamingModeProtocol.WriteAsync(connection, new(enabled, tab, f4, win), CancellationToken.None);

        Assert.That(connection.Requests, Is.EqualTo(new[] { header, page, query }));
    }

    [Test]
    public void RejectedHeaderStopsBeforeWritingSettings()
    {
        using RecordedNightbladeFeatureConnection connection = new(new byte[] { 0, 4, 0x17, 0, 2 });
        Assert.ThrowsAsync<IOException>(() => NightbladeGamingModeProtocol.WriteAsync(connection,
            new(true, true, true, true), CancellationToken.None));
        Assert.That(connection.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public void IncorrectChecksumFailsUpload()
    {
        using RecordedNightbladeFeatureConnection connection = new([0, 4, 0x17, 0, 1], [0, 4, 2, 0, 1]);
        Assert.ThrowsAsync<IOException>(() => NightbladeGamingModeProtocol.WriteAsync(connection,
            new(false, false, false, false), CancellationToken.None));
        Assert.That(connection.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task EditsAreLocalAndResetRestoresLastSuccessfulApply()
    {
        RecordingNightbladeDeviceService device = new();
        GamingModePageViewModel page = new(device) { Enabled = true, DisableAltF4 = true, DisableWindowsKey = true };
        Assert.That(page.BlockedShortcutKeys, Is.EquivalentTo(new[] { "LAlt", "RAlt", "F4", "LWin" }));
        page.Enabled = false;
        Assert.That(page.BlockedShortcutKeys, Is.Empty);
        page.Enabled = true;
        Assert.That(device.Writes, Is.Empty);

        await page.ApplyCommand.ExecuteAsync(null);
        Assert.That(device.Writes.Single(), Is.EqualTo(new NightbladeGamingModeSettings(true, false, true, true)));
        device.Connected = false;
        page.DisableAltTab = true;
        page.Enabled = false;
        await page.ApplyCommand.ExecuteAsync(null);
        Assert.That(page.Status, Does.Contain("No supported GK600"));
        page.ResetCommand.Execute(null);
        Assert.That(page.Enabled, Is.True);
        Assert.That(page.DisableAltTab, Is.False);
        Assert.That(page.DisableAltF4, Is.True);
        Assert.That(page.DisableWindowsKey, Is.True);
        Assert.That(device.Writes, Has.Count.EqualTo(2));
    }
}
