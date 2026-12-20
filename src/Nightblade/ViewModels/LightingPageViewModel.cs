using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nightblade.Controls;
using Nightblade.Device;
using static Nightblade.Device.NightbladeLightingDirection;

namespace Nightblade.ViewModels;

// The Lighting page: lighting effects, per-key painting, Apply / Sync to the keyboard and the device information.
public partial class LightingPageViewModel : ObservableObject
{
    private const string MissingDeviceStatus = "No supported GK600 was found. Check the USB connection and try again.";

    private readonly INightbladeDeviceService deviceService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDeviceInfo))]
    private NightbladeDeviceInfo? deviceInfo;

    [ObservableProperty]
    private string status = "Connect the GK600 over USB to apply lighting.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPreviewOff))]
    private LightingEffectEditor selectedEffect;

    private LightingEffectEditor lastActiveEffect;

    [ObservableProperty]
    private Color paintColor = Colors.CornflowerBlue;

    [ObservableProperty]
    private IReadOnlyDictionary<int, Color> keyColors = new Dictionary<int, Color>();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(SynchronizeLightingCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReadDeviceInfoCommand))]
    private bool isBusy;

    public LightingPageViewModel(INightbladeDeviceService deviceService)
    {
        this.deviceService = deviceService;
        lastActiveEffect = Effects[1];
        selectedEffect = lastActiveEffect;
    }

    public bool HasDeviceInfo => DeviceInfo is not null;

    public IReadOnlyList<LightingEffectEditor> Effects { get; } =
    [
        new(NightbladeLightingMode.Off, "Off", supportsColor: false, supportsSpeed: false, multicolor: false),
        new(NightbladeLightingMode.Static, "Static", supportsSpeed: false, multicolor: false),
        new(NightbladeLightingMode.SingleOn, "Single on"),
        new(NightbladeLightingMode.SingleOff, "Single off"),
        new(NightbladeLightingMode.Glittering, "Glittering"),
        new(NightbladeLightingMode.Falling, "Falling"),
        new(NightbladeLightingMode.Colourful, "Colourful", supportsColor: false),
        new(NightbladeLightingMode.Breathing, "Breathing", multicolor: false),
        new(NightbladeLightingMode.Spectrum, "Spectrum", supportsColor: false),
        new(NightbladeLightingMode.Outward, "Outward"),
        new(NightbladeLightingMode.Scrolling, "Scrolling", directions: [Down, Up]),
        new(NightbladeLightingMode.Rolling, "Rolling", directions: [Right, Left]),
        new(NightbladeLightingMode.Rotating, "Rotating"),
        new(NightbladeLightingMode.Explode, "Explode"),
        new(NightbladeLightingMode.Launch, "Launch"),
        new(NightbladeLightingMode.Ripples, "Ripples"),
        new(NightbladeLightingMode.Flowing, "Flowing", directions: [Right, Left]),
        new(NightbladeLightingMode.Pulsating, "Pulsating"),
        new(NightbladeLightingMode.Tilt, "Tilt", directions: [Right, Left]),
        new(NightbladeLightingMode.Shuttle, "Shuttle"),
        new(NightbladeLightingMode.Custom, "Per-key", supportsColor: false, supportsSpeed: false, multicolor: false)
    ];

    public bool IsPreviewOff => SelectedEffect.Mode == NightbladeLightingMode.Off;

    partial void OnSelectedEffectChanged(LightingEffectEditor value)
    {
        if (value.Mode != NightbladeLightingMode.Off)
        {
            lastActiveEffect = value;
        }
    }

    [RelayCommand]
    private void ToggleLighting()
    {
        SelectedEffect = IsPreviewOff ? lastActiveEffect : Effects[0];
    }

    private bool CanCommunicate() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanCommunicate))]
    private async Task ApplyLightingAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        Status = "Applying keyboard lighting…";
        try
        {
            NightbladeLightingSettings settings = new(SelectedEffect.Mode,
                Effects.Where(effect => effect.Mode != NightbladeLightingMode.Off)
                    .Select(effect => effect.CreateSettings()).ToArray(),
                KeyColors.ToDictionary(entry => entry.Key,
                    entry => new NightbladeRgbColor(entry.Value.R, entry.Value.G, entry.Value.B)));
            Status = await deviceService.ApplyLightingAsync(settings, cancellationToken)
                ? "Lighting applied to the keyboard."
                : MissingDeviceStatus;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Status = "Lighting upload cancelled.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCommunicate))]
    private async Task SynchronizeLightingAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        Status = "Sending lighting sync commands…";
        try
        {
            Status = await deviceService.SynchronizeLightingAsync(cancellationToken)
                ? "Lighting sync commands sent to the keyboard."
                : MissingDeviceStatus;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Status = "Lighting sync cancelled.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void PaintKey(int index)
    {
        Dictionary<int, Color> updated = new(KeyColors)
        {
            [index] = PaintColor
        };
        KeyColors = updated;
    }

    [RelayCommand]
    private void FillKeys() => KeyColors = KeyboardLayout.Default.Keys.ToDictionary(key => key.LightingIndex, _ => PaintColor);

    [RelayCommand]
    private void ClearKeys() => KeyColors = new Dictionary<int, Color>();

    [RelayCommand(CanExecute = nameof(CanCommunicate))]
    private async Task ReadDeviceInfoAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        DeviceInfo = null;
        Status = "Reading device information…";
        try
        {
            DeviceInfo = await deviceService.ReadInfoAsync(cancellationToken);
            Status = DeviceInfo is null
                ? MissingDeviceStatus
                : "Device information verified.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Status = "Device information read cancelled.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
