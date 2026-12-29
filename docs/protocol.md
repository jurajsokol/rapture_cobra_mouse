# Initial protocol observations

Date: 2026-12-03. Evidence: static Ghidra analysis of the fingerprints recorded in
[research.md](research.md). Device identities and collection capabilities have
been checked against connected hardware. The preliminary and lighting reports
have now been checked against the first supplied USB capture; other commands
remain static-analysis observations. Addresses are virtual addresses for those exact
binaries, not file offsets. This is a research specification, not an instruction
to send arbitrary reports to a device.

The initial hardware target is **Cobra Stealth, black, Alza RPTGM003d**; see
[hardware.md](hardware.md). The IDs and report layouts below were recovered
from the installed Cobra application. The two USB identities and configuration
collections are now observed on connected hardware. See the
[first color-change capture](capture-mouse-2026-12-03.md) for wire evidence of
the lighting report and its preliminary command. Independent settings behavior
and persistence still need testing.

## Transport

The HID DLL's `SetFeature` at `0x10001b80` forwards its buffer pointer and length
unchanged to `HidD_SetFeature` on the stored feature-device handle. `GetFeature`
at `0x10001bb0` similarly calls `HidD_GetFeature`.

`Set_VIDPID` at `0x10001700` stores the two device matching values. Device
enumeration and matching are in `0x10001c50` and `0x10001dd0`. The capability
checks in the former select Usage `0x0000`, Usage Page `0x000b` for the feature
device, and Usage `0x0000`, Usage Page `0x000a` for the monitor path. Confirm
these unusual values against the actual HID report descriptor. Read-only
Windows collection metadata now confirms both usage/page pairs for both IDs;
the raw report descriptor has not been recovered.

## Device identities and dynamic function tables

`Config.exe` initialization calls the dynamically loaded `Set_VIDPID` with:

| DLL instance | Vendor ID | Product ID | Interpretation |
| --- | --- | --- | --- |
| `hiddriver_1.dll` | `0x1d57` | `0xfa60` | First communication path; physical connection type unverified |
| `hiddriver_2.dll` | `0x1d57` | `0xfa61` | Second path; app shows charging text when this path opens, suggesting wired operation |

The calls occur at `0x004104e9` and `0x00410442`, respectively, verified using
LLVM disassembly of the executable. The second
path's feature handle is preferred for settings when its connected state is 1.

Windows inspection confirmed both IDs. Their configuration collections have
maximum feature-report lengths of 134 bytes (`fa60`) and 129 bytes (`fa61`),
including the report ID. Do not equate these maxima with the per-command lengths
below or introduce padding without checking actual vendor traffic.

Dynamic loaders:

| Executable function | Purpose |
| --- | --- |
| `0x00411260` | Loads first HID DLL and resolves its exports |
| `0x004113d0` | Loads second HID DLL and resolves its exports |

The apparent main-object function pointer offsets are:

| Export | First instance | Second instance |
| --- | --- | --- |
| `Set_VIDPID` | `+0x28` | `+0x44` |
| `Open_DevMonitor` | `+0x10` | `+0x2c` |
| `Close_DevMonitor` | `+0x14` | `+0x30` |
| `Open_FeatureDevice` | `+0x18` | `+0x34` |
| `Close_FeatureDevice` | `+0x1c` | `+0x38` |
| `SetFeature` | `+0x20` | `+0x3c` |
| `GetFeature` | `+0x24` | `+0x40` |

## Outgoing reports

The functions below initialize zeroed buffers, set report-specific fields, and
call one of the `SetFeature` pointers. Header values are recovered from
little-endian stores, so `0x3204` corresponds to initial bytes `04 32`. Lengths
include the first byte passed to the HID API, interpreted as the report ID.
The five header stores and send lengths were independently checked against
LLVM disassembly saved as `local-analysis/packet-builders.asm`.

| Builder in `Config.exe` | Initial bytes | Length | Tentative purpose |
| --- | --- | --- | --- |
| `0x004119c0` | `04 32` | 50 | DPI stages and associated stage colors |
| `0x00411d00` | `05 0d` | 13 | Lighting settings |
| `0x00411e00` | `06 09` | 9 | Polling/report rate selection |
| `0x00411eb0` | `08 4d` | 77 | Button assignments |
| `0x00412070` | `09 81` | 129 | Macro definitions |

The capture confirms ID `0x05`, 13 bytes, on `fa60`, preceded by ID `0x0c`,
4 bytes (`0c 04 01 05` for profile 1). The latter is constructed by the update
worker at `0x0040fe50` before category-specific updates. Its exact device-side
meaning remains unknown. Observed delays between the two request submissions
are about 415 ms, matching the worker's `Sleep(400)` after a successful send.
All captured commands use HID SET_REPORT feature transfers on USB interface 2.

