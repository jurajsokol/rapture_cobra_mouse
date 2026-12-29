"""Inspect Windows HID metadata using OS APIs; never read or write device reports.

Run with Python 3 on Windows. Output is local machine evidence, ignored by Git.
Report IDs are probed by initializing in-memory buffers with the Windows HID
parser, not by sending reports. An empty result does not establish that report
IDs are absent. No vendor DLLs are loaded.
"""

import argparse
import ctypes as c
from ctypes import wintypes as w
from datetime import datetime, timezone
import json
from pathlib import Path
import sys


class GUID(c.Structure):
    _fields_ = [('Data1', w.DWORD), ('Data2', w.WORD), ('Data3', w.WORD),
                ('Data4', c.c_ubyte * 8)]


class InterfaceData(c.Structure):
    _fields_ = [('cbSize', w.DWORD), ('InterfaceClassGuid', GUID),
                ('Flags', w.DWORD), ('Reserved', c.c_size_t)]


class Attributes(c.Structure):
    _fields_ = [('Size', w.ULONG), ('VendorID', w.USHORT),
                ('ProductID', w.USHORT), ('VersionNumber', w.USHORT)]


class Caps(c.Structure):
    _fields_ = [(name, w.USHORT) for name in (
        'Usage', 'UsagePage', 'InputReportByteLength', 'OutputReportByteLength',
        'FeatureReportByteLength')]
    _fields_ += [('Reserved', w.USHORT * 17)]
    _fields_ += [(name, w.USHORT) for name in (
        'NumberLinkCollectionNodes', 'NumberInputButtonCaps', 'NumberInputValueCaps',
        'NumberInputDataIndices', 'NumberOutputButtonCaps', 'NumberOutputValueCaps',
        'NumberOutputDataIndices', 'NumberFeatureButtonCaps', 'NumberFeatureValueCaps',
        'NumberFeatureDataIndices')]


