import Clutter from 'gi://Clutter';
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import St from 'gi://St';

import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import * as PanelMenu from 'resource:///org/gnome/shell/ui/panelMenu.js';

import {watchBattery} from './battery.js';

export default class RaptureCobraBatteryExtension extends Extension {
    enable() {
        const indicator = new PanelMenu.Button(0.0, 'Mouse battery', true);
        const content = new St.BoxLayout({style_class: 'panel-status-indicators-box'});
        const icon = new St.Icon({
            icon_name: 'input-mouse-symbolic',
            style_class: 'system-status-icon',
            y_align: Clutter.ActorAlign.CENTER,
        });
        const label = new St.Label({y_align: Clutter.ActorAlign.CENTER});
        content.add_child(icon);
        content.add_child(label);
        indicator.add_child(content);
        Main.panel.addToStatusArea(this.uuid, indicator);
        indicator.hide();

        const cancellable = new Gio.Cancellable();
        this._indicator = indicator;
        this._cancellable = cancellable;

        let monitoring = false;
        const startMonitor = () => {
            if (monitoring)
                return;

            monitoring = true;
            watchBattery(cancellable, percentage => {
                label.text = `${percentage}%`;
                indicator.accessible_name = `Mouse battery ${label.text}`;
                indicator.show();
            }).catch(error => {
                // Linux hidraw returns EIO or ENODEV when an open device vanishes.
                if (!cancellable.is_cancelled() &&
                    !error.matches?.(Gio.io_error_quark(), Gio.IOErrorEnum.FAILED) &&
                    !error.matches?.(Gio.io_error_quark(), Gio.IOErrorEnum.NOT_FOUND))
                    console.error(error);
            }).finally(() => {
                monitoring = false;
                if (!cancellable.is_cancelled())
                    indicator.hide();
            });
        };

        startMonitor();
        this._retryId = GLib.timeout_add_seconds(GLib.PRIORITY_DEFAULT, 5, () => {
            startMonitor();
            return GLib.SOURCE_CONTINUE;
        });
    }

    disable() {
        GLib.Source.remove(this._retryId);
        this._cancellable.cancel();
        this._indicator.destroy();
        this._retryId = 0;
        this._cancellable = null;
        this._indicator = null;
    }
}
