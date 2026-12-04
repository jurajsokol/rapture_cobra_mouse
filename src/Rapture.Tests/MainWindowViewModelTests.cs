using Avalonia.Media;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class MainWindowViewModelTests
{
    private static readonly CobraDeviceInfo supportedDevice = new("test-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task GeneratedRefreshCommandUpdatesAvailabilityDuringDiscovery()
    {
        TaskCompletionSource<CobraDiscovery> discovery = new(TaskCreationOptions.RunContinuationsAsynchronously);
        StubCobraDeviceService service = new() { Discover = _ => discovery.Task };
        using MainWindowViewModel viewModel = new(service);
        int applyNotifications = 0;
        viewModel.ApplyCommand.CanExecuteChanged += (_, _) => applyNotifications++;

        Assert.That(viewModel.RefreshCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.ApplyCommand.CanExecute(null), Is.False);
        Task refresh = viewModel.RefreshCommand.ExecuteAsync(null);
        bool busyDuringDiscovery = viewModel.IsBusy;
        bool refreshEnabledDuringDiscovery = viewModel.RefreshCommand.CanExecute(null);
        discovery.SetResult(new CobraDiscovery([supportedDevice], []));
        await refresh.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(busyDuringDiscovery, Is.True);
        Assert.That(refreshEnabledDuringDiscovery, Is.False);
        Assert.That(viewModel.IsBusy, Is.False);
        Assert.That(viewModel.SelectedDevice, Is.EqualTo(supportedDevice));
        Assert.That(viewModel.ApplyCommand.CanExecute(null), Is.True);
        Assert.That(viewModel.RefreshCommand.CanExecute(null), Is.True);
        Assert.That(applyNotifications, Is.GreaterThan(0));
    }

    [Test]
    public async Task GeneratedApplyCommandUsesSelectedColorAndDisablesCommandsWhileSending()
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CobraDeviceInfo? receivedDevice = null;
        RgbColor receivedColor = default;
        StubCobraDeviceService service = new()
        {
            Apply = (device, color, _) =>
            {
                receivedDevice = device;
                receivedColor = color;
                return completion.Task;
            }
        };
        using MainWindowViewModel viewModel = new(service) { SelectedDevice = supportedDevice };
        viewModel.ChoosePresetCommand.Execute("#FFFF00");
        Task apply = viewModel.ApplyCommand.ExecuteAsync(null);
        bool busyDuringApply = viewModel.IsBusy;
        bool applyEnabledWhileSending = viewModel.ApplyCommand.CanExecute(null);
        bool refreshEnabledWhileSending = viewModel.RefreshCommand.CanExecute(null);
        completion.SetResult();
        await apply.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(receivedDevice, Is.EqualTo(supportedDevice));
        Assert.That(receivedColor, Is.EqualTo(new RgbColor(255, 255, 0)));
        Assert.That(busyDuringApply, Is.True);
        Assert.That(applyEnabledWhileSending, Is.False);
        Assert.That(refreshEnabledWhileSending, Is.False);
        Assert.That(viewModel.IsBusy, Is.False);
        Assert.That(viewModel.Status, Does.Contain("#FFFF00"));
    }

    [Test]
    public void GeneratedColorPropertyNotifiesPreviewAndPreservesOpaqueRgb()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());
        List<string?> notifications = [];
        viewModel.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

        viewModel.ChoosePresetCommand.Execute("#FFFF00");
        Assert.That(viewModel.HexColor, Is.EqualTo("#FFFF00"));
        Assert.That(notifications, Does.Contain(nameof(viewModel.SelectedColor)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.HexColor)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.PreviewBrush)));
        Assert.That(notifications, Does.Contain(nameof(viewModel.MousePreviewBrush)));

        viewModel.SelectedColor = Color.FromArgb(25, 1, 2, 3);
        Assert.That(viewModel.SelectedColor.A, Is.EqualTo(byte.MaxValue));
        Assert.That(viewModel.HexColor, Is.EqualTo("#010203"));
    }

    [TestCase(CobraLightingMode.Static)]
    [TestCase(CobraLightingMode.Breathing)]
    public void SolidColorBrightnessDimsTheMousePreviewAndPreservesTheSelectedColor(CobraLightingMode mode)
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());
        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(option => option.Mode == mode);
        viewModel.ChoosePresetCommand.Execute("#FFB400");
        List<string?> notifications = [];
        viewModel.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

        double previousOpacity = 0;
        for (int brightness = CobraLightingSettings.MinimumBrightness; brightness <= CobraLightingSettings.MaximumBrightness; brightness++)
        {
            viewModel.Brightness = brightness;
            ISolidColorBrush brush = (ISolidColorBrush)viewModel.MousePreviewBrush;
            Assert.That(brush.Opacity, Is.GreaterThan(previousOpacity));
            Assert.That(brush.Color, Is.EqualTo(viewModel.SelectedColor));
            previousOpacity = brush.Opacity;
        }

        Assert.That(previousOpacity, Is.EqualTo(1));
        Assert.That(notifications, Does.Contain(nameof(viewModel.MousePreviewBrush)));
        viewModel.Brightness = CobraLightingSettings.MinimumBrightness;
        Assert.That(viewModel.PreviewBrush.Opacity, Is.EqualTo(1));
        notifications.Clear();
        viewModel.SelectedLightingMode = viewModel.LightingModes.Single(option => option.Mode == CobraLightingMode.Off);
        Assert.That(viewModel.MousePreviewBrush.Opacity, Is.EqualTo(1));
        Assert.That(notifications, Does.Contain(nameof(viewModel.MousePreviewBrush)));
    }
}
