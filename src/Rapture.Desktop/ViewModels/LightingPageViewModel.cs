using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Ui.ViewModels;

namespace Rapture.Desktop.ViewModels;

// The lighting page: the lighting editor, color presets, the live preview and the lighting Apply.
public partial class LightingPageViewModel : ObservableObject, IDisposable
{
    private const double minimumPreviewOpacity = 0.72;
    private static readonly RgbColor sampleColor = new(255, 180, 0);

    private readonly ICobraDeviceService devices;
    private readonly IDeviceSession session;
    private readonly ILocalizer localizer;
    private readonly INavigationService navigation;
    private readonly ButtonMappingPageViewModel buttonMappingPage;
    private readonly Dictionary<int, CobraLightingSettings> profileSelections = [];
    private readonly Dictionary<(string DevicePath, int Profile), CobraLightingSettings> appliedLighting = [];
    private bool isSyncingHexInput;
    private bool isDisposed;
    // The profile whose lighting the editor shows; its edits are kept when another profile is selected.
    private MouseProfileOption? editingProfile;

    public LightingPageViewModel(ICobraDeviceService devices, IDeviceSession session, ILocalizer localizer,
        INavigationService navigation, ButtonMappingPageViewModel buttonMappingPage)
    {
        this.devices = devices;
        this.session = session;
        this.localizer = localizer;
        this.navigation = navigation;
        this.buttonMappingPage = buttonMappingPage;

        // Nine mockup presets plus Yellow, a color verified by USB capture.
        ColorPresets = ColorPresetOption.CreateLightingPalette(key => localizer[key]);

        LightingModes = Array.AsReadOnly<LightingModeOption>(
        [
            CreateLightingMode(CobraLightingMode.Off),
            CreateLightingMode(CobraLightingMode.Static),
            CreateLightingMode(CobraLightingMode.Breathing),
            CreateLightingMode(CobraLightingMode.Neon),
            CreateLightingMode(CobraLightingMode.CycleBreathing),
            CreateLightingMode(CobraLightingMode.StaticDpi),
            CreateLightingMode(CobraLightingMode.BreathingDpi),
            CreateLightingMode(CobraLightingMode.Wave),
            CreateLightingMode(CobraLightingMode.MarqueeMixedColor)
        ]);

        LightingDirections = Array.AsReadOnly<LightingDirectionOption>(
        [
            new(0, GetDirectionName(0)),
            new(1, GetDirectionName(1))
        ]);

        // The initial selections are set on the backing fields on purpose, so no change handlers run and
        // nothing is recalculated yet.
#pragma warning disable MVVMTK0034
        selectedLightingMode = LightingModes.Single(mode => mode.Mode == CobraLightingMode.Breathing);
        selectedLightingDirection = LightingDirections.Single(
            direction => direction.Value == CobraLightingSettings.DefaultDirection);
#pragma warning restore MVVMTK0034

        editingProfile = session.SelectedProfile;
        session.PropertyChanged += OnSessionPropertyChanged;
        session.SelectedDeviceChanged += OnSelectedDeviceChanged;
        session.SelectedProfileChanged += OnSelectedProfileChanged;
        localizer.CultureChanged += OnCultureChanged;
        UpdateChangeState();
    }

    // Raised whenever the unapplied lighting changes are recalculated.
    public event EventHandler? ChangeStateUpdated;

    public IDeviceSession Session => session;

    public IReadOnlyList<ColorPresetOption> ColorPresets { get; }

    public IReadOnlyList<LightingModeOption> LightingModes { get; }

    public IReadOnlyList<LightingDirectionOption> LightingDirections { get; }