The first four set buffer byte 2 to the zero-based profile index plus 1. The
macro builder sets byte 2 to a sequential macro identifier instead. Each builder
sleeps 400 ms after a successful send; preserve this as a timing observation,
not an established hardware requirement. Do not assume there are no other
commands or that each setting can be sent independently of initialization.

### Lighting report, field layout

From `0x00411d00`:

| Byte | Observed construction | Meaning / confidence |
| --- | --- | --- |
| 0 | `0x05` | Report ID |
| 1 | `0x0d` | Matches buffer length; exact protocol meaning unverified |
| 2 | profile index + 1 | Profile selection |
| 3 | low byte of per-profile field at object `+0xa14` | Zero-based effect selector; captured 2 maps to Breathing in UI resources |
| 4 | 9 minus low byte of per-profile field `+0xa04` | Inverted speed slider; captured 7 corresponds to slider 2 |
| 5 | 8 for selector values 2, 3, 4, 7, 8; otherwise field `+0xa00` | Brightness slider value for applicable modes; forced 8 in captured mode |
| 6–8 | bytes from `+0xa20`, `+0xa21`, `+0xa22` | RGB order, supported by capture and RGB edit handlers |
| 9 | low byte of field `+0xa08` | Unknown parameter |
| 10 | low byte of field `+0xa1c` | Direction choice 0/1. For the DPI modes, 0 uses the wheel color at Apply and 1 cycles the palette. |
| 11–12 | zero from initialization | Reserved / unknown |

The installed `res/wirelesslightpage.xml` combo order and `res/lan.xml` labels
map the zero-based selectors as follows: Off = 0, Static = 1, Breathing = 2,
Neon = 3, Cycle breathing = 4, Wave = 7, Marquee mixed color = 8. Entries 5
and 6 are hidden Static(DPI) and Breathing(DPI) modes, so the visible list must
not be encoded as consecutive indices. The mode-selection handler at
`0x0040bdb0` stores the combo index directly in the per-profile mode field.

The same XML sets the brightness slider range to 1–8. Its value-change handler
at `0x0040bed0` stores the value directly; the lighting builder uses it for
Static and forces 8 for the animated modes above. Off retains the stored
brightness byte but disables the effect through selector 0. The mode UI handler
at `0x0040c610` enables color controls for Static and Breathing and brightness
for Static. Selector 5 shows brightness and selector 6 shows speed. Both hide
the main RGB picker and serialize the stored brightness. On 2026-12-04 a
profile-1 FA60 hardware test showed that both selectors cycle the body colors
while the wheel holds its DPI color. The user identified the sequence as the
DPI palette. The direction field at byte 10 selects the palette behavior for
both selectors. Value 1 cycles the palette and value 0 uses the wheel color
present when the effect is applied. Selector 5 holds each shown color steady.
Selector 6 fades it in and out and pulsed faster at speed 8 than at speed 1.
Both responded to brightness. This was a visual check with successful HID
writes. The existing USB capture covers ordinary Breathing only, and the
behavior with a custom DPI color table remains unverified.

In a user hardware test of the independent app, Breathing, Neon, Cycle breathing,
and Marquee mixed color responded to changes in byte 5. Wave showed the same
visible brightness across the tested settings. The app now uses the vendor
value of 8 for Wave and sends the selected level (1–8) for the other modes.

The XML's `wireless_breathing_slider` also ranges from 1–8, defaulting to 2.
The same value-change handler stores it in the speed field; the builder
encodes byte 4 as `9 - speed`, so slider values 1–8 become bytes 8–1.
The independent app exposes this animation speed for Breathing, Neon, Cycle
breathing, Breathing (DPI), Wave, and Marquee mixed color. The default 2 preserves
captured byte 7. Off, Static, and Static (DPI) disable the speed control. Speed
endpoints outside Breathing (DPI) still need independent hardware checks.

The [direction investigation](lighting-direction.md) traces
`wireless_direction_1` to byte 10 value 0 and `wireless_direction_2` to value 1.
Both controls are absent from the installed layout. The builder carries the
field in every mode; no effect-specific direction gating was found in the
lighting mode handler. On 2026-12-03 the user confirmed that direction control
works in Wave and Marquee on their RPTGM003d mouse. This is manual hardware
validation without a new USB capture. For DPI modes the user confirmed that
the same byte selects the color behavior described above. The independent app exposes
Direction 0 and Direction 1 in every mode, defaults to captured direction 1,
and retains the selection per profile for the session. See the investigation
for the manual report, candidate payloads and a follow-up controlled check.

The profile record stride is `0x8068` bytes in the application object. These
object offsets are evidence for further tracing; they are not device addresses.

