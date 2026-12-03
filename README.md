# Rapture Cobra configuration software research

Research toward an independent, open source configuration application for the
Rapture Cobra mouse on Windows and Linux.

The initial hardware target is **Rapture COBRA STEALTH, black**, Alza order code
**RPTGM003d**. See the
[hardware record](docs/hardware.md). Connected USB identities and configuration
collections match the application.
The first supplied USB capture now confirms the vendor's lighting report and
preliminary report sequence on `fa60`; independent replay remains to be tested.

An initial Avalonia application and a companion CLI now implement color selection
for profile 1 in Breathing mode on the captured FA60 connection. Packet tests,
Windows builds, and read-only device discovery pass. UI behavior, independent
color changes, Linux operation, and reconnect persistence still need validation.

## Run

Requires the .NET 11 SDK.

```powershell
dotnet run --project src/Rapture.Desktop
```

Select the detected FA60 mouse, choose a color, and click **Apply color**. The
application discovers devices on startup and sends settings only on Apply.
See [application usage and development](docs/application.md) for CLI commands,
Linux permissions, project structure, testing, and current limits.

## Research

- [Research findings and development options](docs/research.md)
- [Exact hardware target](docs/hardware.md)
- [Next steps and first hardware milestone](docs/next-steps.md)
- [Application usage and development](docs/application.md)
- [First captured color-change sequence](docs/capture-mouse-2026-12-03.md)
- [Analysis workflow and next steps](docs/reverse-engineering.md)
- [Initial protocol observations](docs/protocol.md)
- [Ghidra analysis runner](tools/reverse-engineering/Analyze-Cobra.ps1)
- [Ghidra evidence exporter](tools/reverse-engineering/ExportCobraAnalysis.java)
- [Read-only Windows HID inspector](tools/reverse-engineering/Inspect-CobraHid.py)
- [Offline capture analyzer](tools/reverse-engineering/Analyze-CobraCapture.py)

Generated Ghidra projects, decompiled proprietary code, caches, and local machine
notes belong in `local-analysis/`, which is ignored by Git. The installed vendor
application is read directly; it is not copied into the source tree or executed by
the analysis scripts. `.local-analysis/` is also excluded for local diagnostics.
Raw capture files are ignored throughout the repository.

The protocol notes contain configuration payload examples and binary fingerprints,
not vendor executables or decompiled implementation files. A project license has
not yet been selected.
