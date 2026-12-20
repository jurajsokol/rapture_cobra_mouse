using Avalonia.Media;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class LightingViewModelTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public void RecentColorsKeepFiveDistinctCustomValuesAndIgnoreInvalidInput()
    {
        using MainWindowViewModel window = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        LightingPageViewModel page = window.LightingPage;
        foreach (string hex in new[] { "#112233", "#002233", "#112244", "#445566", "#000000", "#aabbcc", "#445566", "#FFB400", "#" })
        {
            page.HexInput = hex;
            page.CommitColor();
        }
        Assert.That(page.RecentColors.Select(color => color.Hex),
            Is.EqualTo(new[] { "#445566", "#AABBCC", "#000000", "#112244", "#002233" }));
        Assert.That(page.IsHexInputInvalid, Is.True);
    }

    [Test]
    public void PauseAndPowerPreserveTheEffectWithoutWriting()
    {
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, _, _) => throw new InvalidOperationException("Unexpected device write")
        };
        using MainWindowViewModel window = MainWindowViewModelFactory.Create(service);
        window.Session.SelectedDevice = supportedDevice;
        LightingPageViewModel page = window.LightingPage;
        page.IsPreviewPaused = true;
        Assert.That(page.IsLightingDirty, Is.False);
        page.SelectedLightingMode = page.LightingModes.Single(option => option.Mode == CobraLightingMode.Wave);
        Assert.That(page.ShowsDirection, Is.True);
        page.ToggleLightingCommand.Execute(null);
        Assert.That(page.IsPreviewOff, Is.True);
        Assert.That(page.ShowsDirection, Is.False);
        page.ToggleLightingCommand.Execute(null);
        Assert.That(page.SelectedLightingMode?.Mode, Is.EqualTo(CobraLightingMode.Wave));
        Assert.That(page.IsPreviewPaused, Is.True);
    }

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
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.SelectedColor = Color.FromRgb(10, 20, 30);
        viewModel.LightingPage.Brightness = 3;
        viewModel.LightingPage.Speed = 6;
        Assert.That(viewModel.LightingPage.LightingModes.Select(mode => mode.Name), Is.EqualTo(new[]
        {
            "Off", "Static", "Breathing", "Neon", "Cycle breathing", "Static (DPI)", "Breathing (DPI)",
            "Wave", "Marquee mixed color"
        }));
        foreach (LightingModeOption mode in viewModel.LightingPage.LightingModes)
        {
            int before = sent.Count;
            viewModel.LightingPage.SelectedLightingMode = mode;
            Assert.That(sent.Count, Is.EqualTo(before));
            await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
            Assert.That(sent[^1], Is.EqualTo(new CobraLightingSettings(mode.Mode, new RgbColor(10, 20, 30), 3, 6)));
            Assert.That(viewModel.Session.Status, Does.Contain(mode.Name));
            if (mode.Mode is not (CobraLightingMode.Off or CobraLightingMode.Wave))
            {
                Assert.That(viewModel.Session.Status, Does.Contain("brightness 3/8"));
                Assert.That(viewModel.LightingPage.LightingSummary, Does.Contain("brightness 3/8"));
            }
            else
            {
                Assert.That(viewModel.Session.Status, Does.Not.Contain("brightness"));
                Assert.That(viewModel.LightingPage.LightingSummary, Does.Not.Contain("brightness"));
            }
            if (mode.SupportsSpeed)
            {
                Assert.That(viewModel.Session.Status, Does.Contain("speed 6/8"));
            }
        }
        Assert.That(sent.Count, Is.EqualTo(9));
    }

    [Test]
    public void ModeChangesUpdateAvailableControlsAndRetainStaticBrightness()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        List<string?> notifications = [];
        viewModel.LightingPage.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        viewModel.LightingPage.Brightness = 2;
        viewModel.LightingPage.Speed = 5;
        Assert.That(viewModel.LightingPage.CanChooseColor, Is.True);
        Assert.That(viewModel.LightingPage.CanAdjustBrightness, Is.True);
        Assert.That(viewModel.LightingPage.BrightnessDescription, Is.EqualTo("2 / 8"));

        foreach (LightingModeOption mode in viewModel.LightingPage.LightingModes)
        {
            viewModel.LightingPage.SelectedLightingMode = mode;
            Assert.That(viewModel.LightingPage.CanChooseColor, Is.EqualTo(mode.Mode is CobraLightingMode.Static or CobraLightingMode.Breathing));
            Assert.That(viewModel.LightingPage.CanAdjustBrightness,
                Is.EqualTo(mode.Mode is not (CobraLightingMode.Off or CobraLightingMode.Wave)));
            Assert.That(viewModel.LightingPage.CanAdjustSpeed, Is.EqualTo(mode.Mode is CobraLightingMode.Breathing or
                CobraLightingMode.Neon or CobraLightingMode.CycleBreathing or CobraLightingMode.Wave or
                CobraLightingMode.BreathingDpi or CobraLightingMode.MarqueeMixedColor));
        }
        Assert.That(notifications, Does.Contain(nameof(viewModel.LightingPage.CanChooseColor)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.LightingPage.CanAdjustBrightness)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.LightingPage.BrightnessDescription)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.LightingPage.CanAdjustSpeed)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.LightingPage.SpeedDescription)));
        Assert.That(viewModel.LightingPage.BrightnessDescription, Is.EqualTo("2 / 8"));
        Assert.That(viewModel.LightingPage.SpeedDescription, Is.EqualTo("5 / 8"));

        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Wave);
        Assert.That(viewModel.LightingPage.BrightnessDescription, Is.EqualTo("Fixed in this mode"));
        Assert.That(viewModel.LightingPage.CanAdjustSpeed, Is.True);

        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        Assert.That(viewModel.LightingPage.Brightness, Is.EqualTo(2));
        Assert.That(viewModel.LightingPage.CanAdjustSpeed, Is.False);
        Assert.That(viewModel.LightingPage.Speed, Is.EqualTo(5));
    }

    [Test]
    public void BodyGlowAndStripWidthFollowBrightnessExceptForOffAndWave()
    {
        using MainWindowViewModel window = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        LightingPageViewModel lighting = window.LightingPage;
        foreach (LightingModeOption option in lighting.LightingModes)
        {
            lighting.SelectedLightingMode = option;
            lighting.Brightness = CobraLightingSettings.MinimumBrightness;
            double lowGlow = lighting.PreviewGlow;
            double lowWidth = lighting.PreviewStripWidth;
            lighting.Brightness = CobraLightingSettings.MaximumBrightness;
            if (option.Mode is CobraLightingMode.Off or CobraLightingMode.Wave)
            {
                Assert.That(lighting.PreviewGlow, Is.EqualTo(lowGlow));
                Assert.That(lighting.PreviewStripWidth, Is.EqualTo(lowWidth));
                Assert.That(lowGlow, Is.EqualTo(option.Mode == CobraLightingMode.Off ? 0 : 1));
            }
            else
            {
                Assert.That(lighting.PreviewGlow, Is.GreaterThan(lowGlow), option.Name);
                Assert.That(lighting.PreviewStripWidth, Is.GreaterThan(lowWidth), option.Name);
            }
        }
    }

    [TestCase(CobraLightingMode.Neon, true)]
    [TestCase(CobraLightingMode.CycleBreathing, true)]
    [TestCase(CobraLightingMode.Wave, false)]
    [TestCase(CobraLightingMode.MarqueeMixedColor, true)]
    public void MulticolorPreviewFollowsModeBrightness(CobraLightingMode mode, bool dims)
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(option => option.Mode == mode);
        Rapture.Desktop.Controls.LightingPreview preview = new() { CycleMode = viewModel.LightingPage.PreviewCycleMode };

        viewModel.LightingPage.Brightness = CobraLightingSettings.MinimumBrightness;
        preview.CycleOpacity = viewModel.LightingPage.PreviewCycleOpacity;
        Assert.That(preview.SolidBrush?.Opacity, dims ? Is.InRange(0.01, 0.99) : Is.EqualTo(1));
        Assert.That(preview.StripBrush?.Opacity, Is.EqualTo(preview.SolidBrush?.Opacity));

        viewModel.LightingPage.Brightness = CobraLightingSettings.MaximumBrightness;
        preview.CycleOpacity = viewModel.LightingPage.PreviewCycleOpacity;
        Assert.That(preview.SolidBrush?.Opacity, Is.EqualTo(1));
        Assert.That(preview.StripBrush?.Opacity, Is.EqualTo(1));
    }

    [TestCase(CobraLightingMode.StaticDpi, "holding each color steady")]
    [TestCase(CobraLightingMode.BreathingDpi, "fading each color in and out")]
    public void DpiModesUseTheirOwnPalettePreviews(CobraLightingMode mode, string description)
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.LightingPage.Speed = 7;
        viewModel.LightingPage.Brightness = 1;
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(option => option.Mode == mode);
        Assert.That(viewModel.LightingPage.PreviewCycleMode, Is.EqualTo(mode));
        Assert.That(viewModel.LightingPage.PreviewCycleOpacity, Is.InRange(0.01, 0.99));
        viewModel.LightingPage.Brightness = CobraLightingSettings.MaximumBrightness;
        Assert.That(viewModel.LightingPage.PreviewCycleOpacity, Is.EqualTo(1));
        Assert.That(viewModel.LightingPage.LightingDescription, Does.Contain(description).And.Contain("default palette"));
        viewModel.LightingPage.SelectedLightingDirection = viewModel.LightingPage.LightingDirections[0];
        Assert.That(viewModel.LightingPage.IsPreviewDirectionReversed, Is.True);
        Assert.That(viewModel.LightingPage.LightingDescription, Does.Contain("wheel").And.Contain("Apply").And.Contain("blue"));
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
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
        viewModel.LightingPage.Brightness = 4;
        Task apply = viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.LightingPage.CanAdjustBrightness, Is.False);
        Assert.That(viewModel.LightingPage.CanChooseColor, Is.False);
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.False);
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes[0];
        viewModel.LightingPage.Brightness = 8;
        completion.SetResult();
        await apply.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(sent?.Mode, Is.EqualTo(CobraLightingMode.Static));
        Assert.That(sent?.Brightness, Is.EqualTo(4));
        Assert.That(viewModel.Session.Status, Does.Contain("Static").And.Contain("4/8"));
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
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.Speed = 7;
        viewModel.LightingPage.SelectedLightingDirection = viewModel.LightingPage.LightingDirections[0];
        Task apply = viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.LightingPage.CanAdjustSpeed, Is.False);
        Assert.That(viewModel.LightingPage.CanAdjustDirection, Is.False);
        viewModel.LightingPage.Speed = 1;
        viewModel.LightingPage.SelectedLightingDirection = viewModel.LightingPage.LightingDirections[1];
        completion.SetResult();
        await apply.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(sent?.Speed, Is.EqualTo(7));
        Assert.That(sent?.Direction, Is.EqualTo(0));
        Assert.That(viewModel.Session.Status, Does.Contain("speed 7/8"));
        Assert.That(viewModel.Session.Status, Does.Contain("direction 0"));
        Assert.That(viewModel.LightingPage.CanAdjustSpeed, Is.True);
        Assert.That(viewModel.LightingPage.CanAdjustDirection, Is.True);
    }

    [Test]
    public async Task ApplyFailureIsVisibleAndControlsRecover()
    {
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, _, _) => throw new IOException("Disconnected")
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = supportedDevice;
        await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.Session.HasError, Is.True);
        Assert.That(viewModel.Session.Status, Does.Contain("Could not apply lighting").And.Contain("Disconnected"));
        Assert.That(viewModel.Session.IsBusy, Is.False);
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.True);
    }

    [Test]
    public void MissingModeOrUnsupportedDeviceDisablesApply()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        viewModel.Session.SelectedDevice = supportedDevice;
        viewModel.LightingPage.SelectedLightingMode = null;
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.False);
        viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes[0];
        viewModel.Session.SelectedDevice = new CobraDeviceInfo("test-fa61", 0xfa61, 0x1001, 129);
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.False);
    }
}
