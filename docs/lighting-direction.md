# Hidden lighting direction investigation

Date: 2026-12-03. Target: Cobra Stealth RPTGM003d. This investigation reads
the existing vendor analysis, installed resources and first USB capture. It
does not send reports to the mouse or change the installed vendor software.
Executable addresses refer to the Config.exe fingerprint in
[research.md](research.md), rechecked during this investigation. The capture
fingerprint also matches [the existing report](capture-mouse-2026-12-03.md).

## Findings and limits

Update, 2026-12-04: The Wave video at speed 5 shows direction 1 traveling left
to right across the rear strip as viewed from above, with the mouse pointing
away from the viewer. The preview uses right to left for the opposite setting.
The Marquee video at speed 4 shows direction 1 starting on the right, returning
from the left, and pausing dark. The preview mirrors both passes for direction 0.
Both videos show direction 1 only.

The vendor code has two direction choices, encoded as **0 and 1** at zero-based
byte offset **10** of the 13-byte lighting report (report ID at offset 0).
The original USB capture and static analysis did not establish their physical
meaning.
After the independent app exposed the setting, the user confirmed on
2026-12-03 that direction works in **Wave (selector 7)** and **Marquee Mixed
Color (selector 8)** on their Stealth mouse. This is a reported manual hardware
check. The Wave video above establishes the mapping for direction 1 in Wave.

The installed lighting layout contains neither direction choice nor their
container. They are absent elements, rather than controls merely marked
`visible="false"`. The installed language file has blank `direction_text`,
`left_text` and `right_text` values. Those resource keys suggest intended
direction labels, but do not associate either label with either choice.
The static resource evidence establishes unused software plumbing in the vendor
UI. The later manual check establishes working control through the independent app.

## Trace from controls to report

| Stage | Static evidence | Result |
| --- | --- | --- |
| Lookup, `0x0040b900` | `wireless_light_direction` and a two-iteration `wireless_direction_%d` loop | Container stored at lighting-view `+0x718`; `wireless_direction_1` at `+0x710`, `wireless_direction_2` at `+0x714` |
| Notification, `0x0040bba0` | `click` dispatches to `0x0040bcc0`; `checkclick` returns without that dispatch | Control type/notification matters if a future research layout restores these elements |
| Click, `0x0040bcc0` | Compares sender against the two pointers and stores the zero-based match index | First choice writes 0, second writes 1; posts message `0x535`, category 3, for the current profile |
| Shared data, `0x00410590` | Lighting-view `+0x76c` points at main object `+0xd8` | Handler's integer index `profile * 0x201a + 0x251` is main-object byte offset `profile * 0x8068 + 0xa1c` |
| Builder, `0x00411d00` | Copies the low byte of that field to report offset 10 | No increment, inversion, bit mask or mode-dependent replacement of direction |
| Worker, `0x0040fe50` | Category 3 calls the lighting builder after the common preparation report | Direction follows the same lighting update path as the existing captured changes |

The click loop starts its index at zero (`0x0040bd64`), bounds it to two
entries and stores that index (`0x0040bd7f`). In the disassembly the destination
is `+0x940` relative to a pointer already advanced by four bytes, hence shared
data `+0x944`, or main object `+0xa1c`. This agrees with the decompiler's
integer-array expression; the pointer adjustment must not be lost when
interpreting these offsets.

The normal lighting refresh at `0x0040baf0` restores mode, sliders and color,
but does not restore a selected direction control from the saved field. The
mode handler at `0x0040c610` references brightness, speed and color containers
(`+0x720`, `+0x724`, `+0x728`), with no direction-container or direction-choice
access. It provides no effect-specific direction availability rule.

These conclusions were checked against LLVM instruction disassembly as well
as the Ghidra export. Focused disassembly is kept locally in
`local-analysis/lighting-direction.asm`; vendor-derived output remains ignored.
The apparent indirect-jump warnings in the mode handler are tail calls with
argument 1 in the instructions, not evidence of additional direction branches.

## Which effects might respond?

The builder transmits direction unchanged for every selector below, and the
software does not restrict direction to Wave or Marquee. The user has confirmed
that the control works in those two effects; other effect responses are unverified.

| Selector | Vendor effect | Manual validation / further check |
| --- | --- | --- |
| 7 | Wave | User confirmed direction works; the speed 5 video shows direction 1 moving left to right |
| 8 | Marquee Mixed Color | User confirmed direction works, 2026-12-03; physical 0/1 mapping unspecified |
| 3 | Neon | Secondary: a color cycle could change order, but that is unverified |
| 4 | Cycle Breathing | Secondary: a color sequence could change order, but that is unverified |
| 2 | Breathing | Optional comparison: capture contains only direction 1, with no comparison against 0 |
| 1 | Static | Optional control: no obvious moving pattern to reverse |
| 0 | Off | No visible direction to measure while lighting is disabled |
| 5, 6 | Static(DPI), Breathing(DPI) | Hidden modes; outside the initial direction check |

