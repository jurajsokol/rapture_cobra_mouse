using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;
using Rapture.Desktop.Services;

namespace Rapture.Desktop.ViewModels;

public sealed partial class MacrosPageViewModel : ObservableObject
{
    private readonly MacroLibrary library;
    private readonly INavigationService navigation;
    private readonly List<byte> held = [];
    private readonly Stopwatch timer = new();
    private uint metadata;

    public MacrosPageViewModel(MacroLibrary library, ButtonMappingPageViewModel mapping, INavigationService navigation)
    {
        this.library = library;
        this.navigation = navigation;
        Mapping = mapping;
        error = library.LoadError;
        Selected = Items.FirstOrDefault();
    }

    public IReadOnlyList<CobraMacro> Items => library.Items;
    public ButtonMappingPageViewModel Mapping { get; }
    public ObservableCollection<MacroStepViewModel> Steps { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AssignCommand))]
    private CobraMacro? selected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AssignCommand))]
    private ButtonMappingOption? target;

    [ObservableProperty]
    private MacroStepViewModel? current;

    [ObservableProperty]
    private string name = "";

    [ObservableProperty]
    private string? error;

    [ObservableProperty]
    private int timing;

    [ObservableProperty]
    private int fixedDelay = 10;

    [ObservableProperty]
    private bool isRecording;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AssignCommand))]
    private bool isEditing;

    partial void OnSelectedChanged(CobraMacro? value)
    {
        Target = null;
        Load(value);
    }

    private bool CanAssign() => !IsEditing && Selected is not null && Target is not null;

    [RelayCommand(CanExecute = nameof(CanAssign))]
    private void Assign()
    {
        if (!IsEditing && Selected is { } macro && Target is { } button && Mapping.StageMacro(button, macro))
        {
            navigation.NavigateTo(AppPage.ButtonMapping);
        }
    }

    private void Load(CobraMacro? macro)
    {
        Name = macro?.Name ?? "";
        metadata = macro?.Metadata ?? 0;
        Steps.Clear();
        foreach (CobraMacroStep step in macro?.Steps ?? [])
        {
            Steps.Add(new(step));
        }
        Current = Steps.FirstOrDefault();
        Error = library.LoadError;
    }

    [RelayCommand]
    private void New()
    {
        Selected = null;
        Load(null);
        IsEditing = true;
    }

    [RelayCommand]
    private void Edit() => IsEditing = Selected is not null;

    [RelayCommand]
    private void Cancel()
    {
        StopRecording();
        Load(Selected);
        IsEditing = false;
    }

    public void Import(byte[] data)
    {
        CobraMacro macro = CobraMacro.Decode(data);
        New();
        Load(macro);
    }

    [RelayCommand]
    private void Save() => Commit(new(Name.Trim(), Steps.Select(step => step.ToStep()).ToArray(), metadata));

    [RelayCommand]
    private void Delete() => Commit(null);

    private void Commit(CobraMacro? replacement)
    {
        try
        {
            if (replacement is not null)
            {
                CobraMacroProtocol.CreateReport(1, new(replacement));
            }
            library.Update(Selected, replacement);
            IsEditing = false;
            OnPropertyChanged(nameof(Items));
            Selected = replacement ?? Items.FirstOrDefault();
            Error = null;
        }
        catch (Exception exception)
        {
            Error = exception.Message;
        }
    }

    [RelayCommand]
    private void AddPair()
    {
        if (Steps.Count + 2 > CobraMacro.MaxSteps)
        {
            return;
        }
        byte code = Current?.Key.Code ?? 4;
        ushort delay = Timing == 2 ? (ushort)2 : (ushort)FixedDelay;
        Steps.Add(new(new(code, true, delay)));
        Steps.Add(new(new(code, false, delay)));
        Current = Steps[^2];
    }

    [RelayCommand]
    private void Remove()
    {
        if (Current is { } step)
        {
            Steps.Remove(step);
        }
    }

    [RelayCommand]
    private void Move(int delta)
    {
        if (Current is { } step)
        {
            int index = Steps.IndexOf(step);
            if (index >= 0 && index + delta >= 0 && index + delta < Steps.Count)
            {
                Steps.Move(index, index + delta);
                Current = step;
            }
        }
    }

    [RelayCommand]
    private void Clear() => Steps.Clear();

    [RelayCommand]
    private void Record()
    {
        if (IsEditing && Steps.Count + 2 <= CobraMacro.MaxSteps)
        {
            Error = null;
            IsRecording = true;
            timer.Reset();
        }
    }

    public void Capture(byte code, bool pressed)
    {
        if (!IsRecording)
        {
            return;
        }
        // Reserve room for a release for every held key, even if focus is lost.
        if (pressed)
        {
            if (Steps.Count + held.Count + 2 > CobraMacro.MaxSteps || held.Contains(code))
            {
                return;
            }
            held.Add(code);
        }
        else if (!held.Remove(code))
        {
            return;
        }

        if (Steps.Count > 0 && timer.IsRunning)
        {
            Steps[^1].Delay = Timing switch
            {
                0 => (int)Math.Min(timer.ElapsedMilliseconds, 51199),
                1 => FixedDelay,
                _ => 2
            };
        }
        timer.Restart();
        MacroStepViewModel step = new(new(code, pressed, 0));
        Steps.Add(step);
        Current = step;
        if (Steps.Count == CobraMacro.MaxSteps)
        {
            IsRecording = false;
        }
    }

    [RelayCommand]
    public void StopRecording()
    {
        for (int index = held.Count - 1; index >= 0; index--)
        {
            Capture(held[index], false);
        }
        IsRecording = false;
        timer.Reset();
    }
}
