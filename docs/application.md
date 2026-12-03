# First lighting application

Updated: 2026-12-03. Stack: .NET 11, Avalonia 12.2.1, HidSharp 2.6.4,
CommunityToolkit.Mvvm 8.4.2.

## Run the desktop application

From the project directory:

```powershell
dotnet run --project src/Rapture.Desktop
```

The app discovers supported USB configuration collections on opening. Select the
FA60 entry, choose a color with the picker or preset buttons, and click
**Apply color**. Device discovery and color selection send no settings. Apply
sends the captured profile 1 / Breathing sequence: a four-byte preliminary
feature report, 400 ms delay, a 13-byte RGB report, then the vendor's 400 ms
post-send delay. Updates are serialized to keep report pairs together.

Close the proprietary configuration app while testing so it does not overwrite
settings at the same time. The selection starts at orange as a sample; it does
not reflect a read of the mouse's existing settings. Applying a color selects
profile 1 parameters and Breathing mode from the captured template. The UI
shows that scope before applying.

The FA61 connection can be discovered but Apply is disabled for it until its
lighting traffic is validated. The first implementation also requires the
captured FA60 configuration collection's maximum feature length of 134 bytes.
It filters the configuration usage (`0x000b:0x0000`), rather than selecting the
first keyboard/mouse interface of the composite device.

## CLI

```powershell
# Read-only discovery. Prints the configuration interface and its device path.
dotnet run --project src/Rapture.Cli -- list

# Offline preview; these bytes match the recorded orange update.
dotnet run --project src/Rapture.Cli -- preview FFB400

# This command changes profile 1 / Breathing to the requested RGB color.
dotnet run --project src/Rapture.Cli -- apply FFFF00
```

If multiple supported mice are connected, append the exact device path shown by
`list` to `apply HEX`. The CLI refuses ambiguous target selection. Errors return
a nonzero exit code. The optional `#` in a hex color must be quoted in shells
that treat it as a comment.

Both UI and CLI share the protocol and HID service. The service revalidates the
selected interface before opening it for a write, and closes the stream after
each update. Once the preliminary report is sent, its report pair finishes
without cancellation; queued updates can be cancelled before opening a device.

## Linux permissions

Linux uses HidSharp's hidraw backend. The active desktop user needs permission
to access the mouse's hidraw nodes. A rule for the two known IDs is provided at
`packaging/linux/70-rapture-cobra.rules`.

On a systemd desktop using uaccess, install it from the project directory:

```sh
sudo install -m 644 packaging/linux/70-rapture-cobra.rules /etc/udev/rules.d/70-rapture-cobra.rules
sudo udevadm control --reload-rules
```

Reconnect the mouse/receiver afterwards. The app does not install rules or
request administrator privileges automatically. Other session/device managers
may require a distribution-specific permission setup. Linux device access,
lighting, and the rule itself have not yet been tested on Linux hardware.

## Source layout

| Project | Responsibility |
| --- | --- |
| `Rapture.Core` | RGB value type, captured packet encoder, device/service contracts, serialized report sequence |
| `Rapture.Hid` | HidSharp discovery, configuration collection matching, and feature-report transport |
| `Rapture.Desktop` | Avalonia UI and view model with toolkit-generated commands and observable state |
| `Rapture.Cli` | Read-only discovery, offline preview, and explicit apply command |
| `Rapture.Tests` | Capture-based packet checks and update sequence/failure/concurrency tests |

Each C# class, interface, and record has its own file, including commands and
test doubles. Project conventions are recorded in `AGENTS.md`.

`MainWindowViewModel` generates `SelectedDevice`, `SelectedColor`, `IsBusy`,
`Status`, and `HasError` using `[ObservableProperty]`. Calculated display values
stay read-only, with `[NotifyPropertyChangedFor]` on their source properties.
The device collection keeps its stable get-only `ObservableCollection`
reference. Service and lifetime fields are ordinary private implementation state.

`[RelayCommand]` generates `RefreshCommand`, `ApplyCommand`, and
`ChoosePresetCommand`; XAML binds to those names. Async method names lose the
`Async` suffix during command generation. `[NotifyCanExecuteChangedFor]` keeps
command availability synchronized with selection and busy state. Custom command
classes and manual notification setters were removed.

## Validation completed

- The full solution builds on Windows with .NET 11.
- Ten tests pass: both captured colors, exact report/delay sequence, stopping
  after a preliminary transfer failure, rejecting an unvalidated transport,
  non-interleaving concurrent updates, cancelling before opening a device,
  generated refresh/apply command state, and color-preview notifications.
- CLI preview prints the exact captured orange command bytes.
- Read-only CLI discovery on Windows finds `1d57:fa60`, version
  `0x1101`, maximum feature length 134, on `MI_02/Col04`.
- All source C# types were checked for one matching type per file.

Run the checks with:

```powershell
dotnet build src/Rapture.slnx
dotnet test src/Rapture.slnx
```

UI runtime, independent physical color changes, Linux behavior, and
app-exit/reconnect persistence remain manual tests.
Do not treat passing encoder tests as hardware validation.

## Next features

Confirm the first color update, compare an optional replay capture with the
vendor sequence, and check persistence. Then validate FA61 traffic and collect
controlled captures for effects, DPI, polling rate, button assignments, and
macros before exposing those controls. Existing static analysis is a starting
point for those captures.
