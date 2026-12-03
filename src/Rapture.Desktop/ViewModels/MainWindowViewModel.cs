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
using Rapture.Desktop.Services;

namespace Rapture.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private const string noChangesLabel = "No changes";
    private const string buttonMappingUnsupported = "Button mapping is not supported yet";
    private static readonly RgbColor sampleColor = new(255, 180, 0);

    private readonly ICobraDeviceService devices;
    private readonly IAppSettingsStore settingsStore;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? batteryLifetime;
    private AppSettings appSettings;
    private bool isSyncingHexInput;
    private readonly Dictionary<int, CobraLightingSettings> profileSelections = [];
    private readonly Dictionary<(string DevicePath, int Profile), CobraLightingSettings> appliedLighting = [];
    private readonly Dictionary<(string DevicePath, int Profile), PollingRateOption> pollingRateSelections = [];
    private readonly Dictionary<(string DevicePath, int Profile), int> appliedPollingRates = [];
    private readonly Dictionary<(string DevicePath, int Profile), IReadOnlyList<DpiStageViewModel>> dpiSelections = [];

    public MainWindowViewModel(ICobraDeviceService devices)
        : this(devices, new InMemoryAppSettingsStore())
    {
    }

    public MainWindowViewModel(ICobraDeviceService devices, IAppSettingsStore settingsStore)
    {
        this.devices = devices;
        this.settingsStore = settingsStore;
        appSettings = settingsStore.Load();
        // Loading the theme only changes the UI; it never sends anything to the mouse.
        IsDarkTheme = appSettings.Theme != AppTheme.Light;
        UpdateChangeState();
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

    // Nine mockup presets plus Yellow, a color verified by USB capture.
    public IReadOnlyList<ColorPresetOption> ColorPresets { get; } = Array.AsReadOnly<ColorPresetOption>(
    [
        new("Amber", "#FFB400"),
        new("Orange", "#FF6A00"),
        new("Red", "#FF3B3B"),
        new("Pink", "#FF4FD8"),
        new("Violet", "#8B5CF6"),
        new("Blue", "#3B82F6"),
        new("Cyan", "#22D3EE"),
        new("Lime", "#9BE15D"),
        new("White", "#FFFFFF"),
        new("Yellow", "#FFFF00")
    ]);

    // ---------------------------------------------------------------- Theme

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeToggleLabel))]
    private bool isDarkTheme = true;

    public string ThemeToggleLabel => IsDarkTheme ? "Switch to light theme" : "Switch to dark theme";

    partial void OnIsDarkThemeChanged(bool value)
    {
        AppSettings updated = appSettings with { Theme = value ? AppTheme.Dark : AppTheme.Light };
        if (updated != appSettings)
        {
            appSettings = updated;
            settingsStore.Save(updated);
        }
    }

    // Changes only the app theme. Sends nothing to the mouse.
    [RelayCommand]
    private void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
    }

    // ---------------------------------------------------------------- Profile

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(CanEditPerformance))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    private MouseProfileOption? selectedProfile = new(1, "Profile 1");

    partial void OnSelectedProfileChanging(MouseProfileOption? value)
    {
        if (SelectedProfile is { } previous && SelectedLightingMode is { } mode)
        {
            profileSelections[previous.Number] = new CobraLightingSettings(mode.Mode,
                new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B), Brightness, Speed,
                previous.Number, SelectedLightingDirection?.Value ?? CobraLightingSettings.DefaultDirection);
        }
    }

    partial void OnSelectedProfileChanged(MouseProfileOption? value)
    {
        LoadPerformanceSelection();
        if (value is not null)
        {
            LoadLightingSelection(profileSelections.GetValueOrDefault(value.Number) ?? CreateSampleLighting(value.Number));
        }
        UpdateChangeState();
    }

    private void LoadLightingSelection(CobraLightingSettings settings)
    {
        SelectedLightingMode = LightingModes.Single(mode => mode.Mode == settings.Mode);
        SelectedColor = Color.FromRgb(settings.Color.Red, settings.Color.Green, settings.Color.Blue);
        Brightness = settings.Brightness;
        Speed = settings.Speed;
        SelectedLightingDirection = LightingDirections.Single(direction => direction.Value == settings.Direction);
    }

    // ---------------------------------------------------------------- Performance

    public IReadOnlyList<PollingRateOption> PollingRates { get; } =
        CobraPollingRateProtocol.Rates.Select(rate => new PollingRateOption(rate)).ToArray();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    private PollingRateOption? selectedPollingRate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDpiStages))]
    [NotifyPropertyChangedFor(nameof(IsPerformanceUnavailable))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    private IReadOnlyList<DpiStageViewModel> dpiStages = [];

    // The stage the DPI slider edits.
    [ObservableProperty]
    private DpiStageViewModel? selectedDpiStage;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyPropertyChangedFor(nameof(PendingChangeCount))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    private bool hasDpiEdits;

    // True when the selected polling rate differs from the last one applied to this device and profile.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyPropertyChangedFor(nameof(PendingChangeCount))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    private bool hasPendingPollingRate;

    public bool CanEditPerformance =>
        !IsBusy && SelectedDevice?.SupportsDpi == true && SelectedProfile is not null;

    public bool HasDpiStages => DpiStages.Count > 0;
    public bool IsPerformanceUnavailable => DpiStages.Count == 0;
    public string PerformanceUnavailableText => SelectedDevice is null
        ? "Select a mouse to edit DPI stages and polling rate."
        : "DPI stages and polling rate are not supported on this connection yet.";
    public int MinimumDpi => CobraDpiProtocol.MinimumDpi;
    public int MaximumDpi => CobraDpiProtocol.MaximumDpi;

    partial void OnSelectedPollingRateChanged(PollingRateOption? value)
    {
        if (SelectedDevice is { } device && SelectedProfile is { } profile)
        {
            if (value is not null)
            {
                pollingRateSelections[(device.DevicePath, profile.Number)] = value;
            }
            else
            {
                pollingRateSelections.Remove((device.DevicePath, profile.Number));
            }
        }
        UpdateChangeState();
    }

    partial void OnDpiStagesChanged(IReadOnlyList<DpiStageViewModel> value)
    {
        SelectedDpiStage = value.FirstOrDefault();
    }

    private void LoadPerformanceSelection()
    {
        if (SelectedDevice is not { SupportsDpi: true } device || SelectedProfile is not { } profile)
        {
            DpiStages = [];
            HasDpiEdits = false;
            SelectedPollingRate = null;
            return;
        }

        (string, int) key = (device.DevicePath, profile.Number);
        if (!dpiSelections.TryGetValue(key, out IReadOnlyList<DpiStageViewModel>? stages))
        {
            stages = CobraDpiProtocol.DefaultStages.Select((dpi, index) => new DpiStageViewModel(index + 1, dpi))
                .ToArray();
            foreach (DpiStageViewModel stage in stages)
            {
                stage.PropertyChanged += (_, _) => UpdateDpiEdits();
            }
            dpiSelections[key] = stages;
        }
        DpiStages = stages;
        UpdateDpiEdits();
        SelectedPollingRate = pollingRateSelections.GetValueOrDefault(key);
    }

    private void UpdateDpiEdits() => HasDpiEdits = DpiStages.Any(stage => stage.HasEdits);

    // ---------------------------------------------------------------- Lighting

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

    public IReadOnlyList<LightingDirectionOption> LightingDirections { get; } =
        Array.AsReadOnly<LightingDirectionOption>(
        [
            new(0, "Direction 0"),
            new(1, "Direction 1")
        ]);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    private LightingDirectionOption? selectedLightingDirection = new(CobraLightingSettings.DefaultDirection, "Direction 1");

    partial void OnSelectedLightingDirectionChanged(LightingDirectionOption? value) => UpdateChangeState();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(CanAdjustBrightness))]
    [NotifyPropertyChangedFor(nameof(CanAdjustSpeed))]
    [NotifyPropertyChangedFor(nameof(CanAdjustDirection))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(BrightnessDescription))]
    [NotifyPropertyChangedFor(nameof(SpeedDescription))]
    [NotifyPropertyChangedFor(nameof(ShowsColorPicker))]
    [NotifyPropertyChangedFor(nameof(ShowsSpeed))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    [NotifyPropertyChangedFor(nameof(IsPreviewOff))]
    [NotifyPropertyChangedFor(nameof(IsPreviewSingleColor))]
    [NotifyPropertyChangedFor(nameof(IsPreviewMulticolor))]
    [NotifyPropertyChangedFor(nameof(IsPreviewAnimated))]
    private LightingModeOption? selectedLightingMode = new(CobraLightingMode.Breathing, "Breathing");

    partial void OnSelectedLightingModeChanged(LightingModeOption? value) => UpdateChangeState();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedDescription))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    private int speed = CobraLightingSettings.DefaultSpeed;

    partial void OnSpeedChanged(int value)
    {
        int clamped = Math.Clamp(value, CobraLightingSettings.MinimumSpeed, CobraLightingSettings.MaximumSpeed);
        if (clamped != value)
        {
            Speed = clamped;
            return;
        }
        UpdateChangeState();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BrightnessDescription))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    private int brightness = CobraLightingSettings.MaximumBrightness;

    partial void OnBrightnessChanged(int value)
    {
        int clamped = Math.Clamp(value, CobraLightingSettings.MinimumBrightness,
            CobraLightingSettings.MaximumBrightness);
        if (clamped != value)
        {
            Brightness = clamped;
            return;
        }
        UpdateChangeState();
    }

    public bool CanChooseColor => !IsBusy && SelectedLightingMode?.SupportsColor == true;
    public bool CanAdjustBrightness => !IsBusy && SelectedLightingMode?.SupportsBrightness == true;
    public bool CanAdjustSpeed => !IsBusy && SelectedLightingMode?.SupportsSpeed == true;
    public bool CanAdjustDirection => !IsBusy && SelectedLightingMode is not null;
    public bool ShowsColorPicker => SelectedLightingMode?.SupportsColor == true;
    public bool ShowsSpeed => SelectedLightingMode?.SupportsSpeed == true;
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

    // ---------------------------------------------------------------- Color

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HexColor))]
    [NotifyPropertyChangedFor(nameof(PreviewBrush))]
    [NotifyPropertyChangedFor(nameof(SelectedColorPreset))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    private Color selectedColor = Color.FromRgb(255, 180, 0);

    public string HexColor => $"#{SelectedColor.R:X2}{SelectedColor.G:X2}{SelectedColor.B:X2}";
    public IBrush PreviewBrush => new SolidColorBrush(SelectedColor);

    // Editable HEX field. Valid input (RgbColor.TryParse) updates SelectedColor immediately.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHexInputInvalid))]
    private string hexInput = "#FFB400";

    public bool IsHexInputInvalid => !RgbColor.TryParse(HexInput, out _);

    partial void OnHexInputChanged(string value)
    {
        if (RgbColor.TryParse(value, out RgbColor color))
        {
            isSyncingHexInput = true;
            try
            {
                SelectedColor = Color.FromRgb(color.Red, color.Green, color.Blue);
            }
            finally
            {
                isSyncingHexInput = false;
            }
        }
    }

    // The preset matching the current color, if any. Setting it chooses that preset.
    public ColorPresetOption? SelectedColorPreset
    {
        get => ColorPresets.FirstOrDefault(preset => string.Equals(preset.Hex, HexColor, StringComparison.OrdinalIgnoreCase));
        set
        {
            if (value is not null)
            {
                ChoosePreset(value.Hex);
            }
        }
    }

    partial void OnSelectedColorChanged(Color value)
    {
        if (value.A != byte.MaxValue)
        {
            SelectedColor = Color.FromRgb(value.R, value.G, value.B);
            return;
        }
        if (!isSyncingHexInput)
        {
            HexInput = HexColor;
        }
        UpdateChangeState();
    }

    // ---------------------------------------------------------------- Live preview

    public bool IsPreviewOff => SelectedLightingMode?.Mode is null or CobraLightingMode.Off;
    public bool IsPreviewSingleColor => SelectedLightingMode?.SupportsColor == true;
    public bool IsPreviewMulticolor => SelectedLightingMode is { SupportsColor: false, Mode: not CobraLightingMode.Off };
    public bool IsPreviewAnimated => SelectedLightingMode?.SupportsSpeed == true;

    public string LightingSummary => SelectedLightingMode?.Mode switch
    {
        null => "Choose a lighting mode",
        CobraLightingMode.Off => "Off · lighting disabled",
        CobraLightingMode.Static =>
            $"Static · {HexColor} · brightness {Brightness}/{CobraLightingSettings.MaximumBrightness}",
        CobraLightingMode.Breathing =>
            $"Breathing · {HexColor} · speed {Speed}/{CobraLightingSettings.MaximumSpeed}",
        _ => $"{SelectedLightingMode.Name} · multicolor · speed {Speed}/{CobraLightingSettings.MaximumSpeed}"
    };

    // Name of the mouse button region under the pointer or keyboard focus in the preview.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonRegionLabel))]
    [NotifyPropertyChangedFor(nameof(IsButtonRegionHighlighted))]
    private string? hoveredButtonRegion;

    public string ButtonRegionLabel => HoveredButtonRegion ?? buttonMappingUnsupported;
    public bool IsButtonRegionHighlighted => HoveredButtonRegion is not null;

    [RelayCommand]
    private void ButtonRegionSelected(string? region)
    {
        // TODO: Button mapping needs protocol work (see docs/application.md, "Next features").
        // Until assignments can be written, selecting a region only highlights it in the preview.
        HoveredButtonRegion = region;
    }

    // ---------------------------------------------------------------- Device and battery

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(DeviceDescription))]
    [NotifyPropertyChangedFor(nameof(CanEditPerformance))]
    [NotifyPropertyChangedFor(nameof(PerformanceUnavailableText))]
    [NotifyPropertyChangedFor(nameof(SelectedDeviceName))]
    [NotifyPropertyChangedFor(nameof(SelectedDeviceId))]
    [NotifyPropertyChangedFor(nameof(SupportsLighting))]
    private CobraDeviceInfo? selectedDevice;

    public string SelectedDeviceName => SelectedDevice is { } device ? DeviceDisplay.GetName(device) : "No mouse";
    public string SelectedDeviceId => SelectedDevice is { } device ? DeviceDisplay.GetId(device) : "";
    public bool SupportsLighting => SelectedDevice?.SupportsCapturedLighting == true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    [NotifyPropertyChangedFor(nameof(BatteryShortText))]
    [NotifyPropertyChangedFor(nameof(IsBatteryLow))]
    private int? batteryPercentage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    [NotifyPropertyChangedFor(nameof(BatteryShortText))]
    private bool? isMouseAwake;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatteryDescription))]
    [NotifyPropertyChangedFor(nameof(BatteryShortText))]
    private string batteryStatus = "Select a mouse to read its battery.";

    public string BatteryDescription =>
        (BatteryPercentage is int percentage ? $"Battery: {percentage}%" : BatteryStatus) +
        (IsMouseAwake == false ? " · Asleep" : "");

    // Compact top-bar text: the percentage when known, otherwise the waiting/stopped/unavailable text.
    public string BatteryShortText =>
        (BatteryPercentage is int percentage ? $"{percentage}%" : BatteryStatus) +
        (IsMouseAwake == false ? " · Asleep" : "");

    public bool IsBatteryLow => BatteryPercentage is <= 20;

    partial void OnSelectedDeviceChanged(CobraDeviceInfo? value)
    {
        LoadPerformanceSelection();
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
        UpdateChangeState();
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

    public bool CanApply => !IsBusy && SelectedDevice?.SupportsCapturedLighting == true &&
        SelectedLightingMode is not null && SelectedProfile is not null && SelectedLightingDirection is not null;
    public string DeviceDescription => SelectedDevice?.SupportDescription ?? "No mouse selected";

    // ---------------------------------------------------------------- Busy and status

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(CanAdjustBrightness))]
    [NotifyPropertyChangedFor(nameof(CanAdjustSpeed))]
    [NotifyPropertyChangedFor(nameof(CanAdjustDirection))]
    [NotifyPropertyChangedFor(nameof(CanEditPerformance))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool isBusy;

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    private string status = "Refresh devices to find your Cobra Stealth.";

    [ObservableProperty]
    private bool hasError;

    // ---------------------------------------------------------------- Change tracking

    // True when the lighting editor differs from the last lighting applied to this device and
    // profile (or from the sample defaults before the first Apply).
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private bool isLightingDirty;

    // Lighting changes that Apply can send: dirty and the selected connection supports lighting.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyAllCommand))]
    [NotifyPropertyChangedFor(nameof(PendingChangeCount))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(ApplyAllLabel))]
    private bool hasPendingLighting;

    // Number of reports Apply will send: lighting, DPI stages and polling rate count once each.
    public int PendingChangeCount =>
        (HasPendingLighting ? 1 : 0) + (HasDpiEdits ? 1 : 0) + (HasPendingPollingRate ? 1 : 0);

    public bool HasPendingChanges => PendingChangeCount > 0;

    public string ApplyAllLabel => PendingChangeCount switch
    {
        0 => noChangesLabel,
        1 => $"Apply 1 change to {SelectedProfile?.Name}",
        int count => $"Apply {count} changes to {SelectedProfile?.Name}"
    };

    private static CobraLightingSettings CreateSampleLighting(int profile) =>
        new(CobraLightingMode.Breathing, sampleColor, profile: profile);

    private CobraLightingSettings? CreateLightingSettings(int profile)
    {
        if (SelectedLightingMode is not { } mode || SelectedLightingDirection is not { } direction)
        {
            return null;
        }

        return new CobraLightingSettings(mode.Mode, new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B),
            Brightness, Speed, profile, direction.Value);
    }

    private CobraLightingSettings GetLightingBaseline(int profile) =>
        appliedLighting.GetValueOrDefault((SelectedDevice?.DevicePath ?? "", profile)) ?? CreateSampleLighting(profile);

    private void UpdateChangeState()
    {
        if (SelectedProfile is { } profile)
        {
            CobraLightingSettings? current = CreateLightingSettings(profile.Number);
            IsLightingDirty = current is null || current != GetLightingBaseline(profile.Number);
        }
        else
        {
            IsLightingDirty = false;
        }

        HasPendingLighting = IsLightingDirty && SelectedDevice?.SupportsCapturedLighting == true &&
            SelectedProfile is not null && SelectedLightingMode is not null && SelectedLightingDirection is not null;
        HasPendingPollingRate = SelectedDevice is { SupportsDpi: true } device && SelectedProfile is { } selected &&
            GetPendingPollingRate(device, selected).HasValue;
    }

    // ---------------------------------------------------------------- Commands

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
                Status = "Mouse detected. Choose a profile to configure lighting or performance.";
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            SelectedDevice = null;
            Devices.Clear();
            ShowError("Device discovery failed", exception);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanRefresh() => !IsBusy;

    private int? GetPendingPollingRate(CobraDeviceInfo device, MouseProfileOption profile)
    {
        if (SelectedPollingRate is { } rate &&
            appliedPollingRates.GetValueOrDefault((device.DevicePath, profile.Number)) != rate.RateHz)
        {
            return rate.RateHz;
        }
        return null;
    }

    private bool CanApplyPerformance() => CanEditPerformance && SelectedDevice is { } device &&
        SelectedProfile is { } profile && (HasDpiEdits || GetPendingPollingRate(device, profile).HasValue);

    // Sends only edited DPI stages and/or a changed polling rate.
    [RelayCommand(CanExecute = nameof(CanApplyPerformance))]
    private Task ApplyPerformanceAsync() => SendPerformanceAsync(sendAll: false);

    private bool CanSendAllPerformance() => CanEditPerformance && DpiStages.Count > 0;

    // Force re-send: all five DPI stages and the selected polling rate (if one is chosen), even when
    // unchanged, for example after reconnecting the mouse.
    [RelayCommand(CanExecute = nameof(CanSendAllPerformance))]
    private Task SendAllPerformanceAsync() => SendPerformanceAsync(sendAll: true);

    private async Task SendPerformanceAsync(bool sendAll)
    {
        bool allowed = sendAll ? CanSendAllPerformance() : CanApplyPerformance();
        if (!allowed || SelectedDevice is not { } device || SelectedProfile is not { } profile)
        {
            return;
        }

        IReadOnlyList<DpiStageViewModel> stages = DpiStages;
        int[]? dpiValues = sendAll || HasDpiEdits ? stages.Select(stage => stage.Dpi).ToArray() : null;
        int? rateHz = sendAll ? SelectedPollingRate?.RateHz : GetPendingPollingRate(device, profile);
        string selection = dpiValues is null ? $"{rateHz} Hz" :
            rateHz.HasValue ? $"DPI stages and {rateHz} Hz polling" : "DPI stages";
        IsBusy = true;
        HasError = false;
        Status = $"Sending {selection} to profile {profile.Number}…";
        try
        {
            await devices.ApplyPerformanceAsync(device, profile.Number, dpiValues, rateHz, lifetime.Token);
            if (dpiValues is not null)
            {
                for (int index = 0; index < dpiValues.Length; index++)
                {
                    stages[index].MarkApplied(dpiValues[index]);
                }
                UpdateDpiEdits();
            }
            if (rateHz.HasValue)
            {
                appliedPollingRates[(device.DevicePath, profile.Number)] = rateHz.Value;
            }
            Status = $"Sent {selection} to profile {profile.Number}.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ShowError("Could not finish applying performance settings", exception);
        }
        finally
        {
            IsBusy = false;
            UpdateChangeState();
        }
    }

    // Sends the complete lighting report, even when unchanged ("Send all lighting").
    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (!CanApply || SelectedDevice is not { } device || SelectedLightingMode is not { } mode ||
            SelectedProfile is not { } profile || SelectedLightingDirection is not { } direction)
        {
            return;
        }
        RgbColor color = new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B);
        CobraLightingSettings settings = new(mode.Mode, color, Brightness, Speed, profile.Number, direction.Value);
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
        selection += $", direction {settings.Direction}";
        IsBusy = true;
        HasError = false;
        Status = $"Applying {selection} to profile {settings.Profile}…";
        try
        {
            await devices.ApplyLightingAsync(device, settings, lifetime.Token);
            appliedLighting[(device.DevicePath, settings.Profile)] = settings;
            Status = $"Sent {selection} to profile {settings.Profile}. Check the lighting on your mouse.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ShowError("Could not apply lighting", exception);
        }
        finally
        {
            IsBusy = false;
            UpdateChangeState();
        }
    }

    private bool CanApplyAll() => !IsBusy && PendingChangeCount > 0;

    // Primary Apply: sends dirty lighting first, then changed performance settings. Stops at the
    // first failure and reports which part failed.
    [RelayCommand(CanExecute = nameof(CanApplyAll))]
    private async Task ApplyAllAsync()
    {
        if (!CanApplyAll())
        {
            return;
        }

        List<string> sent = [];
        if (HasPendingLighting)
        {
            await ApplyCommand.ExecuteAsync(null);
            if (HasError || IsLightingDirty)
            {
                HasError = true;
                Status = $"Lighting was not applied; performance settings were not sent. {Status}";
                return;
            }
            sent.Add(Status);
        }

        if ((HasDpiEdits || HasPendingPollingRate) && ApplyPerformanceCommand.CanExecute(null))
        {
            await ApplyPerformanceCommand.ExecuteAsync(null);
            if (HasError || HasDpiEdits || HasPendingPollingRate)
            {
                HasError = true;
                Status = sent.Count > 0
                    ? $"Lighting was sent, but performance settings failed. {Status}"
                    : $"Performance settings were not applied. {Status}";
                return;
            }
            sent.Add(Status);
        }

        if (sent.Count > 0)
        {
            Status = string.Join(" ", sent);
        }
    }

    private bool CanReset() => !IsBusy && (IsLightingDirty || HasDpiEdits || HasPendingPollingRate);

    // Restores the current profile's editor to its last applied values (or the sample defaults
    // before the first Apply). Sends nothing.
    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset()
    {
        if (SelectedProfile is not { } profile)
        {
            return;
        }

        LoadLightingSelection(GetLightingBaseline(profile.Number));
        foreach (DpiStageViewModel stage in DpiStages)
        {
            stage.Reset();
        }
        if (SelectedDevice is { SupportsDpi: true } device)
        {
            int? appliedRate = appliedPollingRates.TryGetValue((device.DevicePath, profile.Number), out int rate)
                ? rate
                : null;
            SelectedPollingRate = PollingRates.FirstOrDefault(option => option.RateHz == appliedRate);
        }
        UpdateChangeState();
        HasError = false;
        Status = $"Restored {profile.Name} to its last applied values (sample values before the first Apply). " +
            "Nothing was sent.";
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
