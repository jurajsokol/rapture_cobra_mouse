using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Rapture.Desktop.ViewModels;

// A selectable lighting direction. Options are equal when their values are equal, so renaming one for a new
// language keeps the current selection.
public sealed partial class LightingDirectionOption : ObservableObject, IEquatable<LightingDirectionOption>
{
    public LightingDirectionOption(int value, string name)
    {
        Value = value;
        this.name = name;
    }

    public int Value { get; }

    [ObservableProperty]
    private string name;

    public bool Equals(LightingDirectionOption? other) => other is not null && Value == other.Value;

    public override bool Equals(object? obj) => Equals(obj as LightingDirectionOption);

    public override int GetHashCode() => Value;
}
