# Next steps

Updated: 2026-12-03.

## Completed prerequisite: identify the configuration interfaces

Both USB IDs recovered from the vendor application were observed connected. Windows HID
collection metadata confirms the expected configuration and monitoring usages.
See [the hardware record](hardware.md). Read-only collection inspection
confirmed these capabilities without sending reports.

The first USBPcap recording is
[analyzed](capture-mouse-2026-12-03.md). It contains two accepted
lighting updates on `fa60`, each preceded by a four-byte report and about 415 ms
delay. Further recordings require USBPcap and Wireshark on the capture machine.

## Completed: first lighting capture

The recorded colors are `#FFB400` and `#FFFF00`. Both lighting payloads match
the decompiled builder. No additional target-device control commands follow
them during the recording. The physical connection mode was not established.
See the capture report
for exact frames, packet bytes, timing, and remaining limitations.

## Further capture checklist

1. Identify the physical wired and receiver PID mapping by disconnecting one
   connection at a time and repeating the metadata inspection. Restore the
   intended test connection afterwards.
2. Record the current lighting setting and choose one reproducible change in
   the official app. Prefer one parameter, such as a color in a fixed mode,
   while leaving the profile, DPI, buttons, and macros unchanged.
3. Configure USBPcap/Wireshark to capture the target mouse's USB device traffic
   on the relevant root hub. Keep captures in `local-analysis/captures/`.
4. Capture a baseline, make the single change in the official application, and
   stop the capture. Record the connection type, before/after values, and
   whether an Apply action was used alongside the capture.
5. Compare the outgoing HID feature report with the lighting builder at
   `Config.exe` address `0x00411d00`: tentative report ID `0x05`, 13 bytes.
   Check for additional initialization, save, acknowledgement, padding, or
   timing requirements. A matching initial header alone is insufficient.
6. Repeat with a second known value to distinguish field encoding from constants.

The capture should establish effect IDs, color order, speed/brightness encoding,
profile selection, and whether the software sends further commit commands.

## Implemented: first lighting application

The project has a shared protocol library, HidSharp transport, desktop color picker, CLI,
and passing protocol/sequence and view-model tests. Commands and mutable
view-bound properties use CommunityToolkit.Mvvm generators. All C# types are in separate files.
Read-only Windows discovery finds the captured FA60 configuration collection.
See [application usage](application.md) for run commands and current limits.

UI behavior and independent lighting updates still need hardware validation.

## Next validation milestone

Battery monitoring is implemented in the desktop app and CLI, with 54 total
automated tests passing. The original capture already contains 100% battery
events; the vendor handler establishes 10% steps and awake/asleep reporting.
See [battery monitoring](battery.md) for evidence and the manual test checklist.
Live monitoring, FA61 and Linux still need hardware validation by the user.

Test Apply color in the desktop app on FA60 and verify the physical result.
The implementation preserves the ID `0x0c` report before ID `0x05` and the
vendor delays, with offline tests against both captured colors. Check app-exit
and reconnect persistence, then Linux and the FA61 route separately. Protocol
encoding is separate from HID transport and UI.

The chosen starter stack is C#/.NET 11, Avalonia 12.2.1, and HidSharp 2.6.4.
DPI, buttons, and macro support follow the same capture/decode/validate workflow
after the initial lighting proof.
