using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public sealed class CobraDpiTests
{
    private static readonly CobraDeviceInfo capturedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task ApplyingStageThreeWheelColorOnlyChangesItsRgbBytes()
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (_, _) => Task.CompletedTask);
        StubCobraDeviceService service = new()
        {
            ApplyPerformanceWithColors = (device, profile, dpi, rate, colors, mask, token) =>
                controller.ApplyPerformanceAsync(device, profile, dpi, rate, token, colors, mask)
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = capturedDevice;
        viewModel.SelectedPage = AppPage.Performance;
        DpiStageViewModel stage = viewModel.PerformancePage.DpiStages[2];
        Assert.That(stage.ColorPresets.Select(preset => preset.Hex), Is.EqualTo(new[]
        {
            "#000000", "#FF0000", "#00FF00", "#0000FF", "#FFFF00", "#FF00FF", "#00FFFF", "#FFFFFF"
        }));
        stage.SelectedColorPreset = stage.ColorPresets.Single(preset => preset.Hex == "#FFFF00");
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.True);
        Assert.That(actions, Is.Empty);

        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[1];
        Assert.That(viewModel.PerformancePage.DpiStages[2].WheelColor, Is.EqualTo(new RgbColor(0, 0, 255)));
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[0];
        Assert.That(viewModel.PerformancePage.DpiStages[2].WheelColor, Is.EqualTo(new RgbColor(255, 255, 0)));

        await viewModel.PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);

        Assert.That(actions, Has.Count.EqualTo(3));
        Assert.That(actions[0], Is.EqualTo("0C040105"));
        Assert.That(actions[2], Is.EqualTo("dispose"));
        byte[] report = Convert.FromHexString(actions[1]);
        byte[] baseline = CobraDpiProtocol.CreateReport(1, CobraDpiProtocol.DefaultStages);
        byte[] expected = (byte[])baseline.Clone();
        expected[31] = 0xff;
        expected[32] = 0xff;
        expected[33] = 0x00;
        Assert.That(report, Is.EqualTo(expected));
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.False);

        stage.SelectedColorPreset = stage.ColorPresets.Single(preset => preset.Hex == "#000000");
        Assert.That(stage.WheelColor, Is.EqualTo(new RgbColor(0, 0, 0)));
        viewModel.ResetCommand.Execute(null);
        Assert.That(stage.SelectedColorPreset?.Hex, Is.EqualTo("#FFFF00"));
        Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.False);
        Assert.That(actions, Has.Count.EqualTo(3));

        viewModel.PerformancePage.DpiStages[0].Dpi = 900;
        await viewModel.PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);
        Assert.That(Convert.FromHexString(actions[4])[31..34], Is.EqualTo(expected[31..34]));
    }

    [Test]
    public async Task ExtraStagesUseIndependentEnableBitsAndKeepTheAppliedTable()
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (_, _) => Task.CompletedTask);
        StubCobraDeviceService service = new()
        {
            ApplyPerformanceWithColors = (device, profile, dpi, rate, colors, mask, token) =>
                controller.ApplyPerformanceAsync(device, profile, dpi, rate, token, colors, mask)
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = capturedDevice;
        viewModel.SelectedPage = AppPage.Performance;
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[1];
        IReadOnlyList<DpiStageViewModel> stages = viewModel.PerformancePage.DpiStages;
        Assert.That(stages, Has.Count.EqualTo(8));
        Assert.That(viewModel.PerformancePage.EnabledDpiStages.Select(stage => stage.Number), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
        stages[0].Dpi = 900;
        stages[1].WheelColor = new RgbColor(255, 255, 0);
        stages[5].Dpi = 5200;
        stages[6].Dpi = 4900;
        stages[7].Dpi = 10000;
        stages[7].WheelColor = new RgbColor(0, 255, 255);
        await viewModel.ApplyPageCommand.ExecuteAsync(null);

        Assert.That(actions[0], Is.EqualTo("0C040205"));
        byte[] expected = Convert.FromHexString(
            "04320208081FA0A0" + "141B2E49733B7173" + "141B2E49733B7173" +
            "03" + "FF0000FFFF000000FFFF00FF00FFFFFF00FFFF800000FFFF" + "03");
        Assert.That(Convert.FromHexString(actions[1]), Is.EqualTo(expected));

        byte[] enableBits = [0x20, 0x40, 0x80];
        for (int index = 0; index < enableBits.Length; index++)
        {
            actions.Clear();
            stages[5 + index].IsStageEnabled = true;
            Assert.That(actions, Is.Empty);
            Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.True);
            Assert.That(viewModel.PerformancePage.EnabledDpiStages, Has.Count.EqualTo(6 + index));

            await viewModel.ApplyPageCommand.ExecuteAsync(null);

            expected[5] |= enableBits[index];
            Assert.That(actions, Is.EqualTo(new[] { "0C040205", Convert.ToHexString(expected), "dispose" }));
            Assert.That(viewModel.PerformancePage.HasDpiEdits, Is.False);
        }

        stages[6].IsStageEnabled = false;
        viewModel.ResetCommand.Execute(null);
        Assert.That(stages[6].IsStageEnabled, Is.True);
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[0];
        Assert.That(viewModel.PerformancePage.EnabledDpiStages, Has.Count.EqualTo(5));
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[1];
        Assert.That(viewModel.PerformancePage.EnabledDpiStages, Has.Count.EqualTo(8));

        actions.Clear();
        stages[6].IsStageEnabled = false;
        await viewModel.ApplyPageCommand.ExecuteAsync(null);
        expected[5] = 0xbf;
        Assert.That(actions, Is.EqualTo(new[] { "0C040205", Convert.ToHexString(expected), "dispose" }));
    }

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
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = capturedDevice;

        viewModel.PerformancePage.DpiStages[0].Dpi = 900;
        viewModel.PerformancePage.SelectedPollingRate = viewModel.PerformancePage.PollingRates[1];
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[1];
        Assert.That(viewModel.PerformancePage.DpiStages[0].Dpi, Is.EqualTo(800));
        Assert.That(viewModel.PerformancePage.ApplyPerformanceCommand.CanExecute(null), Is.False);
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[0];
        Assert.That(sent, Is.Empty);

        await viewModel.PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);

        Assert.That(sent[0], Is.EqualTo((1, new[] { 900, 1200, 2000, 3200, 5000, 5000, 5000, 5000 }, (int?)250)));
        Assert.That(viewModel.PerformancePage.ApplyPerformanceCommand.CanExecute(null), Is.False);
        viewModel.PerformancePage.DpiStages[0].Dpi = 1000;
        await viewModel.PerformancePage.ApplyPerformanceCommand.ExecuteAsync(null);
        Assert.That(sent[1], Is.EqualTo((1, new[] { 1000, 1200, 2000, 3200, 5000, 5000, 5000, 5000 }, (int?)null)));
    }
}
