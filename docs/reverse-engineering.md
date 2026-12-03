# Reverse engineering workflow

## Local tools

The analysis workflow was verified with Ghidra 12.2 PUBLIC and JDK 25.
Check your Ghidra installation's `application.properties` for its Java
requirements. The runner launches its selected JDK directly without changing
global environment variables or the Ghidra installation.

Set `-GhidraDirectory`, `-JdkDirectory`, and `-ApplicationDirectory` to your own
installations. Default examples in the runner may not match your machine.

## Run static analysis

From the project directory in PowerShell:

```powershell
& .\tools\reverse-engineering\Analyze-Cobra.ps1
```

Override `-GhidraDirectory`, `-JdkDirectory`, or `-ApplicationDirectory` as needed.
The script imports `Config.exe` and one copy of the identical HID DLLs into a
Ghidra project named `Cobra`. It analyzes them and exports function lists, string
references, symbols, and decompiled functions. It does not execute the vendor
application, load its DLLs into a running process, or communicate with the mouse.

Ghidra's standard JVM options are read from its installed `launch.properties`.
Settings, cache, temporary files, logs, project data, and exported evidence are
directed into the ignored `local-analysis/` directory.

Ghidra rejects project location path elements beginning with a dot. That is why
the working directory is named `local-analysis/`, rather than `.local-analysis/`.

For subsequent exports of an existing project:

```powershell
& .\tools\reverse-engineering\Analyze-Cobra.ps1 -ExportExisting
```

This uses `-process -noanalysis -readOnly` to preserve the saved project while
refreshing exported text. It replaces the existing text exports. Close the
project in Ghidra's GUI before running headless analysis. A fresh import refuses
to overwrite an existing project.

## Evidence locations

- `local-analysis/projects/Cobra.gpr`: Ghidra project entry point.
- `local-analysis/exports/Config.exe/`: executable analysis.
- `local-analysis/exports/hiddriver_1.dll/`: HID transport analysis.
- `local-analysis/analysis.log`: analyzer log.
- `local-analysis/scripts.log`: exporter log.

Treat the decompiler's output as approximate pseudocode. Inferred types and
function boundaries can be wrong. Check important conclusions against the
instructions and, later, real USB traffic. Keep protocol specifications and new
implementation code separate from recovered vendor implementation and assets.

## Analyze a USB capture

Provide a local recording containing a Cobra device descriptor:

```powershell
python .\tools\reverse-engineering\Analyze-CobraCapture.py .\local-analysis\captures\input.pcapng
```

The analyzer copies the recording into its ignored output directory, resolves
the target from its VID/PID, and exports configuration reports and a filtered
capture. Treat recordings, descriptor dumps, logs, notes, and generated outputs
as private working data. Public findings can include the minimal configuration
payloads needed to reproduce a result.

## Investigation sequence

1. Trace the HID DLL exports, especially `SetFeature`, `GetFeature`,
   `Open_FeatureDevice`, and `Set_VIDPID`.
2. Locate `Config.exe` references to `SetFeature`, `GetFeature`, and DLL names;
   trace dynamic import pointers to callers.
3. Identify device matching and feature-report size and ID handling.
4. Trace DPI and lighting controls, using XML control names as search clues.
5. Recover packet construction and any checksum or commit sequence.
6. Confirm the exact mouse and receiver descriptors on the host.
7. Capture one controlled change at a time with USBPcap/Wireshark: lighting
   first, then DPI, then buttons, then macros. Record before/after values and
   connection type alongside each capture.
8. Implement a minimal command-line proof that reproduces an understood setting.
9. Verify both Windows and Linux access and whether settings persist.
10. Build the GUI once transport and initial commands are demonstrated.

Recommended first milestone: detect the device and change one lighting setting
on both Windows and Linux. No kernel driver or firmware replacement is currently
planned; the transport evidence points toward normal HID communication.

## Current checkpoint

The first import and export completed successfully for both binaries. Read
[protocol observations](protocol.md) for recovered device IDs, report sizes,
and the code addresses to resume from. Subsequent read-only hardware inspection
confirmed both USB identities and the expected HID collections; see
[hardware.md](hardware.md). The
[first USB capture](capture-mouse-2026-12-03.md); its lighting reports match the
decompiled code. This project has not yet sent settings independently.

Verification on 2026-12-03:

- Fresh Ghidra import, analysis, project save, and Java exporter completed.
- `-ExportExisting` completed successfully for both saved programs in read-only
  mode, exercising the reusable runner without reimporting.
- All eight expected export files exist. The exporter produced 523 executable
  functions and 134 HID DLL functions, with no reported decompilation failures.
  The warning at `0x0040a020` remains a limit on interpretation.
- LLVM disassembly independently confirmed the device-ID call arguments and
  the five report headers and send lengths. The focused listings are stored in
  `local-analysis/device-initialization.asm` and
  `local-analysis/packet-builders.asm`.
- Relative documentation links were checked.
