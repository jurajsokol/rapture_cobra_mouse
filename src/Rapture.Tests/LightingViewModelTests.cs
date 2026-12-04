using Avalonia.Media;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class LightingViewModelTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task EachVisibleModeSendsItsSettingsOnlyOnApply()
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
        using MainWindowViewModel viewModel = new(service)
        {
            SelectedDevice = supportedDevice,
            SelectedColor = Color.FromRgb(10, 20, 30),
            Brightness = 3,
            Speed = 6
        };
        Assert.That(viewModel.LightingModes.Select(mode => mode.Name), Is.EqualTo(new[]
        {
            "Off", "Static", "Breathing", "Neon", "Cycle breathing", "Static (DPI)", "Breathing (DPI)",
            "Wave", "Marquee mixed color"
        }));
        foreach (LightingModeOption mode in viewModel.LightingModes)
        {
            int before = sent.Count;
            viewModel.SelectedLightingMode = mode;
            Assert.That(sent.Count, Is.EqualTo(before));
            await viewModel.ApplyCommand.ExecuteAsync(null);
            Assert.That(sent[^1], Is.EqualTo(new CobraLightingSettings(mode.Mode, new RgbColor(10, 20, 30), 3, 6)));
            Assert.That(viewModel.Status, Does.Contain(mode.Name));
            if (mode.Mode is not (CobraLightingMode.Off or CobraLightingMode.Wave))
            {
                Assert.That(viewModel.Status, Does.Contain("brightness 3/8"));
                Assert.That(viewModel.LightingSummary, Does.Contain("brightness 3/8"));
            }
            else
            {
                Assert.That(viewModel.Status, Does.Not.Contain("brightness"));
                Assert.That(viewModel.LightingSummary, Does.Not.Contain("brightness"));
            }
            if (mode.SupportsSpeed)
            {
                Assert.That(viewModel.Status, Does.Contain("speed 6/8"));
            }
        }
        Assert.That(sent.Count, Is.EqualTo(9));
    }

    [Test]
    public void ModeChangesUpdateAvailableControlsAndRetainStaticBrightness()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());
        List<string?> notifications = [];
        viewModel.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        viewModel.Brightness = 2;
        viewModel.Speed = 5;
        Assert.That(viewModel.CanChooseColor, Is.True);
        Assert.That(viewModel.CanAdjustBrightness, Is.True);
        Assert.That(viewModel.BrightnessDescription, Is.EqualTo("2 / 8"));

        foreach (LightingModeOption mode in viewModel.LightingModes)
        {
            viewModel.SelectedLightingMode = mode;
            Assert.That(viewModel.CanChooseColor, Is.EqualTo(mode.Mode is CobraLightingMode.Static or CobraLightingMode.Breathing));
            Assert.That(viewModel.CanAdjustBrightness,
                Is.EqualTo(mode.Mode is not (CobraLightingMode.Off or CobraLightingMode.Wave)));
            Assert.That(viewModel.CanAdjustSpeed, Is.EqualTo(mode.Mode is CobraLightingMode.Breathing or
                CobraLightingMode.Neon or CobraLightingMode.CycleBreathing or CobraLightingMode.Wave or
                CobraLightingMode.BreathingDpi or CobraLightingMode.MarqueeMixedColor));
        }
        Assert.That(notifications, Does.Contain(nameof(viewModel.CanChooseColor)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.CanAdjustBrightness)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.BrightnessDescription)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.CanAdjustSpeed)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.SpeedDescription)));
        Assert.That(viewModel.BrightnessDescription, Is.EqualTo("2 / 8"));
        Assert.That(viewModel.SpeedDescription, Is.EqualTo("5 / 8"));

        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Wave);
        Assert.That(viewModel.BrightnessDescription, Is.EqualTo("Fixed in this mode"));
        Assert.That(viewModel.CanAdjustSpeed, Is.True);

        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        Assert.That(viewModel.Brightness, Is.EqualTo(2));
        Assert.That(viewModel.CanAdjustSpeed, Is.False);
        Assert.That(viewModel.Speed, Is.EqualTo(5));
    }

    [TestCase(CobraLightingMode.Neon, true)]
    [TestCase(CobraLightingMode.CycleBreathing, true)]
    [TestCase(CobraLightingMode.Wave, false)]
    [TestCase(CobraLightingMode.MarqueeMixedColor, true)]
    public void MulticolorPreviewFollowsModeBrightness(CobraLightingMode mode, bool dims)
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());
        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(option => option.Mode == mode);
        Rapture.Desktop.Controls.LightingPreview preview = new() { CycleMode = viewModel.PreviewCycleMode };

        viewModel.Brightness = CobraLightingSettings.MinimumBrightness;
        preview.CycleOpacity = viewModel.PreviewCycleOpacity;
        Assert.That(preview.SolidBrush?.Opacity, dims ? Is.InRange(0.01, 0.99) : Is.EqualTo(1));
        Assert.That(preview.StripBrush?.Opacity, Is.EqualTo(preview.SolidBrush?.Opacity));

        viewModel.Brightness = CobraLightingSettings.MaximumBrightness;
        preview.CycleOpacity = viewModel.PreviewCycleOpacity;
        Assert.That(preview.SolidBrush?.Opacity, Is.EqualTo(1));
        Assert.That(preview.StripBrush?.Opacity, Is.EqualTo(1));
    }

    [TestCase(CobraLightingMode.StaticDpi, "holding each color steady")]
    [TestCase(CobraLightingMode.BreathingDpi, "fading each color in and out")]
    public void DpiModesUseTheirOwnPalettePreviews(CobraLightingMode mode, string description)
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { Speed = 7, Brightness = 1 };
        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(option => option.Mode == mode);
        Assert.That(viewModel.PreviewCycleMode, Is.EqualTo(mode));
        Assert.That(viewModel.PreviewCycleOpacity, Is.InRange(0.01, 0.99));
        viewModel.Brightness = CobraLightingSettings.MaximumBrightness;
        Assert.That(viewModel.PreviewCycleOpacity, Is.EqualTo(1));
        Assert.That(viewModel.LightingDescription, Does.Contain(description).And.Contain("default palette"));
        viewModel.SelectedLightingDirection = viewModel.LightingDirections[0];
        Assert.That(viewModel.IsPreviewDirectionReversed, Is.True);
        Assert.That(viewModel.LightingDescription, Does.Contain("wheel").And.Contain("Apply").And.Contain("blue"));
    }

    [Test]
    public async Task InFlightUpdateUsesSnapshotAndDisablesLightingControls()
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CobraLightingSettings? sent = null;
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, settings, _) =>
            {
                sent = settings;
                return completion.Task;
            }
        };
        using MainWindowViewModel viewModel = new(service) { SelectedDevice = supportedDevice };
        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        viewModel.Brightness = 4;
        Task apply = viewModel.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.CanAdjustBrightness, Is.False);
        Assert.That(viewModel.CanChooseColor, Is.False);
        Assert.That(viewModel.ApplyCommand.CanExecute(null), Is.False);
        viewModel.SelectedLightingMode = viewModel.LightingModes[0];
        viewModel.Brightness = 8;
        completion.SetResult();
        await apply.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(sent?.Mode, Is.EqualTo(CobraLightingMode.Static));
        Assert.That(sent?.Brightness, Is.EqualTo(4));
        Assert.That(viewModel.Status, Does.Contain("Static").And.Contain("4/8"));
    }

    [Test]
    public async Task InFlightAnimationRetainsSpeedAndDirectionAndDisablesControls()
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CobraLightingSettings? sent = null;
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, settings, _) =>
            {
                sent = settings;
                return completion.Task;
            }
        };
        using MainWindowViewModel viewModel = new(service) { SelectedDevice = supportedDevice, Speed = 7 };
        viewModel.SelectedLightingDirection = viewModel.LightingDirections[0];
        Task apply = viewModel.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.CanAdjustSpeed, Is.False);
        Assert.That(viewModel.CanAdjustDirection, Is.False);
        viewModel.Speed = 1;
        viewModel.SelectedLightingDirection = viewModel.LightingDirections[1];
        completion.SetResult();
        await apply.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(sent?.Speed, Is.EqualTo(7));
        Assert.That(sent?.Direction, Is.EqualTo(0));
        Assert.That(viewModel.Status, Does.Contain("speed 7/8"));
        Assert.That(viewModel.Status, Does.Contain("direction 0"));
        Assert.That(viewModel.CanAdjustSpeed, Is.True);
        Assert.That(viewModel.CanAdjustDirection, Is.True);
    }

    [Test]
    public async Task ApplyFailureIsVisibleAndControlsRecover()
    {
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, _, _) => throw new IOException("Disconnected")
        };
        using MainWindowViewModel viewModel = new(service) { SelectedDevice = supportedDevice };
        await viewModel.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.HasError, Is.True);
        Assert.That(viewModel.Status, Does.Contain("Could not apply lighting").And.Contain("Disconnected"));
        Assert.That(viewModel.IsBusy, Is.False);
        Assert.That(viewModel.ApplyCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void MissingModeOrUnsupportedDeviceDisablesApply()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService()) { SelectedDevice = supportedDevice };
        viewModel.SelectedLightingMode = null;
        Assert.That(viewModel.ApplyCommand.CanExecute(null), Is.False);
        viewModel.SelectedLightingMode = viewModel.LightingModes[0];
        viewModel.SelectedDevice = new CobraDeviceInfo("test-fa61", 0xfa61, 0x1001, 129);
        Assert.That(viewModel.ApplyCommand.CanExecute(null), Is.False);
    }
}
