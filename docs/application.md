# Cobra Stealth desktop application

Stack: .NET 11, Avalonia 12.2.1, HidSharp 2.6.4,
CommunityToolkit.Mvvm 8.4.2.

## Run the desktop application

From the project directory:

```powershell
dotnet run --project src/Rapture.Desktop
```

The app discovers supported USB configuration collections on opening. Select the
FA60 entry in the top bar, choose a **Profile** (1–5), choose a lighting mode, and
click the primary Apply button in the bottom bar. Modes are Off,
Static, Breathing, Neon, Cycle breathing, Static (DPI), Breathing (DPI), Wave,
and Marquee mixed color.
Static and Breathing use the color picker (saturation/brightness area, hue slider
and HEX field) or the preset swatches. Seven modes offer a **Brightness** slider
with levels 1–8. Off disables the effect, and Wave uses fixed brightness.
Breathing, Neon, Cycle breathing, Breathing (DPI), Wave, and Marquee mixed color offer an **Animation
speed** slider with eight steps (1 slow, 8 fast). Brightness and speed selections
are retained when switching modes. Edits take effect on Apply.

In both DPI modes, **Cycle DPI colors** steps through the DPI palette and
**Active DPI color** uses the wheel's color at the moment you click Apply. Static
(DPI) holds each selected color at a steady brightness. Breathing (DPI) fades
each selected color in and out. After switching DPI stages, click **Use current
wheel color** to reapply an already saved effect. The preview approximates the timing and uses
the default DPI palette, with stage 3 blue as the single-color sample. The FA60
body-lighting test used the existing DPI color table. How these effects respond
to custom stage colors remains unverified.

**Direction** defaults to value 1. In Wave, it travels **Left to right**. In
Marquee mixed color, it means **Start on right**, followed by a return pass from
the left. Value 0 mirrors the motion. In the DPI modes, value 1 means **Cycle
DPI colors** and value 0 means **Active DPI color**. See the
[direction investigation](lighting-direction.md) for
hardware observations and remaining checks.

Each profile retains its own mode, color, brightness, speed, and direction selection during
the current app session. Changing the editor's target profile only loads that
selection into the editor; it sends no commands. These selections are shared across the device
selector and are not saved to disk. New sessions start with sample defaults for
all five profiles. The selector identifies the target for a lighting update; it
does not read or confirm the mouse's active profile.

### Pages

The tabs are **Performance** (DPI stages and polling rate), **Lighting**,
**Buttons**, and **Macros**. A dot marks tabs with unapplied changes.
Open **Profiles** using **Profile ›** beside the numbered profile selector.
The last page shown is saved as `Page` in `settings.json`.
Switching pages only changes the UI and sends nothing.

**Profiles** lists all five profiles. The active badge reflects a profile
reported by the mouse or the most recent successfully sent profile switch.
The app shows an unknown state when it has neither. Select a different
profile to reveal **Apply**, which sends the profile switch on FA60. The
profile picker on the settings pages still selects which profile to edit.

**Buttons** lets you select one of the seven mouse buttons from the
diagram or list and choose an action. On FA60, **Apply changes** writes the complete
button table to the selected profile. The editor uses factory defaults until
the app successfully writes that mouse and profile in the current session.
Use **Reset** to return to the last applied assignments or the defaults.
Assign **Left click** to another button before reassigning the only button
that performs it.

### Save a macro to the mouse

1. Select the **FA60** connection. In **Buttons**, choose the destination
   profile (1–5). This selects the write target without switching the mouse’s
   active profile.
2. Open **Macros** and choose **New**. Enter a name, click **Record**, press
   the keys or click inside the recording area, then click **Stop recording**.
   Alternatively, use **Import** to open a `.macro` file.
3. Review the steps and delays. Click **Save to library** to save on the
   computer only. You can also **Export** a saved macro to a `.macro` file.
4. Select the saved macro, choose a button next to the profile name, and click
   **Assign**. The app opens **Buttons** for review without sending data.
5. Choose **Repeat count** and set it to **1** for one execution per click,
   or choose **While held** or **Until interrupted**. Check all assignments.
6. If you accept the overwrite risk, check the acknowledgement and click
   **Save to mouse**. Changes to assignments or repeat settings clear the
   acknowledgement.

Each assignment keeps a copy of the macro. After editing a library entry,
assign the updated version to the button and save to the mouse again.

The FA60 upload sends all assigned macro definitions followed by the complete
24-slot button table. The 17 hidden slots receive factory defaults. Shared IDs
can overwrite macros used by other profiles. A failed transfer can leave
partial changes. A successful transfer does not verify playback or persistence
after power loss. There is no verified onboard rollback.

