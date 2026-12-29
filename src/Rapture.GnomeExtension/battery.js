import Gio from 'gi://Gio';
import GioUnix from 'gi://GioUnix';
import GLib from 'gi://GLib';

const priority = GLib.PRIORITY_DEFAULT;
const cobraUsbId = /^HID_ID=0003:00001D57:0000(FA6[01])$/m;
// Usage page 0x0a, usage 0, application collection, report ID 3.
const monitorCollection = [0x05, 0x0a, 0x09, 0x00, 0xa1, 0x01, 0x85, 0x03];

function gioAsync(object, method, ...args) {
    return new Promise((resolve, reject) => {
        object[`${method}_async`](...args, (source, result) => {
            try {
                resolve(source[`${method}_finish`](result));
            } catch (error) {
                reject(error);
            }
        });
    });
}

export function decodeBatteryPercentage(report) {
    if (report.length !== 5 || report[0] !== 0x03 || report[1] !== 0x00)
        return null;

    let level;
    if (report[2] === 0x40)
        level = report[4];
    else if (report[2] === 0x60 && report[4] === 0)
        level = report[3];
    else
        return null;

    return level >= 1 && level <= 10 ? level * 10 : null;
}

export function decodeMouseStatus(report) {
    const percentage = decodeBatteryPercentage(report);
    if (percentage !== null) {
        return {percentage};
    }

    if (report.length !== 5 || report[0] !== 0x03 || report[1] !== 0 || report[4] !== 0) {
        return null;
    }

    const value = report[3];
    if (report[2] === 0x80 && value >= 1 && value <= 5) {
        return {profile: value};
    }
    // The device reports the stage index. The vendor UI looks up its DPI locally.
    if (report[2] === 0x10 && value >= 1 && value <= 8) {
        return {dpiStage: value};
    }
    return null;
}

async function openMouseDevice(cancellable) {
    const hidraw = Gio.File.new_for_path('/sys/class/hidraw');
    let entries;
    try {
        entries = await gioAsync(hidraw, 'enumerate_children', 'standard::name',
            Gio.FileQueryInfoFlags.NONE, priority, cancellable);

        while (!cancellable.is_cancelled()) {
            const batch = await gioAsync(entries, 'next_files', 16, priority, cancellable);
            if (batch.length === 0)
                break;

            for (const entry of batch) {
                const name = entry.get_name();
                if (!/^hidraw\d+$/.test(name))
                    continue;

                try {
                    const entryFile = hidraw.get_child(name);
                    const link = await gioAsync(entryFile, 'query_info', 'standard::symlink-target',
                        Gio.FileQueryInfoFlags.NOFOLLOW_SYMLINKS, priority, cancellable);
                    const path = GLib.canonicalize_filename(link.get_symlink_target(), hidraw.get_path());
                    const device = Gio.File.new_for_path(path).get_child('device');
                    const [, uevent] = await gioAsync(device.get_child('uevent'),
                        'load_contents', cancellable);
                    const match = cobraUsbId.exec(new TextDecoder().decode(uevent));
                    if (!match)
                        continue;

                    const [, descriptor] = await gioAsync(device.get_child('report_descriptor'),
                        'load_contents', cancellable);
                    const hasMonitor = descriptor.some((byte, offset) =>
                        byte === monitorCollection[0] &&
                        monitorCollection.every((value, index) => descriptor[offset + index] === value));
                    if (hasMonitor) {
                        const node = Gio.File.new_for_path(`/dev/${name}`);
                        const stream = await gioAsync(node, 'read', priority, cancellable);
                        return {stream, path, supportsProfileSwitch: match[1] === 'FA60'};
                    }
                } catch (error) {
                    if (!error.matches(Gio.io_error_quark(), Gio.IOErrorEnum.NOT_FOUND) &&
                        !error.matches(Gio.io_error_quark(), Gio.IOErrorEnum.PERMISSION_DENIED))
                        throw error;
                }
            }
        }
    } finally {
        if (entries)
            entries.close(null);
    }

    return null;
}

export async function watchMouse(cancellable, onConnect, onStatus) {
    const device = await openMouseDevice(cancellable);
    if (!device) {
        return;
    }

    const {stream, path, supportsProfileSwitch} = device;
    try {
        if (cancellable.is_cancelled()) {
            return;
        }
        onConnect({path, supportsProfileSwitch});
        // The file stream owns the fd. Use a pollable stream for cancellable reads.
        const reports = new GioUnix.InputStream({fd: stream.get_fd(), close_fd: false});
        while (!cancellable.is_cancelled()) {
            const bytes = await gioAsync(reports, 'read_bytes', 64, priority, cancellable);
            if (bytes.get_size() === 0)
                break;

            const status = decodeMouseStatus(bytes.get_data());
            if (status && !cancellable.is_cancelled()) {
                onStatus(status);
            }
        }
    } finally {
        stream.close(null);
    }
}