def inspect():
    hid = c.WinDLL('hid.dll', use_last_error=True)
    setup = c.WinDLL('setupapi.dll', use_last_error=True)
    kernel = c.WinDLL('kernel32.dll', use_last_error=True)

    def bind(library, name, result, *arguments):
        function = getattr(library, name)
        function.restype, function.argtypes = result, arguments
        return function

    get_guid = bind(hid, 'HidD_GetHidGuid', None, c.POINTER(GUID))
    get_set = bind(setup, 'SetupDiGetClassDevsW', w.HANDLE,
                   c.POINTER(GUID), w.LPCWSTR, w.HWND, w.DWORD)
    enum = bind(setup, 'SetupDiEnumDeviceInterfaces', w.BOOL, w.HANDLE,
                c.c_void_p, c.POINTER(GUID), w.DWORD, c.POINTER(InterfaceData))
    detail = bind(setup, 'SetupDiGetDeviceInterfaceDetailW', w.BOOL, w.HANDLE,
                  c.POINTER(InterfaceData), c.c_void_p, w.DWORD,
                  c.POINTER(w.DWORD), c.c_void_p)
    destroy = bind(setup, 'SetupDiDestroyDeviceInfoList', w.BOOL, w.HANDLE)
    open_device = bind(kernel, 'CreateFileW', w.HANDLE, w.LPCWSTR,
                       w.DWORD, w.DWORD, c.c_void_p, w.DWORD, w.DWORD, w.HANDLE)
    close = bind(kernel, 'CloseHandle', w.BOOL, w.HANDLE)
    attributes = bind(hid, 'HidD_GetAttributes', c.c_ubyte, w.HANDLE,
                      c.POINTER(Attributes))
    get_preparsed = bind(hid, 'HidD_GetPreparsedData', c.c_ubyte,
                         w.HANDLE, c.POINTER(c.c_void_p))
    free_preparsed = bind(hid, 'HidD_FreePreparsedData', c.c_ubyte, c.c_void_p)
    get_caps = bind(hid, 'HidP_GetCaps', c.c_long, c.c_void_p, c.POINTER(Caps))
    initialize = bind(hid, 'HidP_InitializeReportForID', c.c_long, c.c_int,
                      c.c_ubyte, c.c_void_p, c.c_void_p, w.ULONG)

    guid = GUID()
    get_guid(c.byref(guid))
    devices = get_set(c.byref(guid), None, None, 0x12)  # PRESENT | DEVICEINTERFACE
    invalid_handle = c.c_void_p(-1).value
    if devices == invalid_handle:
        raise c.WinError(c.get_last_error())
    rows = []
    try:
        index = 0
        while True:
            interface = InterfaceData()
            interface.cbSize = c.sizeof(interface)
            if not enum(devices, None, c.byref(guid), index, c.byref(interface)):
                error = c.get_last_error()
                if error == 259:  # ERROR_NO_MORE_ITEMS
                    break
                raise c.WinError(error)
            index += 1
            needed = w.DWORD()
            if detail(devices, c.byref(interface), None, 0, c.byref(needed), None):
                raise RuntimeError('Unexpected success sizing interface detail')
            if c.get_last_error() != 122:  # ERROR_INSUFFICIENT_BUFFER
                raise c.WinError(c.get_last_error())
            buffer = c.create_string_buffer(needed.value)
            c.cast(buffer, c.POINTER(w.DWORD))[0] = 8 if c.sizeof(c.c_void_p) == 8 else 6
            if not detail(devices, c.byref(interface), buffer, needed.value,
                          c.byref(needed), None):
                raise c.WinError(c.get_last_error())
            path = c.wstring_at(c.addressof(buffer) + 4)
            if not any(f'vid_1d57&pid_{pid}' in path.lower() for pid in ('fa60', 'fa61')):
                continue
            row = {'path': path}
            rows.append(row)
            # Zero desired access is sufficient for collection metadata.
            handle = open_device(path, 0, 3, None, 3, 0, None)
            if handle == invalid_handle:
                row['error'] = str(c.WinError(c.get_last_error()))
                continue
            try:
                attrs = Attributes()
                attrs.Size = c.sizeof(attrs)
                if not attributes(handle, c.byref(attrs)):
                    raise c.WinError(c.get_last_error())
                row.update(vid=f'{attrs.VendorID:04x}', pid=f'{attrs.ProductID:04x}',
                           version=f'{attrs.VersionNumber:04x}')
                preparsed = c.c_void_p()
                if not get_preparsed(handle, c.byref(preparsed)):
                    raise c.WinError(c.get_last_error())
                try:
                    caps = Caps()
                    status = get_caps(preparsed, c.byref(caps))
                    if status != 0x110000:  # HIDP_STATUS_SUCCESS
                        raise RuntimeError(f'HidP_GetCaps status: {status & 0xffffffff:08x}')
                    row.update(usage_page=f'{caps.UsagePage:04x}', usage=f'{caps.Usage:04x}',
                               reports={})
                    for report_type, label in enumerate(('input', 'output', 'feature')):
                        length = getattr(caps, label.capitalize() + 'ReportByteLength')
                        ids = []
                        if length:
                            report_buffer = c.create_string_buffer(length)
                            for report_id in range(256):
                                status = initialize(report_type, report_id, preparsed,
                                                    report_buffer, length)
                                if status == 0x110000:
                                    ids.append(report_id)
                                elif status & 0xffffffff != 0xc0110010:
                                    raise RuntimeError(
                                        f'HID parser status: {status & 0xffffffff:08x}')
                        row['reports'][label] = {'max_bytes': length,
                                                  'initializable_ids': ids}
                finally:
                    free_preparsed(preparsed)
            except OSError as error:
                row['error'] = str(error)
            finally:
                close(handle)
    finally:
        destroy(devices)
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, default=Path(__file__).resolve().parents[2] /
                        'local-analysis/hardware/hid-interfaces.json')
    args = parser.parse_args()
    if sys.platform != 'win32':
        parser.error('This metadata inspector requires Windows.')
    rows = inspect()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps({
        'observed_at_utc': datetime.now(timezone.utc).isoformat(),
        'method': 'Windows HID collection metadata; no device reports read or written',
        'report_id_probe_note': 'initializable_ids is a parser probe, not a complete '
                                'descriptor inventory; empty means no IDs resolved by this method',
        'interfaces': rows,
    }, indent=2) + '\n', encoding='utf-8')
    for row in rows:
        if 'error' in row:
            print('Unavailable collection:', row['error'])
            continue
        reports = row['reports']
        print(f"{row['vid']}:{row['pid']} rev={row['version']} "
              f"page={row['usage_page']} usage={row['usage']} "
              f"feature={reports['feature']} input={reports['input']}")
    print(f'Saved {len(rows)} matching HID interfaces to {args.output}')
    return 0 if rows and not any('error' in row for row in rows) else 1


if __name__ == '__main__':
    raise SystemExit(main())
