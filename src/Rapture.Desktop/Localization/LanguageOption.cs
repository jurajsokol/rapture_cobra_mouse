using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Rapture.Desktop.Localization;

// An entry of the language picker. A null Code means "follow the system language". Options are equal
// when their codes are equal, so a renamed option still matches the current selection.
public sealed partial class LanguageOption : ObservableObject, IEquatable<LanguageOption>
{
    public LanguageOption(string? code, string name)
    {
        Code = code;
        this.name = name;
    }

    public string? Code { get; }

    [ObservableProperty]
    private string name;

    public bool Equals(LanguageOption? other) => other is not null && Code == other.Code;

    public override bool Equals(object? obj) => Equals(obj as LanguageOption);

    public override int GetHashCode() => Code?.GetHashCode() ?? 0;
}
