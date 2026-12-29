import Atk from 'gi://Atk';
import Clutter from 'gi://Clutter';
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import GObject from 'gi://GObject';
import St from 'gi://St';

import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import * as PanelMenu from 'resource:///org/gnome/shell/ui/panelMenu.js';
import * as PopupMenu from 'resource:///org/gnome/shell/ui/popupMenu.js';

import {watchMouse} from './battery.js';

const ProfileMenuItem = GObject.registerClass({
    GTypeName: 'RaptureCobraProfileMenuItem',
    Signals: {'profile-selected': {}},
}, class ProfileMenuItem extends PopupMenu.PopupMenuItem {
    _init(profile) {
        super._init(`Profile ${profile}`);
        this.accessible_role = Atk.Role.CHECK_MENU_ITEM;
        this.label.x_expand = true;
        this._check = new St.Icon({
            icon_name: 'object-select-symbolic',
            style_class: 'popup-menu-icon',
            visible: false,
        });
        this.add_child(this._check);
    }

    activate() {
        // The standard activate signal closes the popup. Keep keyboard and mouse activation.
        this.emit('profile-selected');
    }

    setChecked(checked) {
        this._check.visible = checked;
        if (checked) {
            this.add_style_class_name('rapture-profile-selected');
            this.add_accessible_state(Atk.StateType.CHECKED);
        } else {
            this.remove_style_class_name('rapture-profile-selected');
            this.remove_accessible_state(Atk.StateType.CHECKED);
        }
    }
});

export default class RaptureCobraBatteryExtension extends Extension {
    enable() {
        const indicator = new PanelMenu.Button(0.0, 'Rapture Cobra');
        const content = new St.BoxLayout({style_class: 'panel-status-indicators-box'});
        const icon = new St.Icon({
            icon_name: 'input-mouse-symbolic',
            style_class: 'system-status-icon',
            y_align: Clutter.ActorAlign.CENTER,
        });
        const label = new St.Label({y_align: Clutter.ActorAlign.CENTER});
        label.hide();
        content.add_child(icon);
        content.add_child(label);
        indicator.add_child(content);
        Main.panel.addToStatusArea(this.uuid, indicator);
        indicator.hide();

        const cancellable = new Gio.Cancellable();
        this._indicator = indicator;
        this._cancellable = cancellable;
        this._panelBattery = label;
        this._dotnet = GLib.find_program_in_path('dotnet');
        this._helper = this.dir.get_child('rapture-cli').get_child('Rapture.Cli.dll');
        this._createMenu(indicator.menu);

        let monitoring = false;
        const startMonitor = () => {
            if (monitoring) {
                return;
            }

            monitoring = true;
            watchMouse(cancellable, device => this._connectMouse(device),
                status => this._updateMouseStatus(status)).catch(error => {
                // Linux hidraw returns EIO or ENODEV when an open device vanishes.
                if (!cancellable.is_cancelled() &&
                    !error.matches?.(Gio.io_error_quark(), Gio.IOErrorEnum.FAILED) &&
                    !error.matches?.(Gio.io_error_quark(), Gio.IOErrorEnum.NOT_FOUND)) {
                    console.error(error);
                }
            }).finally(() => {
                monitoring = false;
                if (!cancellable.is_cancelled()) {
                    this._device = null;
                    indicator.menu.close();
                    indicator.hide();
                }
            });
        };

        startMonitor();
        this._retryId = GLib.timeout_add_seconds(GLib.PRIORITY_DEFAULT, 5, () => {
            startMonitor();
            return GLib.SOURCE_CONTINUE;
        });
    }

    _createMenu(menu) {
        const heading = new PopupMenu.PopupBaseMenuItem({reactive: false, can_focus: false});
        heading.add_style_class_name('rapture-heading');
        heading.add_child(new St.Label({
            text: 'Rapture Cobra',
            style_class: 'rapture-title',
            x_expand: true,
            y_align: Clutter.ActorAlign.START,
        }));
        const readings = new St.BoxLayout({x_align: Clutter.ActorAlign.END});
        // St.BoxLayout used the vertical property before Clutter.Orientable.
        if ('orientation' in readings) {
            readings.orientation = Clutter.Orientation.VERTICAL;
        } else {
            readings.vertical = true;
        }
        const battery = new St.BoxLayout({style_class: 'rapture-battery', x_align: Clutter.ActorAlign.END});
        this._batteryIcon = new St.Icon({style_class: 'popup-menu-icon'});
        this._menuBattery = new St.Label();
        battery.add_child(this._batteryIcon);
        battery.add_child(this._menuBattery);
        readings.add_child(battery);
        this._dpi = new St.Label({style_class: 'rapture-secondary', x_align: Clutter.ActorAlign.END});
        readings.add_child(this._dpi);
        heading.add_child(readings);
        menu.addMenuItem(heading);
        menu.addMenuItem(new PopupMenu.PopupSeparatorMenuItem());

        this._profiles = [];
        for (let profile = 1; profile <= 5; profile++) {
            const item = new ProfileMenuItem(profile);
            item.connect('profile-selected', () => this._switchProfile(profile));
            menu.addMenuItem(item);
            this._profiles.push(item);
        }

        const status = new PopupMenu.PopupMenuItem('', {reactive: false, can_focus: false});
        status.label.add_style_class_name('rapture-secondary');
        menu.addMenuItem(status);
        this._status = status;
    }

