using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class LightingDirectionTests
{
    [TestCase(CobraLightingMode.Wave, 0, "050D01070708FFB40001000000")]
    [TestCase(CobraLightingMode.Wave, 1, "050D01070708FFB40001010000")]
    [TestCase(CobraLightingMode.MarqueeMixedColor, 0, "050D01080708FFB40001000000")]
    [TestCase(CobraLightingMode.MarqueeMixedColor, 1, "050D01080708FFB40001010000")]
    public async Task DirectionUsesVendorEncodingAndPreservesReportSequence(
        CobraLightingMode mode, int direction, string expected)
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (duration, _) =>
        {
            actions.Add($"delay:{duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });
        await controller.ApplyLightingAsync(new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134),
            new CobraLightingSettings(mode, new RgbColor(255, 180, 0), direction: direction));

        Assert.That(actions, Is.EqualTo(new[] { "0C040105", "delay:400", expected, "delay:400", "dispose" }));
    }

    [Test]
    public void DirectionChangesOnlyByteTenInEveryMode()
    {
        foreach (CobraLightingMode mode in Enum.GetValues<CobraLightingMode>())
        {
            byte[] baseline = CobraLightingProtocol.CreateLightingReport(
                new CobraLightingSettings(mode, new RgbColor(10, 20, 30), 3, 5, 4));
            byte[] reversed = CobraLightingProtocol.CreateLightingReport(
                new CobraLightingSettings(mode, new RgbColor(10, 20, 30), 3, 5, 4, direction: 0));
            Assert.That(baseline[10], Is.EqualTo(1), "Default must retain the captured value.");
            Assert.That(reversed[10], Is.EqualTo(0));
            reversed[10] = baseline[10];
            Assert.That(reversed, Is.EqualTo(baseline), $"Other fields must be retained for {mode}.");
        }
    }

    [TestCase(-1)]
    [TestCase(2)]
    [TestCase(256)]
    public void UnsupportedDirectionIsRejected(int direction)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CobraLightingSettings(CobraLightingMode.Wave, default, direction: direction));
    }

    [Test]
    public async Task DirectionChoicesSendOnlyOnApplyAndRemainAvailableInEveryMode()
    {
        List<CobraLightingSettings> sent = [];
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, settings, _) =>
            {
                sent.Add(settings);
                return Task.CompletedTask;
            }
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134);
        Assert.That(viewModel.LightingPage.SelectedLightingDirection?.Value, Is.EqualTo(1));
        Assert.That(viewModel.LightingPage.LightingDirections.Select(direction => direction.Name),
            Is.EqualTo(new[] { "Right to left", "Left to right" }));
        foreach (LightingModeOption mode in viewModel.LightingPage.LightingModes)
        {
            viewModel.LightingPage.SelectedLightingMode = mode;
            Assert.That(viewModel.LightingPage.CanAdjustDirection, Is.True);
            string[] labels = mode.Mode switch
            {
                CobraLightingMode.MarqueeMixedColor => ["Start on left", "Start on right"],
                CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi =>
                    ["Active DPI color", "Cycle DPI colors"],
                _ => ["Right to left", "Left to right"]
            };
            Assert.That(viewModel.LightingPage.LightingDirections.Select(direction => direction.Name), Is.EqualTo(labels));
            foreach (LightingDirectionOption direction in viewModel.LightingPage.LightingDirections)
            {
                int before = sent.Count;
                viewModel.LightingPage.SelectedLightingDirection = direction;
                Assert.That(sent.Count, Is.EqualTo(before));
                await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
                Assert.That(sent[^1].Direction, Is.EqualTo(direction.Value));
                string expectedStatus = mode.Mode is CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi
                    ? labels[direction.Value] : $"direction {direction.Value}";
                Assert.That(viewModel.Session.Status, Does.Contain(expectedStatus));
                bool reapplyDpiColor = direction.Value == 0 &&
                    mode.Mode is CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi;
                Assert.That(viewModel.LightingPage.ShowsReapplyDpiColor, Is.EqualTo(reapplyDpiColor));
                if (reapplyDpiColor)
                {
                    await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
                    Assert.That(sent.Count, Is.EqualTo(before + 2));
                    Assert.That(sent[^1], Is.EqualTo(sent[^2]));
                }
            }
        }

        viewModel.LightingPage.SelectedLightingDirection = null;
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.False);
        viewModel.LightingPage.SelectedLightingDirection = viewModel.LightingPage.LightingDirections[0];
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.True);
    }
}
