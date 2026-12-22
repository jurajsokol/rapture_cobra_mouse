# Rapture Cobra Battery

This GNOME Shell extension shows the Rapture Cobra Stealth mouse battery in the
top bar. It reads the same passive HID events as the desktop app. The indicator
appears after the first valid event and reports charge in 10% steps. Wake or
move the mouse if no percentage appears when you enable the extension.

## Install

From the repository root on GNOME Shell 46–50, run:

```sh
gnome-extensions pack --extra-source=battery.js --out-dir=/tmp src/Rapture.GnomeExtension
gnome-extensions install /tmp/rapture-cobra-battery@rapture-cobra.shell-extension.zip
```

Log out and back in so GNOME Shell discovers the extension, then run:

```sh
gnome-extensions enable rapture-cobra-battery@rapture-cobra
```

The desktop user needs read access to the mouse's `/dev/hidraw*` device.
See the repository's [Linux permissions setup](../../docs/application.md#linux-permissions).