    // ---------------------------------------------------------------- Session changes

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IDeviceSession.IsBusy))
        {
            OnPropertyChanged(nameof(CanApply));
            OnPropertyChanged(nameof(CanChooseColor));
            OnPropertyChanged(nameof(CanAdjustBrightness));
            OnPropertyChanged(nameof(CanAdjustSpeed));
            OnPropertyChanged(nameof(CanAdjustDirection));
            ApplyCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnSelectedDeviceChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(CanApply));
        ApplyCommand.NotifyCanExecuteChanged();
        UpdateChangeState();
    }

    private void OnSelectedProfileChanged(object? sender, EventArgs e)
    {
        if (editingProfile is { } previous && SelectedLightingMode is { } mode)
        {
            profileSelections[previous.Number] = new CobraLightingSettings(mode.Mode,
                new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B), Brightness, Speed,
                previous.Number, SelectedLightingDirection?.Value ?? CobraLightingSettings.DefaultDirection);
        }

        MouseProfileOption? value = session.SelectedProfile;
        editingProfile = value;
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(LightingDescription));
        OnPropertyChanged(nameof(ApplyLightingLabel));
        ApplyCommand.NotifyCanExecuteChanged();
        if (value is not null)
        {
            LoadLightingSelection(profileSelections.GetValueOrDefault(value.Number) ?? CreateSampleLighting(value.Number));
        }
        UpdateChangeState();
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        foreach (LightingModeOption mode in LightingModes)
        {
            mode.Name = GetLightingModeName(mode.Mode);
            mode.Description = localizer[$"EffectHint_{mode.Mode}"];
        }
        RefreshDirectionNames();
        foreach (ColorPresetOption preset in ColorPresets)
        {
            preset.Name = localizer[preset.ResourceKey];
        }

        OnPropertyChanged(nameof(SpeedDescription));
        OnPropertyChanged(nameof(BrightnessDescription));
        OnPropertyChanged(nameof(LightingDescription));
        OnPropertyChanged(nameof(LightingSummary));
        OnPropertyChanged(nameof(ButtonRegionLabel));
        OnPropertyChanged(nameof(LightingPageSummary));
        OnPropertyChanged(nameof(LightingPendingText));
        OnPropertyChanged(nameof(ApplyLightingLabel));
    }

    private string GetDirectionName(int value) => SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.MarqueeMixedColor => localizer[value == 0 ? "Direction_StartLeft" : "Direction_StartRight"],
        CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi => GetDpiDirectionName(value),
        _ => localizer[value == 0 ? "Direction_RightToLeft" : "Direction_LeftToRight"]
    };

    private string GetDpiDirectionName(int value) =>
        localizer[value == 0 ? "Direction_ActiveDpiColor" : "Direction_CycleDpiColors"];

    private void RefreshDirectionNames()
    {
        foreach (LightingDirectionOption direction in LightingDirections)
        {
            direction.Name = GetDirectionName(direction.Value);
        }
    }

    private string GetLightingModeName(CobraLightingMode mode) => localizer[$"Mode_{mode}"];

    private LightingModeOption CreateLightingMode(CobraLightingMode mode) =>
        new(mode, GetLightingModeName(mode)) { Description = localizer[$"EffectHint_{mode}"] };

    // ---------------------------------------------------------------- Summaries

    // Sidebar summary, for example "Breathing · #FFB400".
    public string LightingPageSummary => SelectedLightingMode switch
    {
        null => localizer["Summary_ChooseMode"],
        { SupportsColor: true } mode => $"{mode.Name} · {HexColor}",
        { } mode => mode.Name
    };

    // Unapplied lighting changes; part of the main window's pending change count.
    public int LightingPendingCount => HasPendingLighting ? 1 : 0;
    public bool HasLightingPending => LightingPendingCount > 0;
    public string LightingPendingText => localizer.FormatCount("PendingChanges", LightingPendingCount, LightingPendingCount);

    // Primary button of the lighting page (ApplyCommand sends the complete lighting report).
    public string ApplyLightingLabel =>
        localizer.Format("ApplyLighting_Label", session.SelectedProfile?.Number.ToString() ?? "");

    // ---------------------------------------------------------------- Lighting

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(IsPreviewDirectionReversed))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(ShowsReapplyDpiColor))]
    private LightingDirectionOption? selectedLightingDirection;

    partial void OnSelectedLightingDirectionChanged(LightingDirectionOption? value) => UpdateChangeState();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyPropertyChangedFor(nameof(CanApply))]
    [NotifyPropertyChangedFor(nameof(CanChooseColor))]
    [NotifyPropertyChangedFor(nameof(ShowsDpiColorEditorLink))]
    [NotifyPropertyChangedFor(nameof(CanAdjustBrightness))]
    [NotifyPropertyChangedFor(nameof(CanAdjustSpeed))]
    [NotifyPropertyChangedFor(nameof(CanAdjustDirection))]
    [NotifyPropertyChangedFor(nameof(LightingDescription))]
    [NotifyPropertyChangedFor(nameof(ShowsReapplyDpiColor))]
    [NotifyPropertyChangedFor(nameof(BrightnessDescription))]
    [NotifyPropertyChangedFor(nameof(SpeedDescription))]
    [NotifyPropertyChangedFor(nameof(ShowsColorPicker))]
    [NotifyPropertyChangedFor(nameof(ShowsSpeed))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    [NotifyPropertyChangedFor(nameof(MousePreviewBrush))]
    [NotifyPropertyChangedFor(nameof(IsPreviewOff))]
    [NotifyPropertyChangedFor(nameof(IsPreviewPulsing))]
    [NotifyPropertyChangedFor(nameof(CanPausePreview))]
    [NotifyPropertyChangedFor(nameof(PreviewCycleMode))]
    [NotifyPropertyChangedFor(nameof(PreviewCycleOpacity))]
    [NotifyPropertyChangedFor(nameof(PreviewGlow))]
    [NotifyPropertyChangedFor(nameof(PreviewStripWidth))]
    [NotifyPropertyChangedFor(nameof(LightingPageSummary))]
    [NotifyPropertyChangedFor(nameof(ShowsDirection))]
    private LightingModeOption? selectedLightingMode;

    private readonly Dictionary<int, CobraLightingMode> lastEnabledModes = new();

    [ObservableProperty]
    private bool isPreviewPaused;

    public bool ShowsDirection => SelectedLightingMode?.Mode is CobraLightingMode.Wave or
        CobraLightingMode.MarqueeMixedColor or CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi;

    [RelayCommand]
    private void ToggleLighting()
    {
        int profile = session.SelectedProfile?.Number ?? 0;
        CobraLightingMode next = CobraLightingMode.Off;
        if (IsPreviewOff)
        {
            next = lastEnabledModes.GetValueOrDefault(profile, CobraLightingMode.Breathing);
        }

        SelectedLightingMode = LightingModes.Single(option => option.Mode == next);
    }


    partial void OnSelectedLightingModeChanged(LightingModeOption? value)
    {
        if (value is { Mode: not CobraLightingMode.Off })
        {
            lastEnabledModes[session.SelectedProfile?.Number ?? 0] = value.Mode;
        }

        RefreshDirectionNames();
        UpdateChangeState();
    }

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
    [NotifyPropertyChangedFor(nameof(MousePreviewBrush))]
    [NotifyPropertyChangedFor(nameof(PreviewCycleOpacity))]
    [NotifyPropertyChangedFor(nameof(PreviewGlow))]
    [NotifyPropertyChangedFor(nameof(PreviewStripWidth))]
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

    public bool CanChooseColor => !session.IsBusy && SelectedLightingMode?.SupportsColor == true;
    public bool CanAdjustBrightness => !session.IsBusy && SelectedLightingMode?.SupportsBrightness == true;
    public bool CanAdjustSpeed => !session.IsBusy && SelectedLightingMode?.SupportsSpeed == true;
    public bool CanAdjustDirection => !session.IsBusy && SelectedLightingMode is not null;
    public bool ShowsColorPicker => SelectedLightingMode?.SupportsColor == true;
    public bool ShowsSpeed => SelectedLightingMode?.SupportsSpeed == true;
    public bool ShowsReapplyDpiColor => !IsLightingDirty && IsPreviewDirectionReversed &&
        SelectedLightingMode?.Mode is CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi;

    public bool ShowsDpiColorEditorLink =>
        SelectedLightingMode?.Mode is CobraLightingMode.StaticDpi or CobraLightingMode.BreathingDpi;
    public string SpeedDescription => SelectedLightingMode?.SupportsSpeed == true
        ? $"{Speed} / {CobraLightingSettings.MaximumSpeed}"
        : localizer["Speed_NoAnimation"];
    public string BrightnessDescription => SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.Off => localizer["Brightness_Off"],
        CobraLightingMode.Wave => localizer["Brightness_Fixed"],
        null => localizer["Brightness_SelectMode"],
        _ => $"{Brightness} / {CobraLightingSettings.MaximumBrightness}"
    };
    public string LightingDescription => session.SelectedProfile is not { } profile
        ? localizer["LightingDesc_ChooseProfile"]
        : SelectedLightingMode?.Mode switch
        {
            CobraLightingMode.Off => localizer.Format("LightingDesc_Off", profile.Number),
            CobraLightingMode.Static => localizer.Format("LightingDesc_Static", profile.Number),
            CobraLightingMode.Breathing => localizer.Format("LightingDesc_Breathing", profile.Number),
            CobraLightingMode.StaticDpi => localizer[IsPreviewDirectionReversed ?
                "LightingDesc_StaticDpiSingle" : "LightingDesc_StaticDpi"],
            CobraLightingMode.BreathingDpi => localizer[IsPreviewDirectionReversed ?
                "LightingDesc_BreathingDpiSingle" : "LightingDesc_BreathingDpi"],
            null => localizer["LightingDesc_ChooseMode"],
            _ => localizer.Format("LightingDesc_Multicolor", profile.Number)
        };

    public bool CanApply => !session.IsBusy && session.SelectedDevice?.SupportsCapturedLighting == true &&
        SelectedLightingMode is not null && session.SelectedProfile is not null && SelectedLightingDirection is not null;

    // Opens the performance page, where the DPI stage wheel colors are edited.
    [RelayCommand]
    private void OpenPerformance() => navigation.NavigateTo(AppPage.Performance);

    // ---------------------------------------------------------------- Color

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HexColor))]
    [NotifyPropertyChangedFor(nameof(PreviewBrush))]
    [NotifyPropertyChangedFor(nameof(MousePreviewBrush))]
    [NotifyPropertyChangedFor(nameof(SelectedColorPreset))]
    [NotifyPropertyChangedFor(nameof(RecentSelection))]
    [NotifyPropertyChangedFor(nameof(LightingSummary))]
    [NotifyPropertyChangedFor(nameof(LightingPageSummary))]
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

    public ObservableCollection<ColorPresetOption> RecentColors { get; } = [];

    public void CommitColor()
    {
        if (IsHexInputInvalid)
        {
            return;
        }

        HexInput = HexColor;
        if (SelectedColorPreset is null)
        {
            ColorPresetOption recent = new(string.Empty, HexColor, HexColor);
            RecentColors.Remove(recent);
            RecentColors.Insert(0, recent);
            if (RecentColors.Count > 5)
            {
                RecentColors.RemoveAt(5);
            }
        }
    }

    public ColorPresetOption? RecentSelection
    {
        get => RecentColors.FirstOrDefault(color => color.Hex == HexColor);
        set => SelectedColorPreset = value;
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

    [RelayCommand]
    private void ChoosePreset(object? parameter)
    {
        if (RgbColor.TryParse(parameter as string, out RgbColor color))
        {
            SelectedColor = Color.FromRgb(color.Red, color.Green, color.Blue);
        }
    }

    // ---------------------------------------------------------------- Live preview

    // The low setting remains lit; interpolate the levels in between.
    // The logo stays legible at level one. Most of the visible change is the
    // spread of the light around it and the apparent width of the rear diffuser.
    private double previewLevel => IsPreviewOff ? 0 : SelectedLightingMode?.SupportsBrightness == true
        ? (Brightness - CobraLightingSettings.MinimumBrightness) /
            (double)(CobraLightingSettings.MaximumBrightness - CobraLightingSettings.MinimumBrightness)
        : 1;

    private double previewBrightness => minimumPreviewOpacity + (1 - minimumPreviewOpacity) * previewLevel;
    public double PreviewGlow => IsPreviewOff ? 0 : 0.08 + 0.92 * previewLevel;
    public double PreviewStripWidth => 1.5 + 4 * previewLevel;

    public IBrush MousePreviewBrush => SelectedLightingMode?.SupportsColor == true
        ? new SolidColorBrush(SelectedColor, previewBrightness) : PreviewBrush;

    public bool IsPreviewOff => SelectedLightingMode?.Mode is null or CobraLightingMode.Off;
    public CobraLightingMode? PreviewCycleMode => SelectedLightingMode?.Mode switch
    {
        CobraLightingMode.Neon or CobraLightingMode.CycleBreathing or CobraLightingMode.StaticDpi or
            CobraLightingMode.BreathingDpi or CobraLightingMode.Wave or CobraLightingMode.MarqueeMixedColor =>
            SelectedLightingMode.Mode,
        _ => null
    };
    public double PreviewCycleOpacity => PreviewCycleMode is not null &&
        SelectedLightingMode?.SupportsBrightness == true ? previewBrightness : 1;
    public bool IsPreviewDirectionReversed => SelectedLightingDirection?.Value == 0;
    public bool CanPausePreview => IsPreviewPulsing || PreviewCycleMode is not null;
    public bool IsPreviewPulsing => SelectedLightingMode?.Mode == CobraLightingMode.Breathing;

    public string LightingSummary => SelectedLightingMode?.Mode switch
    {
        null => localizer["Summary_ChooseMode"],
        CobraLightingMode.Off => localizer["Summary_Off"],
        CobraLightingMode.Static => localizer.Format("Summary_Static", HexColor, Brightness,
            CobraLightingSettings.MaximumBrightness),
        CobraLightingMode.Breathing => localizer.Format("Summary_Breathing", HexColor, Brightness, Speed),
        CobraLightingMode.StaticDpi => localizer.Format("Summary_ModeBrightness", SelectedLightingMode.Name, Brightness),
        CobraLightingMode.Wave => localizer.Format("Summary_ModeSpeed", SelectedLightingMode.Name, Speed),
        _ => localizer.Format("Summary_ModeBrightnessSpeed", SelectedLightingMode.Name, Brightness, Speed)
    };

    // The mouse button region under the pointer or keyboard focus in the preview.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonRegionLabel))]
    [NotifyPropertyChangedFor(nameof(IsButtonRegionHighlighted))]
    private ButtonRegion? hoveredButtonRegion;

    public string ButtonRegionLabel => HoveredButtonRegion is { } region
        ? localizer[$"Region_{region}"]
        : localizer["Region_OpenMapping"];
    public bool IsButtonRegionHighlighted => HoveredButtonRegion is not null;

    [RelayCommand]
    private void ButtonRegionSelected(ButtonRegion? region)
    {
        if (region is { } button)
        {
            buttonMappingPage.SelectButtonCommand.Execute(button);
            navigation.NavigateTo(AppPage.ButtonMapping);
        }
    }

    // ---------------------------------------------------------------- Change tracking

    // True when the lighting editor differs from the last lighting applied to this device and
    // profile (or from the sample defaults before the first Apply).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsReapplyDpiColor))]
    private bool isLightingDirty;

    // Lighting changes that Apply can send: dirty and the selected connection supports lighting.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LightingPendingCount))]
    [NotifyPropertyChangedFor(nameof(HasLightingPending))]
    [NotifyPropertyChangedFor(nameof(LightingPendingText))]
    private bool hasPendingLighting;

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
        appliedLighting.GetValueOrDefault((session.SelectedDevice?.DevicePath ?? "", profile)) ??
        CreateSampleLighting(profile);

    private void LoadLightingSelection(CobraLightingSettings settings)
    {
        SelectedLightingMode = LightingModes.Single(mode => mode.Mode == settings.Mode);
        SelectedColor = Color.FromRgb(settings.Color.Red, settings.Color.Green, settings.Color.Blue);
        Brightness = settings.Brightness;
        Speed = settings.Speed;
        SelectedLightingDirection = LightingDirections.Single(direction => direction.Value == settings.Direction);
    }

    private void UpdateChangeState()
    {
        if (session.SelectedProfile is { } profile)
        {
            CobraLightingSettings? current = CreateLightingSettings(profile.Number);
            IsLightingDirty = current is null || current != GetLightingBaseline(profile.Number);
        }
        else
        {
            IsLightingDirty = false;
        }

        HasPendingLighting = IsLightingDirty && session.SelectedDevice?.SupportsCapturedLighting == true &&
            session.SelectedProfile is not null && SelectedLightingMode is not null && SelectedLightingDirection is not null;
        ChangeStateUpdated?.Invoke(this, EventArgs.Empty);
    }

    // Restores the editor to the lighting last applied to the selected mouse and profile (or the sample
    // lighting before the first Apply). Sends nothing.
    public void RestoreAppliedSelection()
    {
        if (session.SelectedProfile is { } profile)
        {
            LoadLightingSelection(GetLightingBaseline(profile.Number));
        }
        UpdateChangeState();
    }

    // ---------------------------------------------------------------- Apply

    // Sends the complete lighting report, even when unchanged ("Send all lighting").
    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (!CanApply || session.SelectedDevice is not { } device || SelectedLightingMode is not { } mode ||
            session.SelectedProfile is not { } profile || SelectedLightingDirection is not { } direction)
        {
            return;
        }
        RgbColor color = new RgbColor(SelectedColor.R, SelectedColor.G, SelectedColor.B);
        CobraLightingSettings settings = new(mode.Mode, color, Brightness, Speed, profile.Number, direction.Value);
        Func<string> selection = () => mode.Mode switch
        {
            CobraLightingMode.Static =>
                localizer.Format("Sel_Static", mode.Name, color, settings.Brightness, settings.Direction),
            CobraLightingMode.Breathing =>
                localizer.Format("Sel_Breathing", mode.Name, color, settings.Brightness, settings.Speed, settings.Direction),
            CobraLightingMode.StaticDpi =>
                localizer.Format("Sel_Brightness", mode.Name, settings.Brightness, GetDpiDirectionName(settings.Direction)),
            CobraLightingMode.BreathingDpi => localizer.Format("Sel_BrightnessSpeed", mode.Name, settings.Brightness,
                settings.Speed, GetDpiDirectionName(settings.Direction)),
            CobraLightingMode.Wave => localizer.Format("Sel_Speed", mode.Name, settings.Speed, settings.Direction),
            _ when mode.SupportsSpeed => localizer.Format("Sel_Animated", mode.Name, settings.Brightness,
                settings.Speed, settings.Direction),
            _ => localizer.Format("Sel_Plain", mode.Name, settings.Direction)
        };
        int reportVersion = session.BeginProfileWrite();
        session.IsBusy = true;
        session.HasError = false;
        session.SetStatus(() => localizer.Format("Lighting_Applying", selection(), settings.Profile));
        try
        {
            await devices.ApplyLightingAsync(device, settings, session.Lifetime);
            session.RecordProfileWrite(device, settings.Profile, reportVersion);
            appliedLighting[(device.DevicePath, settings.Profile)] = settings;
            session.SetStatus(() => localizer.Format("Lighting_Sent", selection(), settings.Profile));
        }
        catch (OperationCanceledException) when (session.Lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            session.ShowError("Error_Lighting", exception);
        }
        finally
        {
            session.IsBusy = false;
            UpdateChangeState();
        }
    }

    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }
        isDisposed = true;
        session.PropertyChanged -= OnSessionPropertyChanged;
        session.SelectedDeviceChanged -= OnSelectedDeviceChanged;
        session.SelectedProfileChanged -= OnSelectedProfileChanged;
        localizer.CultureChanged -= OnCultureChanged;
    }
}