### Apply and Reset

The bottom bar’s **Apply changes** button sends the current tab’s pending
settings to the selected profile. On **Buttons**, the label changes to
**Save to mouse** when the pending mapping includes a macro. Review and
acknowledge the overwrite warning before sending it.

**Reset** restores only the current page's settings for the selected profile
to their last applied values and sends nothing. Before the first Apply the
editor uses sample lighting, factory DPI and button assignments, and no
selected polling rate.

An edit is compared with the last values applied to that mouse and profile in
this session, or with the sample values before the first Apply. Edited DPI
stages show a small marker.

Changing the editor's target profile, mouse, page or theme only changes the UI and sends nothing.
The theme button in the top bar switches between dark (default) and light
themes. The choice is saved to `settings.json` in the user's application data
folder (`%APPDATA%\Rapture` on Windows, `~/.config/Rapture` on Linux). No device
settings are stored there.

## Language

The app is available in English, Czech (Čeština) and Slovak (Slovenčina). The
language picker in the top bar switches the whole UI immediately, without a
restart, and sends nothing to the mouse. **System default** follows the
operating system language when it is Czech or Slovak and uses English otherwise.
An explicit choice is saved as `Language` (`"en"`, `"cs"` or `"sk"`) in
`settings.json`; the system default is stored as no value.

Texts live in `Rapture.Desktop/Localization/Strings.resx` (English, the neutral
language), `Strings.cs.resx` and `Strings.sk.resx`. XAML uses
`{loc:Tr Key}`; the view model reads texts through `ILocalizer`. To add a text,
add the key to all three files. A test checks that every English key has a Czech
and a Slovak text with the same `{0}` placeholders. Count-dependent texts use
`_One`, `_Few` and `_Other` keys (Czech and Slovak need the `_Few` form for
2–4). Brand and product names, DPI/Hz units, hex colors and device ids are not
translated, and error details that come from the operating system or the device
library stay as they are. The last status message is rebuilt in the new language
when the language changes.

The live preview tints the strip, ring and glow to show the selected effect.
In Neon mode they cycle through the same colors together, using the recorded
cycle of about 5.87 seconds at speed 5.
Cycle Breathing fades through seven colors in sync, with about 4.15 seconds per
color at speed 7. Wave moves several colors across the strip and follows the
selected direction. Each point on the strip repeats its sequence about every
2.93 seconds at speed 5. Marquee mixed color sends two passes of six colors
across the strip in opposite directions, then pauses in the dark. Its loop takes
about six seconds at speed 4. The recorded previews use estimated timing at
other speeds. Breathing uses an illustrative pulse.
Hovering or focusing a mouse button names it in the preview. Activating the
button in the preview opens its assignment in **Button mapping**.

### Reports

Device discovery and editing settings send no settings. Applying lighting
sends the selected profile in both reports: a four-byte preliminary
feature report, 400 ms delay, a 13-byte lighting report, then the vendor's 400 ms
post-send delay. Updates are serialized to keep report pairs together.

Close the proprietary configuration app while testing so it does not overwrite
settings at the same time. The selection starts at orange as a sample; it does
not reflect a read of the mouse's existing settings. The initial mode is Breathing
with brightness 8 and speed 2. Applying targets the chosen profile with its mode,
brightness, speed, and direction. Remaining unknown parameters retain their captured
values. Mode IDs, brightness, speed, and direction encoding are recovered from the installed vendor resources and packet
builder; only the original Breathing color payloads have been captured on USB.
Direction control in Wave and Marquee is manually confirmed by the user. The
DPI mode tests covered both brightness endpoints and the speed endpoints for
Breathing (DPI). Direction in the other modes, the remaining brightness and
speed endpoints, and profiles 2–5 still require independent hardware validation.
The five-profile range and profile bytes come from static vendor
analysis; existing USB captures cover only profile 1. Active-profile behavior and
persistence after app exit or reconnect still require manual checks.

On FA60, the **Performance** page lets you edit eight DPI stages and choose a
polling rate of 125, 250, 500, or 1000 Hz (a report every 8, 4, 2 or 1 ms). Each
stage has its own row with a wheel color swatch, a slider, and a number field.
Select a swatch to choose Off, Red, Green, Blue, Yellow, Magenta, Cyan, or
White for the wheel. Use the checkboxes beside stages 6–8 to include them in
the DPI cycle. The **Stage overview** chart compares enabled stages. Apply
sends all eight DPI values and wheel colors and the enable mask when any
stage is edited. Changing
only the polling rate sends only the polling rate report. Reset restores the
last applied values for that profile in the current session.

