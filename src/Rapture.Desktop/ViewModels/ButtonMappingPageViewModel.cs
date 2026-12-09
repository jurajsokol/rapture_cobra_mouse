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

namespace Rapture.Desktop.ViewModels;

public sealed partial class ButtonMappingPageViewModel : ObservableObject, IDisposable
{
    private readonly ILocalizer localizer;
    private readonly ICobraDeviceService devices;
    private readonly IDeviceSession session;
    private readonly Dictionary<(string DevicePath, int Profile), IReadOnlyDictionary<ButtonRegion, ButtonAction>> appliedMappings = [];

    public ButtonMappingPageViewModel(ICobraDeviceService devices, IDeviceSession session, ILocalizer localizer)
    {
        this.devices = devices;
        this.session = session;
        this.localizer = localizer;
        Actions = Array.AsReadOnly(Enum.GetValues<ButtonAction>()
            .Select(action => new ButtonActionOption(action, localizer[$"ButtonAction_{action}"]))
            .ToArray());
        ButtonActionOption defaultAction = Actions.Single(action => action.Action == ButtonAction.Default);
        Buttons = Array.AsReadOnly(Enum.GetValues<ButtonRegion>()
            .Select(region => new ButtonMappingOption(region, localizer[$"Region_{region}"], defaultAction))
            .ToArray());
        selectedButton = Buttons[0];
        actionSelection = selectedButton.SelectedAction;
        UpdateActionAvailability();
        session.PropertyChanged += OnSessionPropertyChanged;
        session.SelectedDeviceChanged += OnTargetChanged;
        session.SelectedProfileChanged += OnTargetChanged;
        localizer.CultureChanged += OnCultureChanged;
    }

    public IReadOnlyList<ButtonActionOption> Actions { get; }

    public IReadOnlyList<ButtonMappingOption> Buttons { get; }

    public bool CanEditMapping => !session.IsBusy && session.SelectedDevice?.SupportsButtonMapping == true &&
        session.SelectedProfile is not null;

    public bool IsMappingUnavailable => session.SelectedDevice?.SupportsButtonMapping != true || session.SelectedProfile is null;

    public string MappingUnavailableText => localizer[session.NeedsSelection
        ? "ButtonMapping_SelectMouse"
        : "ButtonMapping_Unsupported"];

    private IReadOnlyDictionary<ButtonRegion, ButtonAction>? appliedMapping =>
        session.SelectedDevice is { } device && session.SelectedProfile is { } profile
            ? appliedMappings.GetValueOrDefault((device.DevicePath, profile.Number))
            : null;

    [ObservableProperty]
    private ButtonMappingOption selectedButton;

    [ObservableProperty]
    private ButtonActionOption? actionSelection;