The independent app exposes profiles 1–5, based on the vendor's five-profile
loop described below. It writes the selected one-based profile number to byte 2
of both the preliminary and lighting reports. The encoder rejects values outside
1–5 and defaults to 1 for the existing CLI color command. The UI retains a
separate lighting selection per profile for the app session and sends nothing
when switching the editor's target profile. Existing USB captures cover only
profile 1; profiles 2–5, active-profile behavior, and device persistence still need
controlled hardware validation.

### Polling/report rate

The vendor's `wirelessdpipage.xml` lists the combo choices as 125, 250, 500,
and 1000 Hz. At `0x00411e00`, per-profile field `+0xa10` maps those four
indices to byte 3 values 8, 4, 2, and 1. The nine-byte report starts with
`06 09`, followed by the one-based profile number and the rate code. Bytes
4–8 are zero. The update worker's polling branch sends the shared
preparation report before the polling report, with the same 400 ms delays
as lighting. This sequence is implemented for FA60 based on static vendor
analysis. The existing USB capture contains lighting updates only.

### DPI

The DPI report is 50 bytes. The Stealth layout shows five of the eight slots
and uses 100 DPI per slider unit. The vendor profile data enables the first
five slots, leaves slots 6–8 at 5000 DPI, and includes separate indicator
colors. The app uses that template with stage 3 as the starting stage.

| Bytes | Contents |
| --- | --- |
| 0–5 | `04 32`, one-based profile number, two template bytes (`08 08`), and the enabled-stage mask (`1F` by default, `FF` with all eight enabled) |
| 6–7 | Identical high-range masks. A bit is set for a stage above 5000 DPI |
| 8–15, 16–23 | Eight sensitivity codes per axis from the table at `0x00416cb0`. The index is DPI / 100 − 1 through 5000 DPI and DPI / 200 − 1 above it |
| 24–49 | One-based starting stage, eight RGB indicator colors, and trailing `03` |

The installed `wirelessdpipage.xml` hides the `ver_dpi_6` through `ver_dpi_8`
rows. The builder still reads the eight flags at profile offsets `+0x904`
through `+0x920` and sets bits 0–7 when their values equal 1. Bits `20`, `40`,
and `80` (hex) enable stages 6–8 independently. Each slot carries a sensitivity
code for both axes and its RGB color even when disabled.

The independent app sends starting stage 3 and exposes all eight values and
colors on the Performance page, with checkboxes for stages 6–8. The first
five default colors are red, green, blue, magenta, and cyan. DPI indicator
colors are separate from the RGB fields in
the lighting report. On 2026-12-03 the user confirmed that the wheel
illumination changes according to the selected DPI stage, after observing that
general lighting changes left it blue. This manually confirms the wheel's role
as a DPI-stage indicator. The app's blue stage-3 template is consistent with the
initial observation. On 2026-12-04 a profile-1 FA60 trial changed only stage 3's
RGB bytes at offsets 31–33 from `00 00 FF` to `FF B4 00`, then restored them.
Windows accepted all three writes. The original video shows the wheel turn
amber around 37 seconds and return to blue around 45 seconds. The body stayed
blue throughout. This visually confirms that the wheel uses the uploaded
stage-3 color. The trial produced no usable USB trace. Custom colors in the
body's DPI effects and the complete physical stage/color mapping remain
unverified.

A follow-up on the same connection and profile sent `FF B4 00`, `80 5A 00`,
and `40 2D 00` to stage 3 for about eight seconds each before restoring blue.
Only offsets 31–33 differed between the DPI payloads. The wheel looked the
same yellow through all three steps in the recording and returned to blue
after the restore. The app's encoder preserves the full RGB bytes. This
trial establishes no visible brightness difference for these three inputs.
The wheel's channel thresholds, hue mapping, and behavior for other values
remain unverified.

In a subsequent visual check, the user saw the expected red, green, blue, and
off for `#FF0000`, `#00FF00`, `#0000FF`, and `#000000`. The wheel showed the same
greenish yellow for `#FF0100`, `#01FF00`, `#FF1000`, `#FF4000`, `#FF8000`,
`#FFB400`, and `#FFB401`. Red and green each contributed at `01` in these mixes.
The user reported the same blue hue for `#000001` and `#0000FF`, and the same
magenta for `#FF0001`, `#FF0040`, and `#FF00FF`. In a repeat from known
preceding colors, `#FFB400` looked yellow and `#FFB401` looked white both after
yellow and after white. `#FFB440` and `#FFB4FF` also looked white. This
supersedes the initial observation that `#FFB401` looked yellow. The tested
hues are consistent with one on/off decision per channel (`00` off, any
nonzero value on). Cyan at low channel values and independent brightness
response have yet to be verified.