## What the mouse capture actually verifies

The two lighting requests, frames 1707 and 1845, both have mode `02`
(Breathing), byte 9 `01`, and byte 10 `01`. Only the green channel changes.
Both USB completions succeed on `1d57:fa60`. Thus the device accepted reports
containing direction 1; the recording does not show direction 0, Wave,
Marquee, a direction-control click, or a physical direction change.
Successful transfer alone does not demonstrate that firmware uses the field.

The independent desktop app now exposes **Direction 0 / Direction 1**, encodes
the selection at byte 10, and defaults to captured value 1. Each profile retains
its selection during the session; changing it sends nothing until Apply lighting.
The CLI color command continues to use direction 1.

## Reported manual hardware check

On 2026-12-03, after receiving the implementation, the user reported:
"it works in wave mode and in marquee mode". Record direction control as
manually confirmed for those effects on this RPTGM003d mouse. No new USB capture
or detailed trial log was supplied. The report does not specify which physical
direction corresponds to 0 or 1, the connection type, profile, speed, exact
payloads, persistence, or responses in other modes. Do not infer those details.

## Follow-up controlled hardware check

The procedure below was proposed before the manual confirmation. A complete
captured trial with physical direction mapping remains outstanding.

1. Establish a single physical connection and record its PID, device version
   and configuration collection. Start with the captured FA60 path; do not
   generalize to FA61. Record the original lighting settings and use a known
   active profile, initially profile 1. Verify that changing the selected
   profile's lighting has a visible effect before interpreting direction.
2. Capture target traffic and film the mouse from a fixed viewpoint: top view,
   nose/cable end at the top. Track a color boundary or segment between fixed
   physical LED locations. Record separate zones if the illumination is diffuse.
   Keep speed, brightness, RGB, unknown byte 9, profile and connection fixed.
3. Use the independent desktop app's Direction selector and Apply lighting.
   Alternatively, use a research sender restricted to the two recovered values
   and lighting sequence, or a separately prepared research copy of the vendor
   layout. The installed vendor layout offers no direction control. If using a research
   layout, verify its outgoing bytes instead of assuming the injected controls
   send the expected notification or reflect the stored selection.
4. For Wave, run **1 → 0 → 1**, observing several complete cycles after each
   update (initial observation window: 10–20 seconds; extend for slower cycles).
   Send preparation `0c 04 01 05` before each lighting report, wait at least the
   vendor's observed 400 ms after successful preparation, then send the 13-byte
   report and retain its 400 ms post-send delay. These are preserved vendor
   timings, not proven minimum firmware requirements.
5. Repeat the same sequence separately for Marquee. Within each effect, verify
   in the capture that only offset 10 changes. Observe continuing travel/order
   across several cycles: an animation restart or phase shift alone is not a
   reversal. Repetition and return to 1 should reproduce the baseline.
6. If needed, repeat for Neon and Cycle Breathing to inspect color order, then
   Breathing and Static as comparisons. Report each effect separately; a lack
   of visible difference on one effect does not establish that the field is
   ignored on all effects or connection types.
7. Restore the recorded original lighting settings. Keep persistence testing,
   reconnect behavior, other profiles and FA61 as separate experiments.

Candidate lighting payloads for a detailed profile-1 check retain captured
RGB `#FFB400`, speed byte `07`, brightness `08`, unknown byte 9 `01`, and
reserved zeros. Wave/Marquee selectors and direction 0 come from static
analysis. The manual report confirms the direction control in both effects,
but **these exact four payloads have not been verified by a new capture or
documented trial**:

| Effect | Direction value | Candidate 13-byte report |
| --- | --- | --- |
| Wave | 1 | `05 0d 01 07 07 08 ff b4 00 01 01 00 00` |
| Wave | 0 | `05 0d 01 07 07 08 ff b4 00 01 00 00 00` |
| Marquee Mixed Color | 1 | `05 0d 01 08 07 08 ff b4 00 01 01 00 00` |
| Marquee Mixed Color | 0 | `05 0d 01 08 07 08 ff b4 00 01 00 00 00` |

Record each trial's effect ID, direction byte, relative capture frames/times,
USB completion, physical zone traversal/color order, and whether returning to
1 reproduced the initial behavior. Until the physical mapping is established, use neutral
names such as **Direction 0 / Direction 1** in research tools and retain 1 as
the captured default in the regular app.