    [ObservableProperty]
    public partial bool IsSelectedButtonOnlyLeftClick { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    public partial bool HasPendingChanges { get; private set; }

    [RelayCommand]
    private void SelectButton(ButtonRegion region)
    {
        SelectedButton = Buttons.First(button => button.Region == region);
    }

    partial void OnSelectedButtonChanged(ButtonMappingOption value)
    {
        ActionSelection = value.SelectedAction;
        UpdateActionAvailability();
    }

    partial void OnActionSelectionChanged(ButtonActionOption? value)
    {
        if (value == SelectedButton.SelectedAction)
        {
            return;
        }
        if (!CanEditMapping || value is null || !Actions.Contains(value) ||
            (IsOnlyLeftClick(SelectedButton) && !CobraButtonMappingProtocol.IsLeftClick(SelectedButton.Region, value.Action)))
        {
            ActionSelection = SelectedButton.SelectedAction;
            return;
        }

        SelectedButton.SelectedAction = value;
        UpdatePendingChanges();
        UpdateActionAvailability();
    }

    private bool IsOnlyLeftClick(ButtonMappingOption button) =>
        CobraButtonMappingProtocol.IsLeftClick(button.Region, button.SelectedAction.Action) &&
        !Buttons.Any(other => other != button &&
            CobraButtonMappingProtocol.IsLeftClick(other.Region, other.SelectedAction.Action));

    private void UpdateActionAvailability()
    {
        IsSelectedButtonOnlyLeftClick = IsOnlyLeftClick(SelectedButton);
        foreach (ButtonActionOption action in Actions)
        {
            action.IsAvailable = !IsSelectedButtonOnlyLeftClick ||
                CobraButtonMappingProtocol.IsLeftClick(SelectedButton.Region, action.Action);
        }
    }

    public bool CanApply() => CanEditMapping && HasPendingChanges;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (!CanApply() || session.SelectedDevice is not { } device || session.SelectedProfile is not { } profile)
        {
            return;
        }

        IReadOnlyDictionary<ButtonRegion, ButtonAction> sent =
            Buttons.ToDictionary(button => button.Region, button => button.SelectedAction.Action);
        int reportVersion = session.BeginProfileWrite();
        session.IsBusy = true;
        session.HasError = false;
        session.SetStatus(() => localizer.Format("ButtonMapping_Sending", profile.Number));
        try
        {
            await devices.ApplyButtonMappingsAsync(device, profile.Number, sent, session.Lifetime);
            appliedMappings[(device.DevicePath, profile.Number)] = sent;
            session.RecordProfileWrite(device, profile.Number, reportVersion);
            session.SetStatus(() => localizer.Format("ButtonMapping_Sent", profile.Number));
        }
        catch (OperationCanceledException) when (session.Lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            session.ShowError("ButtonMapping_Error", exception);
        }
        finally
        {
            UpdatePendingChanges();
            session.IsBusy = false;
        }
    }

    public void ResetToApplied()
    {
        IReadOnlyDictionary<ButtonRegion, ButtonAction>? mapping = appliedMapping;
        ButtonAction AppliedAction(ButtonRegion region) => mapping?.GetValueOrDefault(region) ?? ButtonAction.Default;

        // Restore the applied left-click assignment first, so left click remains available during restoration.
        foreach (ButtonMappingOption button in Buttons.OrderByDescending(
                     button => CobraButtonMappingProtocol.IsLeftClick(button.Region, AppliedAction(button.Region))))
        {
            ButtonAction action = AppliedAction(button.Region);
            button.SelectedAction = Actions.Single(option => option.Action == action);
        }
        ActionSelection = SelectedButton.SelectedAction;
        UpdateActionAvailability();
        HasPendingChanges = false;
    }

    private void UpdatePendingChanges()
    {
        IReadOnlyDictionary<ButtonRegion, ButtonAction>? mapping = appliedMapping;
        HasPendingChanges = Buttons.Any(button => button.SelectedAction.Action !=
            (mapping?.GetValueOrDefault(button.Region) ?? ButtonAction.Default));
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IDeviceSession.IsBusy))
        {
            OnPropertyChanged(nameof(CanEditMapping));
            ApplyCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnTargetChanged(object? sender, EventArgs e)
    {
        ResetToApplied();
        OnPropertyChanged(nameof(CanEditMapping));
        OnPropertyChanged(nameof(IsMappingUnavailable));
        OnPropertyChanged(nameof(MappingUnavailableText));
        ApplyCommand.NotifyCanExecuteChanged();
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        foreach (ButtonActionOption action in Actions)
        {
            action.Name = localizer[$"ButtonAction_{action.Action}"];
        }
        foreach (ButtonMappingOption button in Buttons)
        {
            button.Name = localizer[$"Region_{button.Region}"];
        }
        OnPropertyChanged(nameof(MappingUnavailableText));
    }

    public void Dispose()
    {
        session.PropertyChanged -= OnSessionPropertyChanged;
        session.SelectedDeviceChanged -= OnTargetChanged;
        session.SelectedProfileChanged -= OnTargetChanged;
        localizer.CultureChanged -= OnCultureChanged;
    }
}
