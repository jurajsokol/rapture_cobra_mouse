using System;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Rapture.Ui.ViewModels;

// A preset lighting color. Hex is the value sent to the device when the preset is applied; the name is
// translated text looked up with ResourceKey. Options are equal when their colors are equal.
public sealed partial class ColorPresetOption : ObservableObject, IEquatable<ColorPresetOption>
{
    public ColorPresetOption(string resourceKey, string name, string hex)
    {
        ResourceKey = resourceKey;
        this.name = name;
        Hex = hex;
        Color color = Color.Parse(hex);
        Brush = new ImmutableSolidColorBrush(color);
        CheckBrush = 299 * color.R + 587 * color.G + 114 * color.B > 145000 ? Brushes.Black : Brushes.White;
    }

    public string ResourceKey { get; }

    public string Hex { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Tooltip))]
    private string name;

    public string Tooltip => $"{Name} · {Hex}";

    public IBrush CheckBrush { get; }

    public ISolidColorBrush Brush { get; }

    public static IReadOnlyList<ColorPresetOption> CreateLightingPalette(Func<string, string> translate)
    {
        ColorPresetOption CreateColorPreset(string key, string hex) => new(key, translate(key), hex);

        return Array.AsReadOnly<ColorPresetOption>(
        [
            CreateColorPreset("Color_Amber", "#FFB400"),
            CreateColorPreset("Color_Orange", "#FF6A00"),
            CreateColorPreset("Color_Red", "#FF3B3B"),
            CreateColorPreset("Color_Pink", "#FF4FD8"),
            CreateColorPreset("Color_Violet", "#8B5CF6"),
            CreateColorPreset("Color_Blue", "#3B82F6"),
            CreateColorPreset("Color_Cyan", "#22D3EE"),
            CreateColorPreset("Color_Lime", "#9BE15D"),
            CreateColorPreset("Color_White", "#FFFFFF"),
            CreateColorPreset("Color_Yellow", "#FFFF00")
        ]);
    }

    public bool Equals(ColorPresetOption? other) =>
        other is not null && string.Equals(Hex, other.Hex, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as ColorPresetOption);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Hex);
}
