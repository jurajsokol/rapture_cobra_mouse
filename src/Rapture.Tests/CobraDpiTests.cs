using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public sealed class CobraDpiTests
{
    private static readonly CobraDeviceInfo capturedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task SendsDpiThenPollingWithOnePreparationForTheSelectedProfile()
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (duration, _) =>
        {
            actions.Add($"delay:{duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });

        await controller.ApplyPerformanceAsync(capturedDevice, 2, [6000, 1200, 10000, 3200, 5000], 500);

        Assert.That(actions, Is.EqualTo(new[]
        {
            "0C040205", "delay:400",
            "04320208081F0505" + "451B734973737373" + "451B734973737373" +
            "03" + "FF000000FF000000FFFF00FF00FFFFFF00FFFF8000FFFFFF" + "03",
            "delay:400", "060902020000000000", "delay:400", "dispose"
        }));
    }

    [TestCase(50)]
    [TestCase(1234)]
    [TestCase(5100)]
    [TestCase(10200)]
    public void InvalidDpiCannotOpenTheDevice(int dpi)
    {
        CobraLightingController controller = new(_ => throw new AssertionException("Device opened"));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            controller.ApplyPerformanceAsync(capturedDevice, 1, [800, 1200, dpi, 3200, 5000], 500));
    }

    [Test]
    public async Task DraftsFollowTheProfileAndDpiEditsDoNotResendTheLastPollingRate()
    {
        List<(int Profile, IReadOnlyList<int>? Dpi, int? RateHz)> sent = [];
        StubCobraDeviceService service = new()
        {
            ApplyPerformance = (_, profile, dpi, rateHz, _) =>
            {
                sent.Add((profile, dpi, rateHz));
                return Task.CompletedTask;
            }
        };
        using MainWindowViewModel viewModel = new(service) { SelectedDevice = capturedDevice };

        viewModel.DpiStages[0].Dpi = 900;
        viewModel.SelectedPollingRate = viewModel.PollingRates[1];
        viewModel.SelectedProfile = viewModel.Profiles[1];
        Assert.That(viewModel.DpiStages[0].Dpi, Is.EqualTo(800));
        Assert.That(viewModel.ApplyPerformanceCommand.CanExecute(null), Is.False);
        viewModel.SelectedProfile = viewModel.Profiles[0];
        Assert.That(sent, Is.Empty);

        await viewModel.ApplyPerformanceCommand.ExecuteAsync(null);

        Assert.That(sent[0], Is.EqualTo((1, new[] { 900, 1200, 2000, 3200, 5000 }, (int?)250)));
        Assert.That(viewModel.ApplyPerformanceCommand.CanExecute(null), Is.False);
        viewModel.DpiStages[0].Dpi = 1000;
        await viewModel.ApplyPerformanceCommand.ExecuteAsync(null);
        Assert.That(sent[1], Is.EqualTo((1, new[] { 1000, 1200, 2000, 3200, 5000 }, (int?)null)));
    }
}
