# Rapture Cobra Battery

This extension shows the Rapture Cobra Stealth battery percentage in the GNOME
top bar. Click the mouse icon to open the popup. Click a profile to switch to it
on FA60. The popup stays open and checks the active profile when the mouse
reports it. FA61 can still show the battery and device notifications.

Below the battery, the popup shows the current DPI stage after the mouse reports
a stage change. The mouse notification contains a stage number. A readback of
the numeric DPI assigned to that stage is unavailable.

## Install

The extension supports GNOME Shell 46–51. The bundled profile-switching helper
uses the .NET 11 runtime and the same HID code as the desktop app. The desktop
app can stay closed. From the repository root, use the .NET 11 SDK to build the
helper and package it with the extension.

```sh
stage=$(mktemp -d)
cp src/Rapture.GnomeExtension/{extension.js,battery.js,metadata.json,stylesheet.css} "$stage"
dotnet publish src/Rapture.Cli -c Release -p:UseAppHost=false -o "$stage/rapture-cli"
gnome-extensions pack --extra-source=battery.js --extra-source=rapture-cli --out-dir="$stage" "$stage"
gnome-extensions install --force "$stage/rapture-cobra-battery@rapture-cobra.shell-extension.zip"
```

If the extension doesn't appear in `gnome-extensions list`, log out and back
in. Then enable it with

```sh
gnome-extensions enable rapture-cobra-battery@rapture-cobra
```

## If the indicator is missing

The indicator appears when the extension can open the mouse's status interface.
Charge appears in 10% steps after the first battery report. Try waking or moving
the mouse. If you reconnect the mouse or receiver, the extension checks for it
every five seconds and resumes monitoring automatically.

On Ubuntu and other Linux distributions, your account needs read access to the
mouse's `/dev/hidraw*` device for monitoring and write access for profile
switching. Follow the [Linux permissions setup](../../docs/application.md#linux-permissions)
if needed, then reconnect the mouse or receiver.
