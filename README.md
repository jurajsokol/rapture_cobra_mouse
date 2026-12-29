# Rapture Cobra Stealth

An independent, open-source desktop app for configuring the **Rapture Cobra Stealth** mouse on Windows and Linux.

![Lighting tab showing a cyan Breathing effect on the mouse, the color wheel, speed and brightness sliders, and Profile 1 selected](docs/cobra-lighting-preview.png)

*The screenshot uses simulated connection and battery data.*

## Features

| Tab | What you can do |
| --- | --- |
| **Performance** | Enable up to eight DPI stages, set each stage from 100 to 10,000 DPI, pick its scroll wheel color, and choose a polling rate from 125 to 1000 Hz. |
| **Lighting** | Preview eight RGB effects or turn lighting off. Use the color wheel, presets, or a hex code for Static and Breathing. Adjust brightness, speed, and direction where supported. |
| **Buttons** | Select one of seven buttons on the mouse diagram and assign an action for the selected profile. |
| **Macros** | Record key presses and mouse clicks, edit delays, import or export `.macro` files, and [save a macro to a mouse button](docs/application.md#save-a-macro-to-the-mouse). |

The top bar shows connection status and battery level. Open **Settings** to choose a light or dark theme and switch between English, Czech, and Slovak.

## Compatibility

The hardware target is the **Rapture Cobra Stealth, black** (Alza order code `RPTGM003d`). Configuration support depends on the USB connection the app detects.

| USB ID | Available controls |
| --- | --- |
| `1d57:fa60` | Lighting, DPI, polling rate, profile switching, button mapping, macro uploads, and battery monitoring |
| `1d57:fa61` | Device discovery and battery monitoring |

The desktop app has been tested successfully on **Ubuntu Linux**. Windows hardware checks have focused on FA60. Select that entry for full configuration.

Profiles 2–5 and settings persistence after reconnecting still need hardware validation. See the [hardware notes](docs/hardware.md) and [application guide](docs/application.md).

## Run from source

Install the **.NET 11 SDK** and run these commands from a terminal.

```sh
git clone https://github.com/jurajsokol/rapture_cobra_mouse.git
cd rapture_cobra_mouse
dotnet run --project src/Rapture.Desktop
```

On Linux, follow the [hidraw permissions setup](docs/application.md#linux-permissions) and reconnect the mouse or receiver.

## Edit a profile

1. Select the mouse in the top bar. Under the mouse preview, choose the profile number **1–5** you want to edit.
2. Open **Performance**, **Lighting**, or **Buttons** and make your changes. A dot beside the tab marks pending edits.
3. Click **Apply changes** to write the current tab’s settings to that profile. **Reset** discards pending edits on the current tab.

The editors start with sample or factory values and remember what you apply during the session. They don’t read back the mouse’s saved settings.

To **switch the active profile** on the mouse, click **Profile ›** beside the numbered buttons, select a profile, and confirm the switch. Clicking a number alone only selects which profile to edit.

## Save a macro to a button

Choose the target profile in **Buttons**. In **Macros**, record or import a macro and click **Save to library** to keep a local copy. Select the macro and a button, then click **Assign**. Review the repeat settings and all button assignments in **Buttons** before accepting the warning and clicking **Save to mouse**.

**Save to mouse** replaces the profile’s entire button table and can overwrite macros used by other profiles. A user confirmed that saving works on the Cobra. Persistence after a power cycle remains unverified.

## Other tools

- The [GNOME Shell extension](src/Rapture.GnomeExtension/README.md) shows the mouse battery in the top bar on GNOME Shell 46–51 and opens a popup with the reported DPI stage and profile switching on FA60.
- The [command-line tool](docs/application.md#cli) supports device discovery, battery readings, and lighting commands.

## Nightblade keyboard

This repository also includes an experimental lighting app for the **CZC Nightblade GK600** keyboard (USB ID `0c45:8006`, revision `0151`). Key remapping is still in development. See the [keyboard protocol notes](docs/nightblade-protocol.md).

```sh
dotnet run --project src/Nightblade
```

## Development

```sh
dotnet build src/Rapture.slnx
dotnet test src/Rapture.slnx
```

- [Project layout and development guide](docs/application.md#source-layout)
- [Cobra protocol notes](docs/protocol.md)
- [Reverse-engineering notes](docs/research.md)

## License

[GNU General Public License v3.0 only](LICENSE) (`GPL-3.0-only`).
