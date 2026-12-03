# First vendor color-change capture

This controlled capture contains mouse movement and color changes. The physical
cable/receiver connection was not established. The analysis reads an existing
recording and sends no device commands. Host metadata and absolute capture
timestamps are omitted from this public report.

## Evidence

- Source: `mouse.pcapng`, 176,340 bytes, 2,744 frames, 14.705028 seconds.
- SHA-256: `ef887abce6dfc611fb5fb6de68e4f01760337c3cf0dc387b67199e5ff38cc35b`.
- Frame 2 identifies the target as `1d57:fa60`, device version `0x1101`.
- That device accounts for 2,732 frames: 2,718 interrupt-transfer records and
  14 control-transfer records. Frame counts include requests and completions;
  they are not a mouse polling-rate measurement.
- Four host-to-device feature reports are present. All four have corresponding
  successful USB completions. No `fa61` device descriptor appears in this file.

The raw capture and extraction outputs are local research inputs, excluded from
Git and not distributed with the project. The public evidence below consists of
target-device configuration payloads and relative timings. Reproduce the
extraction with the analyzer documented in [the workflow](reverse-engineering.md).

## Observed sequence

All four requests use endpoint 0, `bmRequestType=0x21`, `bRequest=0x09`
(HID SET_REPORT), feature report type 3, and USB interface index 2.

| Request frame | Relative seconds | wValue | wLength | Payload | Completion frame / time |
| --- | --- | --- | --- | --- | --- |
| 1705 | 6.012210 | `0x030c` | 4 | `0c 04 01 05` | 1706 / 1.329 ms |
| 1707 | 6.427719 | `0x0305` | 13 | `05 0d 01 02 07 08 ff b4 00 01 01 00 00` | 1708 / 1.900 ms |
| 1843 | 8.965921 | `0x030c` | 4 | `0c 04 01 05` | 1844 / 2.115 ms |
| 1845 | 9.380749 | `0x0305` | 13 | `05 0d 01 02 07 08 ff ff 00 01 01 00 00` | 1846 / 1.346 ms |

Each completion has `USBD_STATUS_SUCCESS (0x00000000)`. A successful USB
completion establishes transfer acceptance, not nonvolatile persistence or
success of an independent implementation.

The first request of each pair is a four-byte preliminary report, ID `0x0c`.
The lighting report follows 415.509 ms and 414.828 ms after that request's
submission (414.180 ms and 412.713 ms after completion). This agrees with the
vendor worker's successful-send `Sleep(400)` plus software overhead.

The preliminary report was found in the decompiled worker at `0x0040fe50`:
its third byte is the active profile index plus 1, and its fourth byte is fixed
at 5. The worker sends this before dispatching category-specific updates.
Its exact device-side meaning is unknown; preserve the observed sequence for
the first controlled replay rather than assuming this report is unnecessary.

No additional control command follows either lighting report in the captured
sequence. This does not rule out earlier initialization or persistence behavior
outside the recording window. The second lighting report is followed by about
5.32 seconds of the remaining capture without another target control command.

## Lighting interpretation

The 13-byte report matches the builder at `0x00411d00`, including its short USB
transfer length. It is not padded to the configuration collection's 134-byte
maximum on the USB bus.

| Offset | Captured values | Interpretation |
| --- | --- | --- |
| 0 | `05` | Lighting report ID, confirmed by setup `wValue` |
| 1 | `0d` | Matches report length 13; broader field semantics still unknown |
| 2 | `01` | Profile 1, consistent with the preliminary report and builder |
| 3 | `02` | Mode index 2; UI resource maps this zero-based index to Breathing |
| 4 | `07` | Inverted speed: `9 - slider value`; corresponds to UI value 2 |
| 5 | `08` | Builder forces value 8 for this mode, regardless of saved brightness |
| 6–8 | `ff b4 00`, then `ff ff 00` | RGB: `#FFB400` (orange), then `#FFFF00` (yellow) |
| 9 | `01` | Parameter still unnamed; do not infer meaning from this capture |
| 10 | `01` | Direction selection from the UI; physical direction mapping untested |
| 11–12 | `00 00` | Zero-filled by the builder; reserved/unknown |

The only changed payload byte between lighting reports is offset 7: green goes
from 180 to 255. RGB order is also supported by the application's red/green/blue
edit handlers in `0x0040bf40`, which update the three corresponding color bytes.
The two captured colors exactly match palette entries 9 and 10 in
`res/wirelesslightpage.xml`; selecting those buttons is a supported inference,
not a direct observation of the selected UI controls. XML and decompilation evidence remains
in the installed application and local Ghidra export.

## What this establishes

- The recovered configuration path and lighting builder match actual vendor
  traffic on a Cobra Stealth through `fa60`.
- The first implementation should reproduce two reports: ID `0x0c`, length 4,
  followed by ID `0x05`, length 13, with the observed delay.
- Colors can be encoded in RGB order. Other bytes should initially be preserved
  from the understood template, with profile selection handled explicitly.
- This capture does not validate DPI, button mappings, macros, `fa61` transport,
  independent replay, settings readback, or persistence after unplugging.

## Next milestone

Build a minimal CLI encoder and HID transport capable of reproducing this
sequence on the observed `fa60` configuration collection. First validate its
encoded bytes against these captured examples offline; then perform an explicit
controlled color change and verify the physical result. Test persistence and
the second connection mode separately.
