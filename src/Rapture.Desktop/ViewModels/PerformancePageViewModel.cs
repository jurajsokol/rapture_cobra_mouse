using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;
using Rapture.Ui.ViewModels;

namespace Rapture.Desktop.ViewModels;

// The performance page: DPI stages (values, wheel colors, enabled stages) and the polling rate.
public partial class PerformancePageViewModel : ObservableObject, IDisposable
{
    private readonly ICobraDeviceService devices;
    private readonly IDeviceSession session;
    private readonly ILocalizer localizer;
    private readonly IReadOnlyList<ColorPresetOption> wheelColorPresets;
    private readonly Dictionary<(string DevicePath, int Profile), PollingRateOption> pollingRateSelections = [];
    private readonly Dictionary<(string DevicePath, int Profile), int> appliedPollingRates = [];
    private readonly Dictionary<(string DevicePath, int Profile), IReadOnlyList<DpiStageViewModel>> dpiSelections = [];
    private bool isDisposed;

    public PerformancePageViewModel(ICobraDeviceService devices, IDeviceSession session, ILocalizer localizer)
    {
        this.devices = devices;
        this.session = session;
        this.localizer = localizer;

        wheelColorPresets = Array.AsReadOnly<ColorPresetOption>(
        [
            CreateColorPreset("Mode_Off", "#000000"),
            CreateColorPreset("Color_Red", "#FF0000"),
            CreateColorPreset("Color_Green", "#00FF00"),
            CreateColorPreset("Color_Blue", "#0000FF"),
            CreateColorPreset("Color_Yellow", "#FFFF00"),
            CreateColorPreset("Color_Magenta", "#FF00FF"),
            CreateColorPreset("Color_Cyan", "#00FFFF"),
            CreateColorPreset("Color_White", "#FFFFFF")
        ]);

        PollingRates = CobraPollingRateProtocol.Rates
            .Select(rate => new PollingRateOption(rate, GetPollingRateDescription(rate)))
            .ToArray();

        session.PropertyChanged += OnSessionPropertyChanged;
        session.SelectedDeviceChanged += OnSelectedDeviceChanged;
        session.SelectedProfileChanged += OnSelectedProfileChanged;
        localizer.CultureChanged += OnCultureChanged;
        UpdateChangeState();
    }

    // Raised whenever the unapplied performance changes are recalculated.
    public event EventHandler? ChangeStateUpdated;

    public IDeviceSession Session => session;

    public IReadOnlyList<PollingRateOption> PollingRates { get; }

