# CZC Nightblade GK600 USB protocol

Observed on December 8, 2026 with CZC utility build `V1.00.225n` and a
connected GK600 reporting USB ID `0C45:8006`, device revision `0151` in
hexadecimal. The Windows HID descriptor and the device-information transaction
were checked on the keyboard. Configuration writers were traced in the installed
binary. [CZC Nightblade manual](https://czc.cz/manual-czc-gaming-nightblade/clanek).

## Transport

- Configuration uses USB interface 0 (`MI_00`), whose HID application usage
  is Generic Desktop / Keyboard (`0001:0006`). It has a 65-byte feature
  report with implicit ID 0. Interface 1 exposes separate input collections.
- The utility calls `HidD_SetFeature` and `HidD_GetFeature` with 65-byte
  Windows buffers. Byte 0 is the implicit report ID and bytes 1–64 contain
  the Sonix payload. A host library that exposes the Windows report format
  needs the leading zero. The normal keyboard input and LED output reports
  use different report types.
- On the test machine Windows denied opening the keyboard collection with
  generic read/write access. Opening the same collection with desired access 0
  allowed both feature-report calls. The vendor DLL implements the same
  fallback.

The following offsets are in the 64-byte payload. Add one for a Windows
feature-report buffer.

| Offset | Meaning |
| --- | --- |
| 0–1 | Two-byte opcode, first byte `04` for the commands below |
| 3 | Response status. The writer checks for `01`. |
| 4–7 | Little-endian 32-bit checksum in a successful `04 02` reply |
| 8–9 | Little-endian data page count in transfer requests |

For uploads, the writer sends a command header, reads its acknowledgement,
sends the 64-byte data pages, and queries the checksum. For the ordinary
data-transfer paths, the writer calculates the sum of the unsigned payload
bytes and compares it with the keyboard's reply. The installed writer is
configured for flash storage and a 15 ms command delay. For an upload header,
the flash path waits 35 ms per started 512 bytes of upload data before reading
the initial acknowledgement. The successful info query returned the same sum
as the host.

For the GK600 lighting upload, the app waits 105 ms before the first
acknowledgement read, 15 ms before the first page, and 30 ms before requesting
the checksum. A high-resolution Windows timer provides 8 ms spacing between
data pages. Other platforms and systems without that timer use the utility's
15 ms spacing. On revision `0151`, replaying the
same saved Spectrum profile at 8 ms and 15 ms page spacing produced the same
verified checksum. The transaction through `04 F0` took approximately 350 ms
and 470 ms, respectively, in the timing probe. The updated app's device service
reapplied the same profile with a verified checksum in about 380 ms.

## Live device-information exchange

These are Windows buffers including the leading report ID byte. Trailing zeros
are omitted except where a row describes an all-zero report.

| Direction | Bytes | Meaning |
| --- | --- | --- |
| Host → keyboard | `00 04 05 00 00 00 00 00 00 02 00 …` | Read two information pages |
| Keyboard → host | `00 04 05 00 01 00 00 00 00 02 00 …` | Acknowledgement |
| Keyboard → host | `00 40 30 00 00 45 0C 06 80 51 01 FF FF …` | First 64-byte page. Payload offsets 4–9 contain VID, PID, and device revision as three little-endian 16-bit values. |
| Keyboard → host | All zeros | Second 64-byte page |
| Host → keyboard | `00 04 02 00 …` | Query the checksum of the preceding transfer |
| Keyboard → host | `00 04 02 00 01 97 03 00 00 …` | Successful reply. `0x00000397` equals the sum of both pages. |

Read timing matters. One early read returned the request header with status
`00`. Several later first reads returned the identity page directly. The host
probe accepted the identity page in that position and still verified the
complete response against the checksum. The checksum byte order on this GK600
differs from the one reported for the Svive Triton TKL, which has the same USB
ID. [Svive Triton TKL protocol](https://github.com/jpn/svive_triton_control).

## Commands in the installed writer

Addresses are virtual addresses in the analyzed `GamingKeyboardWriter.dll`.
The columns describe the behavior visible in the writer and any live evidence
for this keyboard.

| Opcode | Writer behavior | Evidence |
| --- | --- | --- |
| `04 05` | Read device information. The writer requests two pages. | Live reply and checksum. Reader at `0x10003AF0`. |
| `04 02` | Read the last transfer's checksum. | Live reply after the info query. Reader at `0x100039A0`. |
| `04 11` | Upload key assignments in a 640-byte block (10 pages). | Keymap builder path at `0x10003DA0`. |
| `04 13` | Upload lighting data, including effect settings and per-key values. The configured builder uses 1,152 bytes (18 pages). | Lighting builder at `0x10003EC0`. Live acknowledgement and checksum after reapplying a saved Spectrum profile. |
| `04 15` | Upload macros in a variable-length, page-aligned transfer. | Macro serialization path at `0x10004240`. |
| `04 17` | Upload Game Mode settings, one 64-byte page. | Builder at `0x10004150`. |
| `04 18`, `04 19` | Send a parameterless request as the utility changes tabs or window activation state. The writer selects `04 18` for true and `04 19` for false, then checks the acknowledgement. | Executable dispatcher at `0x00405890`, keyboard delegate at `0x10034C50` in `GamingKeyboardMain.dll`, and writer at `0x10003700`. The device-side effects are unverified. |
| `04 AB` | Send a generated 64-byte challenge block and check a special checksum through `04 02`. | Exchange at `0x100031A0`. |
| `04 E0` | Send and check for acknowledgement, with up to three attempts. | Routine at `0x10003060`. Purpose is unresolved. |
| `04 F0`, `04 F1` | Send a short command in a zero-filled 64-byte payload. The lighting writer can call `04 F0` after an upload. The utility brackets its LED sync delay with `04 F1` followed by `04 F0`. | Executable dispatcher at `0x00405AB0`; writer routines at `0x10003650` and `0x100035E0` send without reading a reply. |

The Gaming Mode page builder at `0x10006000` writes a profile value at
offset 0, clamping unsigned values above 9 to 10. The app uses `0A` for
the default unbound profile hotkey (inferred from `BindHotKeyIndex = -1`).
Offset 1 enables Gaming Mode. Offsets 2–4 block Alt+Tab, Alt+F4, and the
Windows key respectively (`01` blocks, `00` allows). Turning the mode off
clears offsets 1–4 while the editor retains the selections for this session.
Offsets 5–61 are zero and the page ends in `AA 55`. The app requests the
checksum after this page and sends no lighting activation command. The
exchange has been tested with simulated replies only.

The 18-page lighting builder lays out 32 × 16-byte effect records at
`0x000`, 144 × 4-byte per-key entries at `0x200`, and a 16-byte active
effect record at `0x440`. These offsets are within the concatenated upload
data. The installed `Bin\GK\Entry.xml` sets `ToolType` to 1. The writer
stores this value at object offset `0x10C` in the instruction at
`0x10001EED`, and its lighting builder uses the 18-page path for this value.
The installed configuration lists 19 lighting modes and a custom per-key mode.

Effect records place the mode at offset 0, RGB at 1–3, the multicolor flag at
8, brightness at 9, speed at 10, and direction at 11. The last two bytes are
`AA 55`. The app uses the factory utility's 1–16 range for brightness and speed
and sends directions as right (0), left (1), up (2), and down (3). The per-key
record uses mode `80` and brightness. It reads colors from an 8 × 18 matrix
whose entries are `80 R G B`. The Off upload contains just the active-record
marker. After a successful checksum comparison, the app sends `04 F0`.

The December 18, 2026 Static brightness hardware check used red key backlighting
on the GK600. The keys were visibly dimmer at minimum brightness and remained
lit. The maximum setting is shown in `20261218_195649.heic` and the minimum in
`20261218_195709.heic`. The photos have different exposures, so the comparison
is qualitative.

The December 18, 2026 Single on hardware check shows a steady red backlight on
the GK600. Each pressed key temporarily turns blue, then returns to red while
the other keys keep their red backlight. At maximum speed (16,
`20261218_200038.mp4`), the last blue highlights clear between 6.30 and 6.63
seconds in the clip. At minimum speed (1, `20261218_200128.mp4`), the blue
highlights persist for several seconds after release. For example, Z is still
blue at 7 seconds and is red again at 8 seconds.

The December 8 recordings show Spectrum cycling all keys together through red,
magenta, blue, cyan, green, and yellow. Repeated hues across four areas of the
keyboard put a full cycle at about 12 seconds at speed 1 and 1.55 seconds at
speed 16. The app preview interpolates the cycle duration between those speeds.

The utility's LED sync module transfers effect settings between keyboard and
mouse profiles and calls the keyboard's ordinary `04 13` writer. The
Nightblade app's **Sync lighting** action sends `04 F1`, waits the utility's
configured 600 ms, and sends `04 F0` for the settings already on the GK600.
Both writes succeeded on the connected revision `0151` keyboard. The GK600
manual documents **Fn + Page Down** for switching the side lights between a fixed
color and RGB. A host command for the side lights is still unverified.
[CZC Nightblade manual](https://czc.cz/manual-czc-gaming-nightblade/clanek).

The installed `GamingKeyboard.gkdb` is a local SQLite database. Its schema has
profile, key assignment, lighting, Game Mode, and macro tables. The writer
serializes these settings for upload. Firmware identity and transfer
acknowledgements are the feature-report reads identified so far. A command
that downloads the current keymap, lighting, or macros is still unverified.
The transport DLL also has a timed input-report reader for report ID `05`.
Windows exposes a separate four-byte input collection with that ID on
`MI_01`, usage `FFFF:0001`. Its event format still needs validation.

## Analysis references

- `SonixHidDll.dll`, SHA-256
  `c7e129af90ef793e362650384088945bcdbff08d6fdf434e0f73990b3922ef87`.
  The feature-report wrappers are at `0x100015F0` and `0x10001720`.
- `GamingKeyboardWriter.dll`, SHA-256
  `5cc8275852df3e4b78b3204fd683c3e773fbd1a16309faf891b4d8129988e50a`.
  Its transport binding is at `0x10003860` and the common block writer at
  `0x10006890`. The executable code and protocol data sections match the
  installed `GamingKeyboardWriter_original.dll`. The device ID in the
  active DLL's resources is `0C45:8006`; the original resource names
  `0C45:7A04`.
- A live HID probe reproduced the device-information exchange. The app
  reapplied the active Spectrum profile from the factory utility and verified
  the checksum on a connected GK600. Keymap, macro, and Game Mode uploads and
  the input events described above still need hardware verification.
