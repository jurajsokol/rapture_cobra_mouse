using System;
using System.ComponentModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.Services;

namespace Rapture.Desktop.ViewModels;

// The profiles page: shows the profile active on the mouse and switches to another one.
public partial class ProfilesPageViewModel : ObservableObject, IDisposable
{
    private readonly ICobraDeviceService devices;
    private readonly IDeviceSession session;
    private readonly ILocalizer localizer;
    private bool isDisposed;
    // The active profile last seen, so the pending choice can follow it until the user picks another one.
    private MouseProfileOption? knownActiveProfile;

    public ProfilesPageViewModel(ICobraDeviceService devices, IDeviceSession session, ILocalizer localizer)
    {
        this.devices = devices;
        this.session = session;
        this.localizer = localizer;
        knownActiveProfile = session.ActiveProfile;
        session.PropertyChanged += OnSessionPropertyChanged;
        session.SelectedDeviceChanged += OnSelectedDeviceChanged;
        localizer.CultureChanged += OnCultureChanged;
    }

    public IDeviceSession Session => session;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingProfileSwitch))]
    [NotifyPropertyChangedFor(nameof(ApplyProfileSwitchLabel))]
    [NotifyCanExecuteChangedFor(nameof(ApplyProfileSwitchCommand))]
    private MouseProfileOption? pendingActiveProfile;

    public bool CanSelectActiveProfile =>
        session.CanChangeSelection && session.SelectedDevice?.SupportsProfileSwitch == true;
    public bool HasPendingProfileSwitch =>
        PendingActiveProfile is not null && PendingActiveProfile != session.ActiveProfile;
    public string ApplyProfileSwitchLabel => localizer.Format("Profiles_Apply", PendingActiveProfile?.Name ?? "");

    // Sidebar summary, for example "Active: Profile 2".
    public string ProfilesPageSummary => session.ActiveProfile is { } profile
        ? localizer.Format("Profiles_ActiveSummary", profile.Name)
        : localizer["Profiles_Unknown"];
    public bool ShowProfileSwitchNotice =>
        session.SelectedDevice?.SupportsProfileSwitch != true || session.ActiveProfile is null;
    public string ProfileSwitchNotice => session.SelectedDevice switch
    {
        null => localizer["Profiles_SelectMouse"],
        { SupportsProfileSwitch: false } => localizer["Profiles_Unsupported"],
        _ => localizer["Profiles_Unknown"]
    };

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(IDeviceSession.ActiveProfile):
                OnActiveProfileChanged();
                break;
            case nameof(IDeviceSession.CanChangeSelection):
                OnPropertyChanged(nameof(CanSelectActiveProfile));
                ApplyProfileSwitchCommand.NotifyCanExecuteChanged();
                break;
        }
    }

    private void OnActiveProfileChanged()
    {
        MouseProfileOption? oldValue = knownActiveProfile;
        MouseProfileOption? newValue = session.ActiveProfile;
        knownActiveProfile = newValue;
        if (PendingActiveProfile is null || PendingActiveProfile == oldValue)
        {
            PendingActiveProfile = newValue;
        }
        OnPropertyChanged(nameof(ProfilesPageSummary));
        OnPropertyChanged(nameof(ProfileSwitchNotice));
        OnPropertyChanged(nameof(ShowProfileSwitchNotice));
        OnPropertyChanged(nameof(HasPendingProfileSwitch));
        ApplyProfileSwitchCommand.NotifyCanExecuteChanged();
    }

    private void OnSelectedDeviceChanged(object? sender, EventArgs e)
    {
        PendingActiveProfile = null;
        OnPropertyChanged(nameof(CanSelectActiveProfile));
        OnPropertyChanged(nameof(ProfileSwitchNotice));
        OnPropertyChanged(nameof(ShowProfileSwitchNotice));
        ApplyProfileSwitchCommand.NotifyCanExecuteChanged();
    }

    private void OnCultureChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ProfilesPageSummary));
        OnPropertyChanged(nameof(ProfileSwitchNotice));
        OnPropertyChanged(nameof(ApplyProfileSwitchLabel));
    }

    private bool CanApplyProfileSwitch() => CanSelectActiveProfile && HasPendingProfileSwitch;

    [RelayCommand(CanExecute = nameof(CanApplyProfileSwitch))]
    private async Task ApplyProfileSwitchAsync()
    {
        if (!CanApplyProfileSwitch() || session.SelectedDevice is not { } device ||
            PendingActiveProfile is not { } profile)
        {
            return;
        }

        int reportVersion = session.BeginProfileWrite();
        session.IsBusy = true;
        session.HasError = false;
        try
        {
            await devices.SwitchProfileAsync(device, profile.Number, session.Lifetime);
            session.RecordProfileWrite(device, profile.Number, reportVersion);
        }
        catch (OperationCanceledException) when (session.Lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            session.ShowError("Error_ProfileSwitch", exception);
        }
        finally
        {
            session.IsBusy = false;
        }
    }

    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }
        isDisposed = true;
        session.PropertyChanged -= OnSessionPropertyChanged;
        session.SelectedDeviceChanged -= OnSelectedDeviceChanged;
        localizer.CultureChanged -= OnCultureChanged;
    }
}
