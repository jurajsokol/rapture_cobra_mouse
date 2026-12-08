using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Services;

public sealed partial class DeviceSession : ObservableObject, IDeviceSession
{
    private readonly ICobraDeviceService devices;
    private readonly ILocalizer localizer;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? batteryLifetime;
    private int activeProfileReportVersion;
    private bool isDisposed;
    // Status texts are rebuilt from these when the language changes.
    private Func<string>? statusFactory;
    private Func<string>? batteryStatusFactory;

    public DeviceSession(ICobraDeviceService devices, ILocalizer localizer)
    {
        this.devices = devices;
        this.localizer = localizer;

        Profiles = Array.AsReadOnly<MouseProfileOption>(
        [
            new(1, GetProfileName(1)),
            new(2, GetProfileName(2)),
            new(3, GetProfileName(3)),
            new(4, GetProfileName(4)),
            new(5, GetProfileName(5))
        ]);

        // Set on the backing field on purpose, so no change handlers run yet.
#pragma warning disable MVVMTK0034
        selectedProfile = Profiles[0];
#pragma warning restore MVVMTK0034

        SetStatus(() => localizer["Status_Initial"]);
        SetBatteryStatus(() => localizer["Battery_SelectMouse"]);
        localizer.CultureChanged += OnCultureChanged;
    }

    public event EventHandler? SelectedDeviceChanged;

    public event EventHandler? SelectedProfileChanged;

    public ObservableCollection<CobraDeviceInfo> Devices { get; } = [];

    public IReadOnlyList<MouseProfileOption> Profiles { get; }

    public CancellationToken Lifetime => lifetime.Token;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsSelection))]
    private CobraDeviceInfo? selectedDevice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsSelection))]
    private MouseProfileOption? selectedProfile;

    [ObservableProperty]
    private MouseProfileOption? activeProfile;

    [ObservableProperty]
    private int? batteryPercentage;

    [ObservableProperty]
    private bool? isMouseAwake;

    [ObservableProperty]
    private string batteryStatus = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeSelection))]
    private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChangeSelection))]
    private bool isResolvingChanges;

    [ObservableProperty]
    private string status = "";

    [ObservableProperty]
    private bool hasError;

    public bool CanChangeSelection => !IsBusy && !IsResolvingChanges;

    public bool NeedsSelection => SelectedDevice is null || SelectedProfile is null;

    partial void OnSelectedProfileChanged(MouseProfileOption? value)
    {
        SelectedProfileChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnActiveProfileChanged(MouseProfileOption? oldValue, MouseProfileOption? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsActive = false;
        }
        if (newValue is not null)
        {
            newValue.IsActive = true;
        }
    }

    partial void OnSelectedDeviceChanged(CobraDeviceInfo? value)
    {
        activeProfileReportVersion++;
        ActiveProfile = null;
        SelectedDeviceChanged?.Invoke(this, EventArgs.Empty);
        batteryLifetime?.Cancel();
        batteryLifetime?.Dispose();
        batteryLifetime = null;
        BatteryPercentage = null;
        IsMouseAwake = null;
        SetBatteryStatus(value is null
            ? () => localizer["Battery_SelectMouse"]
            : () => localizer["Battery_Waiting"]);
        if (value is not null)
        {
            batteryLifetime = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            _ = WatchDeviceAsync(value, batteryLifetime.Token);
        }
    }

    private async Task WatchDeviceAsync(CobraDeviceInfo device, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (CobraDeviceStatus update in devices.WatchDeviceAsync(device, cancellationToken))
            {
                // A cancelled reader can finish after a new mouse has been selected.
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                if (update.Battery?.Percentage is int percentage)
                {
                    BatteryPercentage = percentage;
                }
                if (update.Battery?.IsAwake is bool awake)
                {
                    IsMouseAwake = awake;
                }
                if (update.ActiveProfile is int number &&
                    Profiles.FirstOrDefault(profile => profile.Number == number) is { } reported)
                {
                    activeProfileReportVersion++;
                    ActiveProfile = reported;
                }
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                BatteryPercentage = null;
                IsMouseAwake = null;
                ActiveProfile = null;
                SetBatteryStatus(() => localizer["Battery_Stopped"]);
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
                ActiveProfile = null;
                string message = exception.Message;
                SetBatteryStatus(() => localizer.Format("Battery_Unavailable", message));
            }
        }
    }

    public int BeginProfileWrite() => activeProfileReportVersion;

    public void RecordProfileWrite(CobraDeviceInfo device, int profile, int reportVersion)
    {
        // Prefer a device report received during the write over the locally requested state.
        if (SelectedDevice == device && activeProfileReportVersion == reportVersion)
        {
            ActiveProfile = Profiles.First(option => option.Number == profile);
        }
    }

    public void SetStatus(Func<string> factory)
    {
        statusFactory = factory;
        Status = factory();
    }

    public Func<string> CaptureStatus()
    {
        Func<string>? factory = statusFactory;
        string text = Status;
        return factory ?? (() => text);
    }

    public void ShowError(string contextKey, Exception exception)
    {
        HasError = true;
        string message = exception.Message;
        bool isPermissionError = exception is UnauthorizedAccessException;
        SetStatus(() =>
        {
            string text = localizer.Format("Error_Format", localizer[contextKey], message);
            return isPermissionError ? $"{text} {localizer["Error_PermissionsHint"]}" : text;
        });
    }

    private void SetBatteryStatus(Func<string> factory)
    {
        batteryStatusFactory = factory;
        BatteryStatus = factory();
    }

    private string GetProfileName(int number) => localizer.Format("Profile_Name", number);

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        foreach (MouseProfileOption profile in Profiles)
        {
            profile.Name = GetProfileName(profile.Number);
        }
    }

    public void RefreshLocalizedText()
    {
        if (statusFactory is not null)
        {
            Status = statusFactory();
        }
        if (batteryStatusFactory is not null)
        {
            BatteryStatus = batteryStatusFactory();
        }
    }

    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }
        isDisposed = true;
        localizer.CultureChanged -= OnCultureChanged;
        lifetime.Cancel();
        batteryLifetime?.Dispose();
    }
}
