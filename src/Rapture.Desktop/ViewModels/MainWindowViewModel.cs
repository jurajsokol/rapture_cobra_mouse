using System;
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

    public MainWindowViewModel(ICobraDeviceService devices)
    {
        this.devices = devices;
    }

    public ObservableCollection<CobraDeviceInfo> Devices { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(DeviceDescription))]
    private CobraDeviceInfo? selectedDevice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HexColor))]
    [NotifyPropertyChangedFor(nameof(PreviewBrush))]
    private Color selectedColor = Color.FromRgb(255, 180, 0);

    public string HexColor => $"#{SelectedColor.R:X2}{SelectedColor.G:X2}{SelectedColor.B:X2}";
    public IBrush PreviewBrush => new SolidColorBrush(SelectedColor);
    public bool CanApply => !IsBusy && SelectedDevice?.SupportsCapturedLighting == true;
    public string DeviceDescription => SelectedDevice?.SupportDescription ?? "No mouse selected";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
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
        if (IsBusy) return;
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
                Status = "Mouse detected. Color control currently uses the FA60 connection from the recorded capture.";
            }
            else
            {
                Status = "Mouse detected. Choose a color, then select Apply color.";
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
        if (!CanApply || SelectedDevice is not { } device)
        { 
            return;
        }
        RgbColor color = new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B);
        IsBusy = true;
        HasError = false;
        Status = $"Applying {color}…";
        try
        {
            await devices.ApplyColorAsync(device, color, lifetime.Token);
            Status = $"Sent {color} to profile 1 in Breathing mode. Check the color on your mouse.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception exception)
        { 
            ShowError("Could not apply color", exception); 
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

    public void Dispose() => lifetime.Cancel();
}