The editor remembers selections per device and profile for the session. It
starts with 800, 1200, 2000, 3200, and 5000 DPI for the first five stages,
5000 DPI for each disabled extra stage, and no polling rate selected.
The DPI sliders use 100 DPI steps through 5000, then 200 DPI steps
through 10000. A number typed into a stage's field is applied when you press
Enter or leave the field; it snaps to the nearest of those steps (halfway goes
up) and is clamped to 100–10000, and text that is not a number restores the
current value. The app cannot read back these settings. The editor starts with
the vendor wheel colors, and DPI writes use the vendor's stage template,
including starting stage 3. A custom stage-3 wheel color was verified on FA60.
Stages 6–8 have been verified in the app and report encoding. Physical
cycling through them still needs a hardware test.
The Lighting page links to this editor in both DPI effects. Custom colors in
the body effects still need hardware validation.

The FA61 connection can be discovered but Apply is disabled for it until its
lighting traffic is validated. The first implementation also requires the
captured FA60 configuration collection's maximum feature length of 134 bytes.
It filters the configuration usage (`0x000b:0x0000`), rather than selecting the
first keyboard/mouse interface of the composite device.

Battery monitoring starts when a mouse is selected. Its level appears in the top
bar (icon in quarters, percentage as text) and updates in 10% steps. The app listens to the matching
monitor collection without sending feature or output reports. It shows a waiting
message until a battery event arrives and reports sleep or monitoring errors
separately from lighting status. Refresh devices restarts the listener; switching
mice or closing the window cancels it. FA60 and FA61 monitoring routes are
implemented, with independent hardware tests pending. See [battery evidence and
the manual test checklist](battery.md).

## CLI

```powershell
# Read-only discovery. Prints the configuration interface and its device path.
dotnet run --project src/Rapture.Cli -- list

# Read-only battery snapshot; waits up to 10 seconds for an event.
dotnet run --project src/Rapture.Cli -- battery

# Offline preview; these bytes match the recorded orange update.
dotnet run --project src/Rapture.Cli -- preview FFB400

# This command changes profile 1 / Breathing to the requested RGB color.
dotnet run --project src/Rapture.Cli -- apply FFFF00
```

If multiple supported mice are connected, append the exact device path shown by
`list` to `apply HEX` or `battery`. The CLI refuses ambiguous target selection. Errors return
a nonzero exit code. The optional `#` in a hex color must be quoted in shells
that treat it as a comment.

The battery command prints the first valid percentage and exits. Wake the mouse
if it times out. It sends no device commands and does not infer a charging state
from the product ID.

Both UI and CLI share the protocol and HID service. The service revalidates the
selected interface before opening it for a write, and closes the stream after
each update. Once the preliminary report is sent, its report pair finishes
without cancellation; queued updates can be cancelled before opening a device.

## Linux permissions

Linux uses HidSharp's hidraw backend. The active desktop user needs permission
to access the mouse's hidraw nodes. A rule for the two known IDs is provided at
`packaging/linux/70-rapture-cobra.rules`.

If your account lacks access on Ubuntu or another systemd desktop using uaccess,
install the rule from the project directory.

```sh
sudo install -m 644 packaging/linux/70-rapture-cobra.rules /etc/udev/rules.d/70-rapture-cobra.rules
sudo udevadm control --reload-rules
```

Reconnect the mouse/receiver afterwards. The app does not install rules or
request administrator privileges automatically. Other session/device managers
may require a distribution-specific permission setup.

## Source layout

| Project | Responsibility |
| --- | --- |
| `Rapture.Core` | Lighting modes/settings, RGB and battery protocol, passive input listener, device/service contracts, serialized lighting sequence |
| `Rapture.Hid` | HidSharp discovery, matching configuration/monitor collections, feature writes and input reads |
| `Rapture.Desktop` | Avalonia UI and view model with toolkit-generated commands and observable state |
| `Rapture.Desktop/Themes` | Dark and light color tokens, brushes, sizes/spacing/radii tokens, icon geometries |
| `Rapture.Desktop/Styles` | Control themes and styles (buttons, segmented controls, swatches, cards, DPI stages, preview, focus) |
| `Rapture.Desktop/Controls`, `Converters`, `Services` | Preview pulse decorator, display converters, theme and language settings store |
| `Rapture.Desktop/Localization` | `Strings*.resx` texts (en, cs, sk), `ILocalizer` and `LocalizationService`, plural rules, `{loc:Tr}` XAML extension |
| `Rapture.Cli` | Read-only discovery and battery snapshot, offline preview, and explicit apply command |
| `Rapture.Tests` | Capture-based packet checks, battery decoding/lifecycle, collection matching and view-model tests |

