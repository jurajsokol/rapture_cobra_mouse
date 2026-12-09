# Rapture Cobra Stealth

An independent, open-source desktop app for the **Rapture Cobra Stealth** mouse.
Customize RGB lighting, tune DPI and polling rate, remap buttons, and switch between five onboard profiles.

![Rapture Cobra Stealth app showing the Lighting page with a live mouse preview and amber RGB controls](docs/cobra-lighting-preview.png)

## Features

| Feature | What you can do |
| --- | --- |
| **RGB lighting** | Preview nine lighting modes and adjust color, brightness, speed, and direction where supported. |
| **Performance** | Configure up to eight DPI stages, set their wheel colors, and choose a polling rate from 125 to 1000 Hz. |
| **Profiles and buttons** | Switch between five onboard profiles and remap seven buttons per profile. |
| **Battery and interface** | Monitor the mouse battery and choose light or dark mode in English, Czech, or Slovak. |

## Compatibility

The hardware target is the **Rapture Cobra Stealth, black** (Alza order code `RPTGM003d`). Configuration support depends on the USB connection the app detects.

| USB ID | Available controls |
| --- | --- |
| `1d57:fa60` | Lighting, DPI, polling rate, profile switching, button mapping, and battery monitoring |
| `1d57:fa61` | Device discovery and battery monitoring |

Windows hardware checks have focused on the FA60 connection. Linux device access, profiles 2–5, and settings persistence after reconnecting still need hardware validation. See the [hardware notes](docs/hardware.md) and [application guide](docs/application.md).

## Run from source

Install the **.NET 11 SDK** and run these commands from a terminal.

```sh
git clone https://github.com/jurajsokol/rapture_cobra_mouse.git
cd rapture_cobra_mouse
dotnet run --project src/Rapture.Desktop
```

Connect the mouse, select it in the top bar, and choose the profile you want to edit. Click **Apply** to send your pending edits to that profile. The editors start with sample or factory values and remember the changes you apply during the session.

On Linux, follow the [hidraw permissions setup](docs/application.md#linux-permissions) so the app can access the mouse. For command-line discovery, battery readings, and lighting commands, see the [CLI guide](docs/application.md#cli).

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
