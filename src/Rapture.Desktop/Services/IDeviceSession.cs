using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Services;

// State shared by the main window and every page: the detected mice, the selected mouse and profile, the
// profile active on the mouse, battery readings, the busy flag and the status line. Pages read and update
// it instead of talking to each other.
public interface IDeviceSession : INotifyPropertyChanged, IDisposable
{
    ObservableCollection<CobraDeviceInfo> Devices { get; }

    IReadOnlyList<MouseProfileOption> Profiles { get; }

    CobraDeviceInfo? SelectedDevice { get; set; }

    MouseProfileOption? SelectedProfile { get; set; }

    // The profile the mouse reports as active, or null when unknown.
    MouseProfileOption? ActiveProfile { get; }

    int? BatteryPercentage { get; }

    bool? IsMouseAwake { get; }

    string BatteryStatus { get; }

    bool IsBusy { get; set; }

    // True while the unsaved-changes prompt is being resolved; selections are locked meanwhile.
    bool IsResolvingChanges { get; set; }

    bool CanChangeSelection { get; }

    bool NeedsSelection { get; }

    string Status { get; }

    bool HasError { get; set; }

    // Cancelled when the session is disposed, so device calls in flight stop with the app.
    CancellationToken Lifetime { get; }

    // Raised after the selected mouse changes, before the new mouse is watched.
    event EventHandler? SelectedDeviceChanged;

    // Raised after the selected profile changes.
    event EventHandler? SelectedProfileChanged;

    // Shows a status text that is rebuilt from the factory when the language changes.
    void SetStatus(Func<string> factory);

    // The current status as a factory, so a later message can wrap it and still follow language changes.
    Func<string> CaptureStatus();

    // Rebuilds the status and battery texts in the current language. Call it after the pages have renamed
    // their options, because a status text can include an option name (for example a lighting mode).
    void RefreshLocalizedText();

    // The context is a resource key such as "Error_Lighting"; the exception message itself is not translated.
    void ShowError(string contextKey, Exception exception);

    // Call before writing to a profile; pass the result to RecordProfileWrite after the write succeeded.
    int BeginProfileWrite();

    // Marks the written profile as active, unless the mouse reported its active profile during the write.
    void RecordProfileWrite(CobraDeviceInfo device, int profile, int reportVersion);
}
