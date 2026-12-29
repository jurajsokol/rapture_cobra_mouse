using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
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
    private readonly MacroLibrary library;
    private readonly ObservableCollection<ButtonActionOption> actions;
    private readonly Dictionary<(string DevicePath, int Profile), Dictionary<ButtonRegion, CobraMacroBinding>> appliedMacros = [];
    private readonly Dictionary<(string DevicePath, int Profile), IReadOnlyDictionary<ButtonRegion, ButtonAction>> appliedMappings = [];

    public ButtonMappingPageViewModel(ICobraDeviceService devices, IDeviceSession session, ILocalizer localizer, MacroLibrary library)
    {
        this.devices = devices;
        this.session = session;
        this.localizer = localizer;
        this.library = library;
        actions = new(Enum.GetValues<ButtonAction>()
            .Where(action => action != ButtonAction.Macro)
            .Select(action => new ButtonActionOption(action, localizer[$"ButtonAction_{action}"])));
        ButtonActionOption defaultAction = Actions.Single(action => action.Action == ButtonAction.Default);
        Buttons = Array.AsReadOnly(Enum.GetValues<ButtonRegion>()
            .Select(region => new ButtonMappingOption(region, localizer[$"Region_{region}"], defaultAction))
            .ToArray());
        selectedButton = Buttons[0];
        actionSelection = selectedButton.SelectedAction;
        foreach (ButtonMappingOption button in Buttons)
        {
            button.PropertyChanged += OnButtonChanged;
        }
        library.Changed += RefreshActions;
        RefreshActions(this, EventArgs.Empty);
        session.PropertyChanged += OnSessionPropertyChanged;
        session.SelectedDeviceChanged += OnTargetChanged;
        session.SelectedProfileChanged += OnTargetChanged;
        localizer.CultureChanged += OnCultureChanged;
    }

    public IReadOnlyList<ButtonActionOption> Actions => actions;

    private Dictionary<ButtonRegion, CobraMacroBinding>? savedMacros =>
        session.SelectedDevice is { } device && session.SelectedProfile is { } profile
            ? appliedMacros.GetValueOrDefault((device.DevicePath, profile.Number))
            : null;

    private void OnButtonChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ButtonMappingOption.RepeatCount) or nameof(ButtonMappingOption.RepeatMode))
        {
            UpdatePendingChanges();
        }
    }

    // All buttons using a macro must reference the same picker item.
    private ButtonActionOption GetOrAddMacroAction(CobraMacro macro)
    {
        ButtonActionOption? option = actions.FirstOrDefault(item => item.Macro == macro);
        if (option is null)
        {
            option = new ButtonActionOption(ButtonAction.Macro, "") { Macro = macro };
            actions.Add(option);
        }
        return option;
    }

    private void RemoveUnusedCopy(ButtonActionOption option)
    {
        if (option.Macro is { } macro && !library.Items.Contains(macro) &&
            !Buttons.Any(button => button.SelectedAction == option))
        {
            actions.Remove(option);
        }
    }

    // Keep an edited or deleted copy only while a button still uses it.
    private void RefreshActions(object? sender, EventArgs e)
    {
        foreach (CobraMacro macro in library.Items)
        {
            GetOrAddMacroAction(macro);
        }
        foreach (ButtonActionOption option in actions.ToArray())
        {
            if (option.Macro is { } macro)
            {
                option.Name = library.Items.Contains(macro)
                    ? localizer.Format("Macro_Action", macro.Name)
                    : localizer.Format("Macro_Snapshot", macro.Name);
                RemoveUnusedCopy(option);
            }
        }
        UpdateActionAvailability();
    }

    public IReadOnlyList<ButtonMappingOption> Buttons { get; }

    public IEnumerable<ButtonMappingOption> MacroTargets => Buttons.Where(button => !IsOnlyLeftClick(button));

    public string TargetProfile => session.SelectedProfile?.Name ?? "";

    public bool StageMacro(ButtonMappingOption target, CobraMacro macro)
    {
        if (!CanEditMapping || !MacroTargets.Contains(target) || !library.Items.Contains(macro))
        {
            return false;
        }
        SelectedButton = target;
        ActionSelection = Actions.Single(option => option.Macro == macro);
        return target.SelectedAction.Macro == macro;
    }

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

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    public partial bool HasPendingMacroUpload { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private bool overwriteConfirmed;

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

        ButtonActionOption previous = SelectedButton.SelectedAction;
        SelectedButton.SelectedAction = value;
        if (previous.Macro is not null)
        {
            // Avalonia still enumerates the previous selection during the TwoWay binding callback.
            if (SynchronizationContext.Current is AvaloniaSynchronizationContext context)
            {
                context.Post(_ => RemoveUnusedCopy(previous), null);
            }
            else
            {
                RemoveUnusedCopy(previous);
            }
        }
        UpdatePendingChanges();
        OnPropertyChanged(nameof(MacroTargets));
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

    public bool CanApply() => CanEditMapping && HasPendingChanges && (!HasPendingMacroUpload || OverwriteConfirmed);

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (!CanApply() || session.SelectedDevice is not { } device || session.SelectedProfile is not { } profile)
        {
            return;
        }

        Dictionary<ButtonRegion, CobraMacroBinding> macros = Buttons.Where(button => button.IsMacro)
            .ToDictionary(button => button.Region, button => button.Binding!);
        IReadOnlyDictionary<ButtonRegion, ButtonAction> sent =
            Buttons.ToDictionary(button => button.Region, button => button.SelectedAction.Action);
        int reportVersion = session.BeginProfileWrite();
        session.IsBusy = true;
        OverwriteConfirmed = false;
        session.HasError = false;
        session.SetStatus(() => localizer.Format("ButtonMapping_Sending", profile.Number));
        try
        {
            await devices.ApplyButtonMappingsAsync(device, profile.Number, sent, session.Lifetime, macros);
            appliedMacros[(device.DevicePath, profile.Number)] = macros;
            appliedMappings[(device.DevicePath, profile.Number)] = sent;
            session.RecordProfileWrite(device, profile.Number, reportVersion);
            session.SetStatus(() => localizer.Format(macros.Count > 0 ? "Macro_Sent" : "ButtonMapping_Sent", profile.Number));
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
            CobraMacroBinding? binding = savedMacros?.GetValueOrDefault(button.Region);
            button.SelectedAction = binding is null
                ? Actions.Single(option => option.Action == action)
                : GetOrAddMacroAction(binding.Macro);
            button.RepeatMode = binding?.RepeatMode ?? 0;
            button.RepeatCount = binding?.RepeatCount ?? 1;
        }
        ActionSelection = SelectedButton.SelectedAction;
        RefreshActions(this, EventArgs.Empty);
        OnPropertyChanged(nameof(MacroTargets));
        OverwriteConfirmed = false;
        HasPendingMacroUpload = false;
        HasPendingChanges = false;
    }

    private void UpdatePendingChanges()
    {
        OverwriteConfirmed = false;
        IReadOnlyDictionary<ButtonRegion, ButtonAction>? mapping = appliedMapping;
        bool pending = Buttons.Any(button => button.SelectedAction.Action !=
            (mapping?.GetValueOrDefault(button.Region) ?? ButtonAction.Default) ||
            button.Binding != savedMacros?.GetValueOrDefault(button.Region));
        HasPendingMacroUpload = pending && Buttons.Any(button => button.IsMacro);
        HasPendingChanges = pending;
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
        OnPropertyChanged(nameof(TargetProfile));
        OnPropertyChanged(nameof(CanEditMapping));
        OnPropertyChanged(nameof(IsMappingUnavailable));
        OnPropertyChanged(nameof(MappingUnavailableText));
        ApplyCommand.NotifyCanExecuteChanged();
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        foreach (ButtonActionOption action in Actions.Where(option => option.Macro is null))
        {
            action.Name = localizer[$"ButtonAction_{action.Action}"];
        }
        RefreshActions(sender, e);
        OnPropertyChanged(nameof(TargetProfile));
        foreach (ButtonMappingOption button in Buttons)
        {
            button.Name = localizer[$"Region_{button.Region}"];
        }
        OnPropertyChanged(nameof(MappingUnavailableText));
    }

    public void Dispose()
    {
        library.Changed -= RefreshActions;
        session.PropertyChanged -= OnSessionPropertyChanged;
        session.SelectedDeviceChanged -= OnTargetChanged;
        session.SelectedProfileChanged -= OnTargetChanged;
        localizer.CultureChanged -= OnCultureChanged;
    }
}