The vendor worker may send only DPI after the shared `0C 04 <profile> 05`
preparation report and a 400 ms delay. Its DPI builder sleeps another
400 ms after a successful send. When both performance settings change, the
app sends one preparation report, then DPI, then polling rate, with those
delays. The USB capture verifies the preparation report for lighting, and the
local stage-3 trial log records the corresponding DPI writes. The eight-stage
encoding and Apply sequence are covered by offline tests. Physical cycling
through stages 6–8 and the combined DPI and polling sequence still need
hardware verification.

### Button assignments

The builder at `0x00411eb0` sends `08 4d <profile>`, followed by 24
three-byte assignments and two zero bytes. For supported non-macro actions, the
first byte of each assignment is the operation and the other two bytes are
zero. The action lookup table starts at `0x004160d0`. The factory assignments
come from the table at `0x00416b20`, decoded through that lookup table.

| Button | Slot (zero-based) | Default operation |
| --- | ---: | --- |
| Left | 0 | Left click, `02` |
| Right | 1 | Right click, `03` |
| Wheel | 2 | Middle click, `04` |
| Front side | 3 | Forward, `06` |
| Rear side | 4 | Back, `05` |
| Upper under wheel | 6 | DPI up, `0e` |
| Lower under wheel | 7 | DPI down, `0f` |

Disabled is operation `01`. The app uses factory operations in the remaining
slots and requires at least one of the seven editable slots to contain
operation `02`. A write on FA60 uses the shared `0c 04 <profile> 05`
preparation and 400 ms delays. The report layout and slot order are based
on the vendor binary and button controls. A controlled FA60 write and physical
button check are still needed. There is no confirmed profile mapping readback.

### Macros

The vendor builder at `0x00412070` scans 24 assignments per profile across
five profiles and numbers macro definitions consecutively from 1. This gives
an upper bound of 120 IDs for the builder. Firmware capacity is unknown.
The button builder translates internal action `11` to `12 00 <id>`.

| Offset | 129-byte macro feature report |
| --- | --- |
| 0–2 | `09 81 <id>` |
| 3 | Repeat mode index, 0 for count, 1 for interrupt, 2 for hold |
| 4–6 | Vendor repeats a single assignment field here. The app uses zeros. |
| 7 | Repeat count, 1–255 |
| 8–27 | Single-byte name. The app sends up to 19 ASCII bytes and a terminator. |
| 28 | Number of event pairs, including delay extensions |
| 29–128 | Up to 50 timing/code pairs, zero-padded |

Each timing byte holds the preceding delay in 2 ms units rounded down,
with bit 7 set for release. The first event has zero delay. The final
event's trailing file delay has no representation. For a delay above 254 ms,
the builder emits an extra pair `<delay / 200> 03` and uses the remainder
for the next event. The app rejects more than ten extensions, delays above
51,199 ms between events, and payloads exceeding 50 pairs.

The vendor sends preparation, definitions, then all five button tables,
waiting 400 ms after each successful report. The app sends only the selected
profile's definitions and button table, reserving seven IDs per profile in
`ButtonRegion` order (1–35). This avoids renumbering other app assignments.
Sparse IDs and coexistence with earlier vendor mappings are unverified.
An existing reference on another profile could point to a rewritten ID.
Offline tests cover report bytes and sequencing. A user confirmed that the
[Save to mouse workflow](application.md#save-a-macro-to-the-mouse) works on
the Cobra. The report did not specify the button, profile, or repeat mode.
Playback with the app closed and persistence after reconnecting or power
cycling remain unverified.

## Resume here

Battery input reporting is now decoded and implemented separately from lighting.
See [battery monitoring](battery.md) for the captured `03 00 40 01 0a` event,
vendor decoding, read-only transport, evidence limits and manual checks.

1. Establish which observed PID is the cable connection and which is the
   receiver using a controlled disconnect/reconnect. Physical IDs and expected
   collections already match the application. Initialization call sites have
   also been checked against `local-analysis/device-initialization.asm`.
2. Lighting mode IDs and the brightness range are now linked to XML/UI handlers
   and implemented. Capture each visible effect and Static brightness endpoints
   to validate behavior. Direction is manually confirmed in Wave and Marquee;
   capture a detailed 1 → 0 → 1 trial to map physical direction. Capture animation
   speed endpoints too; remaining unknown parameters retain captured values.
3. Inspect the apply-settings path for report ordering and commit operations.
4. First lighting capture is analyzed: see
   [the report](capture-mouse-2026-12-03.md). Validate an encoder offline against
   both captured color examples, preserving the preliminary report sequence.
5. Implement a minimal HID CLI and perform a controlled hardware test, then
   check persistence and the second transport path separately.
