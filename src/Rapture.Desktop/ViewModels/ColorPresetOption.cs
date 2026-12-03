using System;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

// A preset lighting color. Hex is the value sent to the mouse when the preset is applied; the name is
// translated text looked up with ResourceKey. Options are equal when their colors are equal.
public sealed partial class ColorPresetOption : ObservableObject, IEquatable<ColorPresetOption>
{
    public ColorPresetOption(string resourceKey, string name, string hex)
    {
        ResourceKey = resourceKey;
        this.name = name;
        Hex = hex;
    }

    public string ResourceKey { get; }

    public string Hex { get; }

    [ObservableProperty]
    private string name;

    public IBrush Brush
    {
        get
        {
            RgbColor.TryParse(Hex, out RgbColor color);
            return new ImmutableSolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue));
        }
    }

    public bool Equals(ColorPresetOption? other) =>
        other is not null && string.Equals(Hex, other.Hex, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as ColorPresetOption);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Hex);
}
