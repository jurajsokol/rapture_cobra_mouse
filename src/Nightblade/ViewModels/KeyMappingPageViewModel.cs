using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Nightblade.ViewModels;

// The Key mapping page. UI only: key mapping is not implemented yet, so nothing here talks to the keyboard.
// Selecting a key and an action only changes what the page shows; Apply and Reset stay disabled.
public partial class KeyMappingPageViewModel : ObservableObject
{
    public const string UnavailableText = "Key mapping is not available yet. You can look around, but nothing is sent to the keyboard.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedKey))]
    [NotifyPropertyChangedFor(nameof(SelectedKeyText))]
    private string? selectedKeyId;

    [ObservableProperty]
    private string? selectedAction;

    // Placeholder actions; they are not wired to anything.
    public IReadOnlyList<string> Actions { get; } =
    [
        "Default (no change)",
        "Disabled",
        "Another key",
        "Media: Play / Pause",
        "Media: Next track",
        "Media: Volume up",
        "Media: Volume down",
        "Macro"
    ];

    public bool HasSelectedKey => SelectedKeyId is not null;

    public string SelectedKeyText => SelectedKeyId ?? "No key selected";

    // Key mapping cannot be applied yet; the Apply and Reset buttons bind their availability to this.
    public bool IsMappingAvailable => false;

    public string MappingUnavailableText => UnavailableText;

    // Shows the clicked key in the selected-key card. Sends nothing to the keyboard.
    [RelayCommand]
    private void SelectKey(string? keyId)
    {
        SelectedKeyId = keyId;
    }
}