    _connectMouse(device) {
        this._device = device;
        this._activeProfile = null;
        this._profileRevision = 0;
        this._pendingProfile = null;
        this._awaitingProfile = null;
        this._profileError = '';
        this._helperAvailable = Boolean(this._dotnet && this._helper.query_exists(null));
        this._panelBattery.hide();
        this._indicator.accessible_name = 'Rapture Cobra';
        this._batteryIcon.icon_name = 'battery-missing-symbolic';
        this._menuBattery.text = '—%';
        this._dpi.text = 'DPI unavailable';
        this._renderProfiles();
        this._indicator.show();
    }

    _updateMouseStatus({percentage, profile, dpiStage}) {
        if (percentage !== undefined) {
            this._panelBattery.text = this._menuBattery.text = `${percentage}%`;
            this._panelBattery.show();
            this._indicator.accessible_name = `Rapture Cobra battery ${percentage}%`;
            this._batteryIcon.icon_name = `battery-level-${percentage}-symbolic`;
        }
        if (profile !== undefined) {
            if (this._activeProfile !== profile) {
                this._dpi.text = 'DPI unavailable';
            }
            this._activeProfile = profile;
            this._profileRevision++;
            this._awaitingProfile = null;
            this._profileError = '';
            this._renderProfiles();
        }
        if (dpiStage !== undefined) {
            this._dpi.text = `DPI stage ${dpiStage}`;
        }
    }

    _renderProfiles() {
        const canSwitch = this._device.supportsProfileSwitch && this._helperAvailable;
        this._profiles.forEach((item, index) => {
            item.setChecked(index + 1 === this._activeProfile);
            item.setSensitive(canSwitch);
        });
        let message = this._profileError;
        if (!this._device.supportsProfileSwitch) {
            message = 'Profile switching requires FA60';
        } else if (!this._helperAvailable) {
            message = 'Profile switching helper unavailable';
        } else if (this._pendingProfile !== null) {
            message = `Switching to Profile ${this._pendingProfile}…`;
        } else if (this._awaitingProfile !== null) {
            message = `Profile ${this._awaitingProfile} · awaiting confirmation`;
        } else if (!message && this._activeProfile === null) {
            message = 'Active profile unknown';
        }
        this._status.label.text = message;
        this._status.visible = Boolean(message);
    }

    async _switchProfile(profile) {
        const device = this._device;
        if (!device?.supportsProfileSwitch || !this._helperAvailable ||
            this._pendingProfile !== null || profile === this._activeProfile) {
            return;
        }

        const cancellable = this._cancellable;
        const revision = this._profileRevision;
        this._pendingProfile = profile;
        this._awaitingProfile = null;
        this._profileError = '';
        this._renderProfiles();

        try {
            const helper = Gio.Subprocess.new([
                this._dotnet, this._helper.get_path(), 'switch-profile', String(profile), device.path,
            ], Gio.SubprocessFlags.STDERR_PIPE | Gio.SubprocessFlags.STDOUT_SILENCE);
            const stderr = await new Promise((resolve, reject) => {
                helper.communicate_utf8_async(null, cancellable, (process, result) => {
                    try {
                        resolve(process.communicate_utf8_finish(result)[2]);
                    } catch (error) {
                        reject(error);
                    }
                });
            });
            if (!helper.get_successful()) {
                throw new Error(stderr?.trim() || 'Profile switch failed');
            }
            if (!cancellable.is_cancelled() && this._device === device && this._profileRevision === revision) {
                this._activeProfile = null;
                this._awaitingProfile = profile;
                this._dpi.text = 'DPI unavailable';
            }
        } catch (error) {
            if (!cancellable.is_cancelled() && this._device === device) {
                this._profileError = `Could not switch to Profile ${profile}`;
                console.error(error);
            }
        } finally {
            if (!cancellable.is_cancelled() && this._device === device) {
                this._pendingProfile = null;
                this._renderProfiles();
            }
        }
    }

    disable() {
        GLib.Source.remove(this._retryId);
        this._cancellable.cancel();
        this._indicator.destroy();
        this._retryId = 0;
        this._cancellable = null;
        this._indicator = null;
        this._device = null;
        this._panelBattery = null;
        this._batteryIcon = null;
        this._menuBattery = null;
        this._dpi = null;
        this._profiles = null;
        this._status = null;
        this._helper = null;
    }
}
