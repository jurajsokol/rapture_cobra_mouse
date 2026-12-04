using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Rapture.Desktop.ViewModels;

// A selectable mouse profile. Options are equal when their numbers are equal, so renaming one for a new
// language keeps the current selection.
public sealed partial class MouseProfileOption : ObservableObject, IEquatable<MouseProfileOption>
{
    public MouseProfileOption(int number, string name)
    {
        Number = number;
        this.name = name;
    }

    public int Number { get; }

    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private bool isActive;

    public bool Equals(MouseProfileOption? other) => other is not null && Number == other.Number;

    public override bool Equals(object? obj) => Equals(obj as MouseProfileOption);

    public override int GetHashCode() => Number;
}
