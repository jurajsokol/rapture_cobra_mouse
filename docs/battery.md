# Battery monitoring

Date: 2026-12-03. The implementation receives input reports without sending
settings, polling commands, or feature-report requests. Live validation is left
to the user's manual test.

## Evidence

The existing `mouse.pcapng` capture (SHA-256
`ef887abce6dfc611fb5fb6de68e4f01760337c3cf0dc387b67199e5ff38cc35b`)
contains `03 00 40 01 0a` on interrupt IN endpoint `0x83` at frames 19, 977,
1709, 1847, and 2739. These events are present alongside the previously analyzed
lighting sequence. They do not use GET_REPORT.

Static analysis of the same installed binaries recorded in [research.md](research.md)
establishes how to interpret them:

- HID DLL reader at `0x100020d0`: reads the monitoring collection, accepts
  report ID `0x03`, and dispatches little-endian event and value words from bytes
  1–2 and 3–4. This function was checked directly with LLVM disassembly because
  the initial Ghidra export omitted it.
- `Config.exe` event handler at `0x00411770`: event `0x4000` uses the low
  value byte as awake/nonzero versus asleep/zero, and the high byte as a level
  from 1 through 10. Event `0x6000` supplies a level from 1 through 10 in the
  complete value word, without an awake flag.
- Battery display at `0x00412350`: multiplies the level by 10 for the progress
  bar and percentage text. The `0x4000` decoding was independently checked
  against executable instructions at `0x00411813` onward.

| Byte | `0x4000` status event | `0x6000` level event |
| --- | --- | --- |
| 0 | Report ID `03` | Report ID `03` |
| 1–2 | `00 40` | `00 60` |
| 3 | Awake flag: nonzero = awake | Level 1–10 |
| 4 | Level 1–10 | `00` |

Thus the captured `03 00 40 01 0a` means awake, 100%. Only this full-battery
FA60 example has capture evidence; other percentages, asleep events and
`0x6000` decoding are based on vendor code and offline tests. Invalid levels
are unknown, never silently clamped or displayed as 0%. An awake/asleep event
can still be useful when its battery byte is invalid.

## Transport and lifecycle

Windows metadata identifies the monitoring collection as Usage Page `0x000a`,
Usage `0x0000`, `MI_02/Col03`, maximum input report length 5, for both known
PIDs. It is separate from the configuration collection (`0x000b:0x0000`,
`Col04`). The service revalidates the selected configuration interface and
matches its companion using the same PID, USB interface and parent identity.
It rejects ambiguous matches. Linux can expose both collections on the same
hidraw path; this route still needs a hardware test.

The listener uses one-second read timeouts to observe cancellation while idle.
The HID adapter handles these timeouts synchronously and returns an idle result;
they do not fault the background read task or indicate a disconnected mouse.
This also keeps expected idle timeouts inside a user-code exception handler when
debugging with Visual Studio's Just My Code. A debugger configured to break on
all thrown `TimeoutException` instances can still stop at the library's throw.
Switching devices or refreshing cancels the previous listener; late events
cannot overwrite the new selection. A read failure clears the displayed level.
Battery listening does not disable lighting controls. No charging state is
inferred from PID or connection presence.

## Manual test

1. Close the vendor application, start the desktop app with
   `dotnet run --project src/Rapture.Desktop`, and select the intended mouse.
2. Wake or move the mouse. Check the battery text beneath the device selector
   against the vendor application's level, opening the vendor app separately
   if needed. Expect multiples of 10%, not single-percent precision.
3. Use **Refresh devices** and verify that the level returns after a report.
   If both FA60 and FA61 are available, test each selection independently.
4. Let the mouse sleep, then wake it. Observe the asleep indication if the device
   emits it. Unplug the selected receiver/cable and check that monitoring errors
   do not leave a stale battery percentage; reconnect and refresh.
5. Test the read-only CLI with
   `dotnet run --project src/Rapture.Cli -- battery`. With multiple interfaces,
   append the exact path printed by `list`, quoted as one argument. The command
   waits up to 10 seconds for a valid level; wake the mouse if it times out.

No live mouse read or write was performed for this change. Build and automated
tests validate implementation behavior, not hardware operation or battery accuracy.
