using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly ICobraDeviceService devices;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? batteryLifetime;
    private readonly Dictionary<int, CobraLightingSettings> profileSelections = [];

    public MainWindowViewModel(ICobraDeviceService devices)
    {
        this.devices = devices;
    }

    public ObservableCollection<CobraDeviceInfo> Devices { get; } = [];

    public IReadOnlyList<MouseProfileOption> Profiles { get; } = Array.AsReadOnly<MouseProfileOption>(
    [
        new(1, "Profile 1"),
        new(2, "Profile 2"),
        new(3, "Profile 3"),
        new(4, "Profile 4"),
        new(5, "Profile 5")
    ]);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    private MouseProfileOption? selectedProfile = new(1, "Profile 1");

    partial void OnSelectedProfileChanging(MouseProfileOption? value)
    {
        if (SelectedProfile is { } previous && SelectedLightingMode is { } mode)
        {
            profileSelections[previous.Number] = new CobraLightingSettings(mode.Mode,
                new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B), Brightness, Speed,
                previous.Number);
        }
    }

    partial void OnSelectedProfileChanged(MouseProfileOption? value)
    {
        if (value is null)
        {
            return;
        }

        CobraLightingSettings settings = profileSelections.GetValueOrDefault(value.Number)
            ?? new CobraLightingSettings(CobraLightingMode.Breathing, new RgbColor(255, 180, 0),
                profile: value.Number);
        SelectedLightingMode = LightingModes.Single(mode => mode.Mode == settings.Mode);
        SelectedColor = Color.FromRgb(settings.Color.Red, settings.Color.Green, settings.Color.Blue);
        Brightness = settings.Brightness;
        Speed = settings.Speed;
    }

    public IReadOnlyList<LightingModeOption> LightingModes { get; } = Array.AsReadOnly<LightingModeOption>(
    [
        new(CobraLightingMode.Off, "Off"),
        new(CobraLightingMode.Static, "Static"),
        new(CobraLightingMode.Breathing, "Breathing"),
        new(CobraLightingMode.Neon, "Neon"),
        new(CobraLightingMode.CycleBreathing, "Cycle breathing"),
        new(CobraLightingMode.Wave, "Wave"),
        new(CobraLightingMode.MarqueeMixedColor, "Marquee mixed color")
    ]);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(CanAdjustBrightness))]
    [NotifyPropertyChangedFor(nameof(CanAdjustSpeed))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(BrightnessDescription))]
    [NotifyPropertyChangedFor(nameof(SpeedDescription))]
    private LightingModeOption? selectedLightingMode = new(CobraLightingMode.Breathing, "Breathing");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedDescription))]
    private int speed = CobraLightingSettings.DefaultSpeed;

    partial void OnSpeedChanged(int value)
    {
        Speed = Math.Clamp(value, CobraLightingSettings.MinimumSpeed, CobraLightingSettings.MaximumSpeed);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BrightnessDescription))]
    private int brightness = CobraLightingSettings.MaximumBrightness;

    partial void OnBrightnessChanged(int value)
    {
        Brightness = Math.Clamp(value, CobraLightingSettings.MinimumBrightness,
            CobraLightingSettings.MaximumBrightness);
    }

    public bool CanChooseColor => !IsBusy && SelectedLightingMode?.SupportsColor == true;
    public bool CanAdjustBrightness => !IsBusy && SelectedLightingMode?.SupportsBrightness == true;
    public bool CanAdjustSpeed => !IsBusy && SelectedLightingMode?.SupportsSpeed == true;
    public string SpeedDescription => SelectedLightingMode?.SupportsSpeed == true
        ? $"{Speed} / {CobraLightingSettings.MaximumSpeed}"
        : "No animation in this mode";
    public string BrightnessDescription => SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.Static => $"{Brightness} / {CobraLightingSettings.MaximumBrightness}",
        CobraLightingMode.Off => "Off",
        null => "Select a mode",
        _ => "Fixed at maximum for this effect"
    };
    public string LightingDescription => SelectedProfile is null ? "Choose a target profile." : SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.Off => $"Turns off the lighting on profile {SelectedProfile.Number}.",
        CobraLightingMode.Static => $"Applies your color and brightness to profile {SelectedProfile.Number}.",
        CobraLightingMode.Breathing => $"Breathes your selected color on profile {SelectedProfile.Number}.",
        null => "Choose a lighting mode.",
        _ => $"Applies this multicolor effect to profile {SelectedProfile.Number}. The effect chooses its own colors."
    };

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(DeviceDescription))]
    private CobraDeviceInfo? selectedDevice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    private int? batteryPercentage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    private bool? isMouseAwake;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    private string batteryStatus = "Select a mouse to read its battery.";

    public string BatteryDescription =>
        (BatteryPercentage is int percentage ? $"Battery: {percentage}%" : BatteryStatus) +
        (IsMouseAwake == false ? " · Asleep" : "");

    partial void OnSelectedDeviceChanged(CobraDeviceInfo? value)
    {
        batteryLifetime?.Cancel();
        batteryLifetime?.Dispose();
        batteryLifetime = null;
        BatteryPercentage = null;
        IsMouseAwake = null;
        BatteryStatus = value is null ? "Select a mouse to read its battery." : "Waiting for battery report…";
        if (value is not null)
        {
            batteryLifetime = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            _ = WatchBatteryAsync(value, batteryLifetime.Token);
        }
    }

    private async Task WatchBatteryAsync(CobraDeviceInfo device, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (CobraBatteryStatus update in devices.WatchBatteryAsync(device, cancellationToken))
            {
                // A cancelled reader can finish after a new mouse has been selected.
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                if (update.Percentage is int percentage)
                {
                    BatteryPercentage = percentage;
                }
                if (update.IsAwake is bool awake)
                {
                    IsMouseAwake = awake;
                }
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                BatteryPercentage = null;
                IsMouseAwake = null;
                BatteryStatus = "Battery monitor stopped. Refresh devices to reconnect.";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                BatteryPercentage = null;
                IsMouseAwake = null;
                BatteryStatus = $"Battery unavailable: {exception.Message}";
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HexColor))]
    [NotifyPropertyChangedFor(nameof(PreviewBrush))]
    private Color selectedColor = Color.FromRgb(255, 180, 0);

    public string HexColor => $"#{SelectedColor.R:X2}{SelectedColor.G:X2}{SelectedColor.B:X2}";
    public IBrush PreviewBrush => new SolidColorBrush(SelectedColor);
    public bool CanApply => !IsBusy && SelectedDevice?.SupportsCapturedLighting == true &&
        SelectedLightingMode is not null && SelectedProfile is not null;
    public string DeviceDescription => SelectedDevice?.SupportDescription ?? "No mouse selected";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(CanAdjustBrightness))]
    [NotifyPropertyChangedFor(nameof(CanAdjustSpeed))]
    private bool isBusy;

    [ObservableProperty]
    private string status = "Refresh devices to find your Cobra Stealth.";

    [ObservableProperty]
    private bool hasError;

    partial void OnSelectedColorChanged(Color value)
    {
        if (value.A != byte.MaxValue)
        {
            SelectedColor = Color.FromRgb(value.R, value.G, value.B);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }
        IsBusy = true;
        HasError = false;
        Status = "Looking for your mouse…";
        try
        {
            string? previousPath = SelectedDevice?.DevicePath;
            CobraDiscovery result = await devices.DiscoverAsync(lifetime.Token);
            Devices.Clear();
            foreach (CobraDeviceInfo device in result.Devices)
            { 
                Devices.Add(device);
            }
            // Restart the reader even when refreshing the same selected device.
            SelectedDevice = null;
            SelectedDevice = Devices.FirstOrDefault(d => d.DevicePath == previousPath)
                             ?? Devices.FirstOrDefault();
            if (result.Warnings.Count > 0)
            {
                HasError = true;
                Status = $"Some mouse interfaces could not be inspected. {result.Warnings[0]}";
            }
            else if (SelectedDevice is null)
            {
                Status = "No Cobra configuration interface found. Connect the mouse or receiver, then refresh.";
            }
            else if (!Devices.Any(d => d.SupportsCapturedLighting))
            {
                Status = "Mouse detected. Lighting control currently uses the FA60 connection from the recorded capture.";
            }
            else
            {
                Status = "Mouse detected. Choose lighting settings, then select Apply lighting.";
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception exception)
        {
            SelectedDevice = null;
            Devices.Clear();
            ShowError("Device discovery failed", exception);
        }
        finally { IsBusy = false; }
    }

    private bool CanRefresh() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (!CanApply || SelectedDevice is not { } device || SelectedLightingMode is not { } mode ||
            SelectedProfile is not { } profile)
        { 
            return;
        }
        RgbColor color = new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B);
        CobraLightingSettings settings = new(mode.Mode, color, Brightness, Speed, profile.Number);
        string selection = mode.Mode switch
        {
            CobraLightingMode.Static => $"{mode.Name}, {color}, brightness {settings.Brightness}/8",
            CobraLightingMode.Breathing => $"{mode.Name}, {color}, speed {settings.Speed}/8",
            _ => mode.Name
        };
        if (mode.SupportsSpeed && mode.Mode != CobraLightingMode.Breathing)
        {
            selection += $", speed {settings.Speed}/8";
        }
        IsBusy = true;
        HasError = false;
        Status = $"Applying {selection} to profile {settings.Profile}…";
        try
        {
            await devices.ApplyLightingAsync(device, settings, lifetime.Token);
            Status = $"Sent {selection} to profile {settings.Profile}. Check the lighting on your mouse.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception exception)
        { 
            ShowError("Could not apply lighting", exception);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void ChoosePreset(object? parameter)
    {
        if (RgbColor.TryParse(parameter as string, out RgbColor color))
        { 
            SelectedColor = Color.FromRgb(color.Red, color.Green, color.Blue);
        }
    }

    private void ShowError(string context, Exception exception)
    {
        HasError = true;
        Status = $"{context}: {exception.Message}";
        if (exception is UnauthorizedAccessException)
        { 
            Status += " Check device permissions; on Linux, install the project's udev rule.";
        }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        batteryLifetime?.Dispose();
    }
}

