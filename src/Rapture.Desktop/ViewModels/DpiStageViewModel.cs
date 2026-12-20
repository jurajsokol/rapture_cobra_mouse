using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Collections;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Ui.ViewModels;

namespace Rapture.Desktop.ViewModels;

public sealed partial class DpiStageViewModel : ObservableObject
{
    private readonly ILocalizer localizer;

    public static AvaloniaList<double> Ticks { get; } = new(
        Enumerable.Range(1, CobraDpiProtocol.HighRangeThreshold / 100).Select(step => (double)step * 100)
            .Concat(Enumerable.Range(CobraDpiProtocol.HighRangeThreshold / 200 + 1,
                    (CobraDpiProtocol.MaximumDpi - CobraDpiProtocol.HighRangeThreshold) / 200)
                .Select(step => (double)step * 200)));

    public DpiStageViewModel(int number, int dpi, ILocalizer localizer,
        IReadOnlyList<ColorPresetOption>? colorPresets = null)
    {
        Number = number;
        this.dpi = dpi;
        appliedDpi = dpi;
        dpiInput = FormatDpi(dpi);
        this.localizer = localizer;
        ColorPresets = colorPresets ?? [];
        wheelColor = appliedWheelColor = CobraDpiProtocol.DefaultStageColors[number - 1];
        isStageEnabled = appliedIsStageEnabled = !CanToggleEnabled;
    }

    public int Number { get; }
    public string Name => localizer.Format("DpiStage_Name", Number);
    public string ShortName => localizer.Format("DpiStage_ShortName", Number);
    public string InputName => localizer.Format("DpiStage_InputName", Number);
    public string EnableName => localizer.Format("DpiStage_Enable", Number);
    public bool CanToggleEnabled => Number > CobraDpiProtocol.DefaultEnabledStageCount;
    public string WheelColorName => localizer.Format("DpiStage_WheelColor", Number,
        SelectedColorPreset?.Name ?? WheelColor.ToString());
    public IReadOnlyList<ColorPresetOption> ColorPresets { get; }

    // Call after the language changes so the bound names are read again.
    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(ShortName));
        OnPropertyChanged(nameof(InputName));
        OnPropertyChanged(nameof(EnableName));
        OnPropertyChanged(nameof(WheelColorName));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private int dpi;

    partial void OnDpiChanged(int value)
    {
        DpiInput = FormatDpi(value);
    }

    // Last value sent to the mouse (or the factory value before the first send).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private int appliedDpi;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    [NotifyPropertyChangedFor(nameof(WheelColorBrush))]
    [NotifyPropertyChangedFor(nameof(WheelColorName))]
    [NotifyPropertyChangedFor(nameof(SelectedColorPreset))]
    private RgbColor wheelColor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private RgbColor appliedWheelColor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private bool isStageEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEdits))]
    private bool appliedIsStageEnabled;

    public IBrush WheelColorBrush => SelectedColorPreset?.Brush ??
        new SolidColorBrush(Color.FromRgb(WheelColor.Red, WheelColor.Green, WheelColor.Blue));
    public bool HasEdits => Dpi != AppliedDpi || WheelColor != AppliedWheelColor ||
        IsStageEnabled != AppliedIsStageEnabled;

    public ColorPresetOption? SelectedColorPreset
    {
        get
        {
            RgbColor shown = new(
                WheelColor.Red == 0 ? (byte)0 : byte.MaxValue,
                WheelColor.Green == 0 ? (byte)0 : byte.MaxValue,
                WheelColor.Blue == 0 ? (byte)0 : byte.MaxValue);
            string hex = shown.ToString();
            return ColorPresets.FirstOrDefault(preset => preset.Hex == hex);
        }
        set
        {
            if (value is not null && ColorPresets.Contains(value) && RgbColor.TryParse(value.Hex, out RgbColor color))
            {
                WheelColor = color;
            }
        }
    }

    // Text of the stage's number field. A committed number snaps to the nearest DPI value the mouse
    // supports; text that is not a number is replaced by the current DPI.
    [ObservableProperty]
    private string dpiInput;

    partial void OnDpiInputChanged(string value)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed))
        {
            Dpi = Snap(typed);
        }
        DpiInput = FormatDpi(Dpi);
    }

    // Commits the number field, for example when Enter is pressed.
    [RelayCommand]
    private void CommitDpiInput(string? text)
    {
        DpiInput = text ?? "";
    }

    [RelayCommand]
    private void Increase() => Dpi = NextDpi(Dpi, 1);

    [RelayCommand]
    private void Decrease() => Dpi = NextDpi(Dpi, -1);

    internal static int NextDpi(int current, int direction)
    {
        int index = Ticks.IndexOf(Snap(current));
        return (int)Ticks[Math.Clamp(index + direction, 0, Ticks.Count - 1)];
    }

    public void MarkApplied(int value, RgbColor color, bool enabled)
    {
        AppliedDpi = value;
        AppliedWheelColor = color;
        AppliedIsStageEnabled = enabled;
    }

    // Restores the last applied stage settings. Sends nothing.
    public void Reset()
    {
        Dpi = AppliedDpi;
        WheelColor = AppliedWheelColor;
        IsStageEnabled = AppliedIsStageEnabled;
    }

    // The supported DPI value nearest to the given one: 100 DPI steps through 5000, then 200 DPI
    // steps through 10000 (the slider ticks). A value halfway between two steps goes up.
    public static int Snap(int value)
    {
        double nearest = Ticks[0];
        foreach (double tick in Ticks)
        {
            if (Math.Abs(tick - value) <= Math.Abs(nearest - value))
            {
                nearest = tick;
            }
        }
        return (int)nearest;
    }

    private static string FormatDpi(int value) => value.ToString(CultureInfo.InvariantCulture);
}
