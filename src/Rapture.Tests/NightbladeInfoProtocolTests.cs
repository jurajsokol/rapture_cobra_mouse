using Nightblade.Device;
using NUnit.Framework;

namespace Rapture.Tests;

public class NightbladeInfoProtocolTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task VerifiesTheCapturedInfoExchangeWithOrWithoutAnAcknowledgement(bool includesAcknowledgement)
    {
        byte[] firstPage = Report("0040300000450C06805101FFFF");
        byte[] secondPage = Report("");
        byte[] checksum = Report("000402000197030000");
        using RecordedNightbladeFeatureConnection connection = includesAcknowledgement
            ? new(Report("00040500000000000002"), Report("00040500010000000002"),
                firstPage, secondPage, Report("0004020000"), checksum)
            : new(firstPage, secondPage, checksum);

        NightbladeDeviceInfo info = await NightbladeInfoProtocol.ReadAsync(connection, CancellationToken.None);

        Assert.That(info, Is.EqualTo(new NightbladeDeviceInfo(0x0C45, 0x8006, 0x0151, 0x397)));
        Assert.That(connection.Requests, Is.EqualTo(new[] { Report("00040500000000000002"), Report("000402") }));
    }

    [Test]
    public void RejectsChecksumMismatch()
    {
        using RecordedNightbladeFeatureConnection connection =
            new(Report("0040300000450C06805101FFFF"), Report("00FF"), Report("000402000197030000"));

        IOException error = Assert.ThrowsAsync<IOException>(async () =>
            await NightbladeInfoProtocol.ReadAsync(connection, CancellationToken.None))!;

        Assert.That(error.Message, Does.Contain("checksum mismatch"));
    }

    [Test]
    public void RejectsAnUnexpectedDeviceIdentityBeforeRequestingTheChecksum()
    {
        using RecordedNightbladeFeatureConnection connection = new(Report("0040300000450C06805201FFFF"));

        Assert.ThrowsAsync<IOException>(async () =>
            await NightbladeInfoProtocol.ReadAsync(connection, CancellationToken.None));

        Assert.That(connection.Requests, Has.Count.EqualTo(1));
    }

    private static byte[] Report(string hex)
    {
        byte[] report = new byte[65];
        Convert.FromHexString(hex).CopyTo(report, 0);
        return report;
    }
}
