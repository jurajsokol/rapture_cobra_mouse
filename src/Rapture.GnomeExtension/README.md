# Rapture Cobra Battery

This extension shows a mouse icon and the Rapture Cobra Stealth battery
percentage in the GNOME top bar. It reads battery reports directly from the
mouse, so you can leave the desktop app closed.

## Install

The extension supports GNOME Shell 46–50. From the repository root, run

```sh
gnome-extensions pack --extra-source=battery.js --out-dir=/tmp src/Rapture.GnomeExtension
gnome-extensions install /tmp/rapture-cobra-battery@rapture-cobra.shell-extension.zip
```

If the extension doesn't appear in `gnome-extensions list`, log out and back
in. Then enable it with

```sh
gnome-extensions enable rapture-cobra-battery@rapture-cobra
```

## If the indicator is missing

The indicator appears after the first battery report and shows charge in 10%
steps. Try waking or moving the mouse. If you reconnect the mouse or receiver,
the extension checks for it every five seconds and resumes monitoring automatically.

On Ubuntu and other Linux distributions, your account needs read access to
the mouse's `/dev/hidraw*` device. If you already have access, no extra setup
is needed. Otherwise, follow the [Linux permissions setup](../../docs/application.md#linux-permissions)
and reconnect the mouse or receiver.
