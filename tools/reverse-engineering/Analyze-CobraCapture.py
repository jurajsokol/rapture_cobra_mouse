"""Extract Cobra feature-report evidence from an existing capture; no device I/O."""

import argparse
import csv
import hashlib
import io
import json
from pathlib import Path
import shutil
import subprocess


FIELDS = [
    'frame.number', 'frame.time_relative', 'usb.bus_id', 'usb.device_address',
    'usb.transfer_type', 'usb.endpoint_address', 'usb.usbd_status', 'usb.function',
    'usb.control_stage', 'usb.bmRequestType', 'usbhid.setup.bRequest',
    'usbhid.setup.wValue', 'usbhid.setup.ReportID', 'usbhid.setup.ReportType',
    'usbhid.setup.wIndex', 'usbhid.setup.wLength', 'usb.request_in', 'usbhid.data',
]


def number(value):
    return int(value, 0) if value else None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('capture', type=Path)
    parser.add_argument('--tshark', default=shutil.which('tshark') or
                        r'C:\Program Files\Wireshark\tshark.exe')
    parser.add_argument('--output', type=Path)
    parser.add_argument('--note', default='')
    args = parser.parse_args()
    source = args.capture.resolve(strict=True)
    output = args.output or (Path(__file__).resolve().parents[2] /
                             'local-analysis/captures' / source.stem)
    output.mkdir(parents=True, exist_ok=True)
    source_sha = hashlib.sha256(source.read_bytes()).hexdigest()
    saved_capture = output / 'source.pcapng'
    if saved_capture.exists():
        if hashlib.sha256(saved_capture.read_bytes()).hexdigest() != source_sha:
            raise SystemExit('Output contains a different source capture; choose --output.')
    elif source != saved_capture.resolve():
        shutil.copy2(source, saved_capture)

    def run(*arguments):
        result = subprocess.run([args.tshark, '-n', '-r', str(source), *arguments],
                                check=True, capture_output=True, encoding='utf-8',
                                errors='replace')
        return result.stdout

    def fields(display_filter, names):
        arguments = ['-Y', display_filter, '-T', 'fields', '-E', 'header=y',
                     '-E', 'occurrence=f']
        for name in names:
            arguments += ['-e', name]
        return run(*arguments)

    descriptor_rows = csv.DictReader(io.StringIO(fields(
        'usb.idVendor == 0x1d57 && (usb.idProduct == 0xfa60 || usb.idProduct == 0xfa61)',
        ['frame.number', 'usb.bus_id', 'usb.device_address', 'usb.idVendor',
         'usb.idProduct', 'usb.bcdDevice'])), delimiter='\t')
    devices = {}
    for row in descriptor_rows:
        key = number(row['usb.bus_id']), number(row['usb.device_address'])
        devices[key] = {
            'bus': key[0], 'address': key[1], 'vid': number(row['usb.idVendor']),
            'pid': number(row['usb.idProduct']), 'version': number(row['usb.bcdDevice']),
            'descriptor_frame': number(row['frame.number']),
        }
    if not devices:
        raise SystemExit('No Cobra device descriptor found; device address cannot be verified.')
    target_filter = ' || '.join(
        f'(usb.bus_id == {bus} && usb.device_address == {address})'
        for bus, address in sorted(devices))
    control_filter = f'({target_filter}) && usb.transfer_type == 2'
    table = fields(control_filter, FIELDS)
    (output / 'control-transfers.tsv').write_text(table, encoding='utf-8')
    rows = list(csv.DictReader(io.StringIO(table), delimiter='\t'))
    completions = {
        number(row['usb.request_in']): row for row in rows
        if number(row['usb.control_stage']) == 3 and row['usb.request_in']
    }
    events = []
    for row in rows:
        if number(row['usbhid.setup.bRequest']) != 9:
            continue
        if number(row['usbhid.setup.ReportType']) != 3:
            continue
        payload = bytes.fromhex(row['usbhid.data'].replace(':', ''))
        length = number(row['usbhid.setup.wLength'])
        report_id = number(row['usbhid.setup.ReportID'])
        if not payload or len(payload) != length or payload[0] != report_id:
            raise SystemExit('Unexpected report ID or payload length; inspect raw capture.')
        frame = number(row['frame.number'])
        completion = completions.get(frame)
        event = {
            'frame': frame, 'relative_seconds': float(row['frame.time_relative']),
            'bus': number(row['usb.bus_id']),
            'address': number(row['usb.device_address']),
            'bmRequestType': number(row['usb.bmRequestType']), 'bRequest': 9,
            'report_type': 3, 'report_id': report_id,
            'interface': number(row['usbhid.setup.wIndex']), 'length': length,
            'payload_hex': payload.hex(),
            'completion_frame': number(completion['frame.number']) if completion else None,
            'completion_status': number(completion['usb.usbd_status']) if completion else None,
        }
        if completion:
            event['completion_ms'] = round(
                (float(completion['frame.time_relative']) - event['relative_seconds']) * 1000, 6)
        if report_id == 5 and length == 13:
            event['lighting'] = {'profile': payload[2], 'mode_index': payload[3],
                                 'rgb': list(payload[6:9]),
                                 'hex_color': '#' + payload[6:9].hex().upper()}
        events.append(event)
    total_frames = len(run('-T', 'fields', '-e', 'frame.number').splitlines())
    target_frames = len(run('-Y', target_filter, '-T', 'fields', '-e', 'frame.number').splitlines())
    summary = {
        'source_name': source.name, 'source_sha256': source_sha,
        'source_bytes': source.stat().st_size, 'owner_note': args.note,
        'total_frames': total_frames, 'target_frames': target_frames,
        'target_control_frames': len(rows), 'devices': list(devices.values()),
        'feature_report_events': events,
    }
    (output / 'summary.json').write_text(json.dumps(summary, indent=2) + '\n', encoding='utf-8')
    run('-Y', control_filter, '-w', str(output / 'configuration-only.pcapng'))
    print(f'Saved evidence to {output}')
    print(f'{len(events)} feature reports, {len(rows)} target control frames, '
          f'{target_frames}/{total_frames} target frames')
    for event in events:
        print(f"frame {event['frame']}: report {event['report_id']:02x}, "
              f"{event['length']} bytes, completion={event['completion_status']}, "
              f"{event['payload_hex']}")


if __name__ == '__main__':
    main()