Each C# class, interface, and record has its own file, including commands and
test doubles. Project conventions are recorded in `AGENTS.md`.

Each sidebar page is its own view in `Rapture.Desktop/Views` (`LightingPageView`,
`PerformancePageView`, `ProfilesPageView`) with its own view model in `ViewModels`
(`LightingPageViewModel`, `PerformancePageViewModel`, `ProfilesPageViewModel`).
`ServiceCollectionExtensions.AddRaptureDesktop` registers the window, the pages, their view
models and the services as singletons; each view receives its view model through its
constructor, and `MainWindow` receives the page views and places them in its page hosts.
`IDeviceSession` holds the state the pages share: the detected mice, `SelectedDevice`,
`SelectedProfile`, the active profile, battery state, `IsBusy`, `Status` and `HasError`.
`INavigationService` lets a page open another page. `MainWindowViewModel` owns the
title bar, navigation, theme and language, and coordinates the pages for Apply, Reset and
the unsaved-changes prompt.

The view models generate their state (`SelectedColor`, `SelectedLightingMode`,
`SelectedLightingDirection`, `Brightness`, `Speed`, DPI stages, polling rate, ...) using
`[ObservableProperty]`. Calculated display values stay read-only, with
`[NotifyPropertyChangedFor]` on their source properties. The device collection keeps its
stable get-only `ObservableCollection` reference. Service and lifetime fields are ordinary
private implementation state.

`[RelayCommand]` generates `RefreshCommand`, `ApplyAllCommand`, `ResetCommand`,
`ToggleThemeCommand` (main window), `ApplyCommand`, `ButtonRegionSelectedCommand`,
`ChoosePresetCommand` (lighting page), `ApplyPerformanceCommand`,
`SendAllPerformanceCommand` (performance page) and `ApplyProfileSwitchCommand` (profiles
page). The shared Apply button binds to `ApplyAllCommand`;
the individual send commands remain available as building blocks and for tests.
Async method names lose the `Async` suffix during command generation.
`[NotifyCanExecuteChangedFor]` keeps
command availability synchronized with selection and busy state. Custom command
classes and manual notification setters were removed.

## Validation completed

- The full solution builds on Windows with .NET 11.
- The desktop app has been tested successfully with the mouse on Ubuntu Linux.
- Automated tests cover the captured lighting and battery payloads,
  report sequencing, invalid battery data, timeout/cancellation/disconnect cleanup,
  matching monitor collections to the correct mouse, selection changes, listener
  restart, and toolkit-generated view-model state. Lighting tests additionally
  check all nine mode IDs, the eight brightness values and Wave's fixed value, inverted speed
  encoding, invalid settings, both direction encodings with preserved report sequencing, and
  mode/brightness/speed/direction selection through Apply. Profile tests check
  both report bytes for profiles 1–5, invalid profile rejection, separate session
  selections, command availability, and the profile snapshot during an update.
  Desktop tests cover change tracking per device and profile, Apply ordering and
  failure handling, internal force re-sends, Reset, that switching profile, mouse or
  theme sends nothing, HEX input, and theme persistence in `settings.json`.
- CLI preview prints the exact captured orange command bytes.
- Read-only CLI discovery on Windows finds `1d57:fa60`, version
  `0x1101`, maximum feature length 134, on `MI_02/Col04`.
- All source C# types were checked for one matching type per file.

Run the checks with:

```powershell
dotnet build src/Rapture.slnx
dotnet test src/Rapture.slnx
```

Manual checks still include live battery monitoring, physical color changes,
and whether settings persist after closing the app or reconnecting the mouse.
Do not treat passing encoder tests as hardware validation.

For a manual profile check, close the vendor app, set distinct Static colors for
profiles 1 and 2, and apply each separately. Switch the editor between all five
profiles and confirm their selections are retained without a device write until
Apply. Capture the reports to verify matching profile bytes, check which profile
the mouse activates, and repeat after closing the app and reconnecting the mouse
to establish device persistence. Check that the profile selector is disabled while
an update is being sent. App session selections reset when the app is reopened.

## Next features

Confirm the first color update, compare an optional replay capture with the
vendor sequence, and check persistence. Then validate FA61 traffic and collect
controlled captures for the newly implemented modes, Static brightness, and
animated speed endpoints.
A user confirmed that **Save to mouse** works on the Cobra. The
[macro protocol notes](protocol.md#macros) describe the offline checks.
For further validation, use a mouse with disposable settings because profiles
can share macro IDs. Check playback with the app closed, then repeat after
reconnecting and after a full power cycle without sending the macro again.