    // ---------------------------------------------------------------- Session changes

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IDeviceSession.IsBusy))
        {
            OnPropertyChanged(nameof(CanEditPerformance));
            NotifyCommandsChanged();
        }
    }

    private void OnSelectedDeviceChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(CanEditPerformance));
        OnPropertyChanged(nameof(PerformanceUnavailableText));
        OnPropertyChanged(nameof(PerformancePageSummary));
        NotifyCommandsChanged();
        LoadPerformanceSelection();
        UpdateChangeState();
    }

    private void OnSelectedProfileChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(CanEditPerformance));
        OnPropertyChanged(nameof(ApplyPerformanceLabel));
        NotifyCommandsChanged();
        LoadPerformanceSelection();
        UpdateChangeState();
    }

    private void NotifyCommandsChanged()
    {
        ApplyPerformanceCommand.NotifyCanExecuteChanged();
        SendAllPerformanceCommand.NotifyCanExecuteChanged();
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        foreach (ColorPresetOption preset in wheelColorPresets)
        {
            preset.Name = localizer[preset.ResourceKey];
        }
        foreach (PollingRateOption rate in PollingRates)
        {
            rate.Description = GetPollingRateDescription(rate.RateHz);
        }
        foreach (IReadOnlyList<DpiStageViewModel> stages in dpiSelections.Values)
        {
            foreach (DpiStageViewModel stage in stages)
            {
                stage.RefreshLocalizedText();
            }
        }

        OnPropertyChanged(nameof(PerformanceUnavailableText));
        OnPropertyChanged(nameof(PerformancePageSummary));
        OnPropertyChanged(nameof(PerformancePendingText));
        OnPropertyChanged(nameof(ApplyPerformanceLabel));
    }

    // For example "Reports every 8 ms · fewest reports". The interval follows from the rate.
    private string GetPollingRateDescription(int rateHz) =>
        localizer.Format($"Polling_Description_{rateHz}", 1000 / rateHz);

    private ColorPresetOption CreateColorPreset(string resourceKey, string hex) =>
        new(resourceKey, localizer[resourceKey], hex);

    // ---------------------------------------------------------------- Summaries

    // Sidebar summary, for example "5 stages · 1000 Hz".
    public string PerformancePageSummary
    {
        get
        {
            if (session.SelectedDevice is null)
            {
                return localizer["Device_NoneSelected"];
            }
            if (DpiStages.Count == 0)
            {
                return localizer["Nav_PerformanceUnsupported"];
            }

            int enabledCount = EnabledDpiStages.Count;
            string stages = localizer.FormatCount("Nav_DpiStages", enabledCount, enabledCount);
            return SelectedPollingRate is { } rate ? $"{stages} · {rate.Name}" : stages;
        }
    }

    // Unapplied performance changes; part of the main window's pending change count.
    public int PerformancePendingCount => (HasDpiEdits ? 1 : 0) + (HasPendingPollingRate ? 1 : 0);
    public bool HasPerformancePending => PerformancePendingCount > 0;
    public string PerformancePendingText =>
        localizer.FormatCount("PendingChanges", PerformancePendingCount, PerformancePendingCount);

    // Primary button of the performance page (ApplyPerformanceCommand sends only changed settings).
    public string ApplyPerformanceLabel => HasPerformancePending
        ? localizer.Format("ApplyPerformance_Label", session.SelectedProfile?.Number.ToString() ?? "")
        : localizer["ApplyPerformance_NoChanges"];

    // ---------------------------------------------------------------- Performance

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(PerformancePageSummary))]
    private PollingRateOption? selectedPollingRate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDpiStages))]
    [NotifyPropertyChangedFor(nameof(IsPerformanceUnavailable))]
    [NotifyPropertyChangedFor(nameof(PerformancePageSummary))]
    [NotifyCanExecuteChangedFor(nameof(SendAllPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(StartingStage))]
    private IReadOnlyList<DpiStageViewModel> dpiStages = [];

    // The device reports the profile but not the active DPI stage.
    public DpiStageViewModel? StartingStage => DpiStages.ElementAtOrDefault(CobraDpiProtocol.DefaultStartingStage - 1);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PerformancePageSummary))]
    [NotifyPropertyChangedFor(nameof(LastEnabledStageNumber))]
    private IReadOnlyList<DpiStageViewModel> enabledDpiStages = [];

    // Optional slots can be skipped, so the last stage number can exceed the count.
    public int LastEnabledStageNumber => EnabledDpiStages.LastOrDefault()?.Number ?? 0;

    // The highest DPI among the stages; the stage overview scales its bars to it.
    [ObservableProperty]
    private int highestStageDpi;

    // The stage the DPI slider edits.
    [ObservableProperty]
    private DpiStageViewModel? selectedDpiStage;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingCount))]
    [NotifyPropertyChangedFor(nameof(HasPerformancePending))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingText))]
    [NotifyPropertyChangedFor(nameof(ApplyPerformanceLabel))]
    private bool hasDpiEdits;

    // True when the selected polling rate differs from the last one applied to this device and profile.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPerformanceCommand))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingCount))]
    [NotifyPropertyChangedFor(nameof(HasPerformancePending))]
    [NotifyPropertyChangedFor(nameof(PerformancePendingText))]
    [NotifyPropertyChangedFor(nameof(ApplyPerformanceLabel))]
    private bool hasPendingPollingRate;

    public bool CanEditPerformance =>
        !session.IsBusy && session.SelectedDevice?.SupportsDpi == true && session.SelectedProfile is not null;

    public bool HasDpiStages => DpiStages.Count > 0;
    public bool IsPerformanceUnavailable => DpiStages.Count == 0;
    public string PerformanceUnavailableText => session.SelectedDevice is null
        ? localizer["Performance_SelectMouse"]
        : localizer["Performance_Unsupported"];
    public int MinimumDpi => CobraDpiProtocol.MinimumDpi;
    public int MaximumDpi => CobraDpiProtocol.MaximumDpi;

    partial void OnSelectedPollingRateChanged(PollingRateOption? value)
    {
        if (session.SelectedDevice is { } device && session.SelectedProfile is { } profile)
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
        UpdateEnabledDpiStages();
    }

    private void LoadPerformanceSelection()
    {
        if (session.SelectedDevice is not { SupportsDpi: true } device || session.SelectedProfile is not { } profile)
        {
            DpiStages = [];
            HasDpiEdits = false;
            SelectedPollingRate = null;
            return;
        }

        (string, int) key = (device.DevicePath, profile.Number);
        if (!dpiSelections.TryGetValue(key, out IReadOnlyList<DpiStageViewModel>? stages))
        {
            stages = CobraDpiProtocol.DefaultStages
                .Select((dpi, index) => new DpiStageViewModel(index + 1, dpi, localizer, wheelColorPresets))
                .ToArray();
            foreach (DpiStageViewModel stage in stages)
            {
                stage.PropertyChanged += (_, args) =>
                {
                    if (!ReferenceEquals(DpiStages, stages))
                    {
                        return;
                    }
                    if (args.PropertyName == nameof(DpiStageViewModel.IsStageEnabled))
                    {
                        UpdateEnabledDpiStages();
                    }
                    if (args.PropertyName == nameof(DpiStageViewModel.HasEdits))
                    {
                        UpdateDpiEdits();
                    }
                };
            }
            dpiSelections[key] = stages;
        }
        DpiStages = stages;
        UpdateDpiEdits();
        SelectedPollingRate = pollingRateSelections.GetValueOrDefault(key);
    }

    private void UpdateDpiEdits()
    {
        HasDpiEdits = DpiStages.Any(stage => stage.HasEdits);
        HighestStageDpi = EnabledDpiStages.Count > 0 ? EnabledDpiStages.Max(stage => stage.Dpi) : 0;
        ChangeStateUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateEnabledDpiStages()
    {
        DpiStageViewModel? current = SelectedDpiStage;
        EnabledDpiStages = DpiStages.Where(stage => stage.IsStageEnabled).ToArray();
        SelectedDpiStage = current is { IsStageEnabled: true } && EnabledDpiStages.Contains(current)
            ? current : EnabledDpiStages.FirstOrDefault();
    }

    // ---------------------------------------------------------------- Change tracking

    private void UpdateChangeState()
    {
        HasPendingPollingRate = session.SelectedDevice is { SupportsDpi: true } device &&
            session.SelectedProfile is { } selected && GetPendingPollingRate(device, selected).HasValue;
        ChangeStateUpdated?.Invoke(this, EventArgs.Empty);
    }

    private int? GetPendingPollingRate(CobraDeviceInfo device, MouseProfileOption profile)
    {
        if (SelectedPollingRate is { } rate &&
            appliedPollingRates.GetValueOrDefault((device.DevicePath, profile.Number)) != rate.RateHz)
        {
            return rate.RateHz;
        }
        return null;
    }

    // The page's Reset: restores the DPI stages and, for a mouse with DPI support, the polling rate last
    // applied to the selected profile (or the factory values before the first Apply). Sends nothing.
    public void ResetToApplied()
    {
        if (session.SelectedProfile is not { } profile)
        {
            return;
        }
        foreach (DpiStageViewModel stage in DpiStages)
        {
            stage.Reset();
        }
        if (session.SelectedDevice is { SupportsDpi: true } device)
        {
            int? appliedRate = appliedPollingRates.TryGetValue((device.DevicePath, profile.Number), out int rate)
                ? rate
                : null;
            SelectedPollingRate = PollingRates.FirstOrDefault(option => option.RateHz == appliedRate);
        }
        UpdateChangeState();
    }

    // Restores the editor after the selected mouse or profile changed. Sends nothing.
    public void RestoreAppliedSelection()
    {
        if (session.SelectedProfile is { } profile)
        {
            foreach (DpiStageViewModel stage in DpiStages)
            {
                stage.Reset();
            }
            int? appliedRate = session.SelectedDevice is { } device &&
                appliedPollingRates.TryGetValue((device.DevicePath, profile.Number), out int rate) ? rate : null;
            SelectedPollingRate = PollingRates.FirstOrDefault(option => option.RateHz == appliedRate);
        }
        UpdateChangeState();
    }

    // ---------------------------------------------------------------- Apply

    public bool CanApplyPerformance() => CanEditPerformance && session.SelectedDevice is { } device &&
        session.SelectedProfile is { } profile && (HasDpiEdits || GetPendingPollingRate(device, profile).HasValue);

    // Sends only edited DPI stages and/or a changed polling rate.
    [RelayCommand(CanExecute = nameof(CanApplyPerformance))]
    private Task ApplyPerformanceAsync() => SendPerformanceAsync(sendAll: false);

    private bool CanSendAllPerformance() => CanEditPerformance && DpiStages.Count > 0;

    // Force re-send: the full DPI table and the selected polling rate (if one is chosen), even when
    // unchanged, for example after reconnecting the mouse.
    [RelayCommand(CanExecute = nameof(CanSendAllPerformance))]
    private Task SendAllPerformanceAsync() => SendPerformanceAsync(sendAll: true);

    private async Task SendPerformanceAsync(bool sendAll)
    {
        bool allowed = sendAll ? CanSendAllPerformance() : CanApplyPerformance();
        if (!allowed || session.SelectedDevice is not { } device || session.SelectedProfile is not { } profile)
        {
            return;
        }

        IReadOnlyList<DpiStageViewModel> stages = DpiStages;
        bool sendDpi = sendAll || HasDpiEdits;
        int[]? dpiValues = sendDpi ? stages.Select(stage => stage.Dpi).ToArray() : null;
        RgbColor[]? stageColors = sendDpi ? stages.Select(stage => stage.WheelColor).ToArray() : null;
        byte enabledStageMask = CobraDpiProtocol.DefaultEnabledStageMask;
        if (sendDpi)
        {
            enabledStageMask = 0;
            foreach (DpiStageViewModel stage in stages)
            {
                if (stage.IsStageEnabled)
                {
                    enabledStageMask |= (byte)(1 << (stage.Number - 1));
                }
            }
        }
        int? rateHz = sendAll ? SelectedPollingRate?.RateHz : GetPendingPollingRate(device, profile);
        Func<string> selection = () => dpiValues is null ? localizer.Format("Perf_Sel_Rate", rateHz) :
            rateHz.HasValue ? localizer.Format("Perf_Sel_Both", rateHz) : localizer["Perf_Sel_Dpi"];
        int reportVersion = session.BeginProfileWrite();
        session.IsBusy = true;
        session.HasError = false;
        session.SetStatus(() => localizer.Format("Perf_Sending", selection(), profile.Number));
        try
        {
            await devices.ApplyPerformanceAsync(device, profile.Number, dpiValues, rateHz, session.Lifetime,
                stageColors, enabledStageMask);
            session.RecordProfileWrite(device, profile.Number, reportVersion);
            if (dpiValues is not null && stageColors is not null)
            {
                for (int index = 0; index < dpiValues.Length; index++)
                {
                    stages[index].MarkApplied(dpiValues[index], stageColors[index],
                        (enabledStageMask & (1 << index)) != 0);
                }
                UpdateDpiEdits();
            }
            if (rateHz.HasValue)
            {
                appliedPollingRates[(device.DevicePath, profile.Number)] = rateHz.Value;
            }
            session.SetStatus(() => localizer.Format("Perf_Sent", selection(), profile.Number));
        }
        catch (OperationCanceledException) when (session.Lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            session.ShowError("Error_Performance", exception);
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
