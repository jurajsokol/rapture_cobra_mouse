using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nightblade.Device;

namespace Nightblade.ViewModels;

public partial class GamingModePageViewModel : ObservableObject
{
    private readonly INightbladeDeviceService deviceService;
    private NightbladeGamingModeSettings baseline = new(false, false, false, false);

    public GamingModePageViewModel(INightbladeDeviceService deviceService)
    {
        this.deviceService = deviceService;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BlockedShortcutKeys))]
    private bool enabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BlockedShortcutKeys))]
    private bool disableAltTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BlockedShortcutKeys))]
    private bool disableAltF4;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BlockedShortcutKeys))]
    private bool disableWindowsKey;

    [ObservableProperty]
    private string status = "Settings start at defaults. Apply to write them to the GK600.";

    public IReadOnlyList<string> BlockedShortcutKeys
    {
        get
        {
            List<string> keys = new();
            if (Enabled)
            {
                if (DisableAltTab || DisableAltF4)
                {
                    keys.Add("LAlt");
                    keys.Add("RAlt");
                }
                if (DisableAltTab)
                {
                    keys.Add("Tab");
                }
                if (DisableAltF4)
                {
                    keys.Add("F4");
                }
                if (DisableWindowsKey)
                {
                    keys.Add("LWin");
                }
            }

            return keys;
        }
    }

    [RelayCommand]
    private void Reset()
    {
        Enabled = baseline.Enabled;
        DisableAltTab = baseline.DisableAltTab;
        DisableAltF4 = baseline.DisableAltF4;
        DisableWindowsKey = baseline.DisableWindowsKey;
        Status = "Edits discarded. Keyboard unchanged.";
    }

    [RelayCommand]
    private async Task ApplyAsync(CancellationToken cancellationToken)
    {
        NightbladeGamingModeSettings settings = new(Enabled, DisableAltTab, DisableAltF4, DisableWindowsKey);
        Status = "Applying gaming mode…";
        try
        {
            if (await deviceService.ApplyGamingModeAsync(settings, cancellationToken))
            {
                baseline = settings;
                Status = settings.Enabled ? "Gaming mode applied." : "Gaming mode turned off.";
            }
            else
            {
                Status = "No supported GK600 found. Check the USB connection and try again.";
            }
        }
        catch (OperationCanceledException)
        {
            Status = "Gaming mode upload cancelled.";
        }
        catch (Exception exception)
        {
            Status = exception.Message;
        }
    }
}
