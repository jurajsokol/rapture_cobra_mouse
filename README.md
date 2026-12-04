# Rapture Cobra configuration software research

Research toward an independent, open source configuration application for the
Rapture Cobra mouse on Windows and Linux.

The initial hardware target is **Rapture COBRA STEALTH, black**, Alza order code
**RPTGM003d**. See the
[hardware record](docs/hardware.md). Connected USB identities and configuration
collections match the application.
The first supplied USB capture now confirms the vendor's lighting report and
preliminary report sequence on `fa60`; independent replay remains to be tested.

The Avalonia application implements battery monitoring and lighting controls for
profiles 1–5 on the captured FA60 connection: Off, Static, Breathing, Neon, Cycle
breathing, Static (DPI), Breathing (DPI), Wave, and Marquee mixed color. Seven
modes offer eight brightness levels. Wave uses fixed brightness. The DPI modes
can cycle the palette or use the wheel color at Apply. Static (DPI) holds each displayed color
steady. Breathing (DPI) fades it in and out at one of eight speeds. Each profile retains its
own lighting selection for the current app session; Apply sends it to the selected
profile. Profiles 2–5 follow the vendor builder and still need hardware validation.
The companion CLI
retains its Breathing color command. Packet tests,
Windows builds, and read-only device discovery pass. UI behavior, independent
lighting changes, Linux operation, and reconnect persistence still need validation.

## Run

Requires the .NET 11 SDK.

```powershell
dotnet run --project src/Rapture.Desktop
```

Select the detected FA60 mouse, choose a profile and mode, adjust its color or brightness
where available, and click **Apply N changes to Profile N** in the bottom bar. Apply
sends pending lighting and performance edits from both pages to the selected profile.
It shows **No changes** and is disabled when nothing is pending. **Reset**
discards unsent edits on the current page. The application discovers devices on
startup and sends settings only on Apply. The sun/moon button switches between
dark and light themes.
Battery monitoring starts automatically for the selected mouse and listens without
sending commands. Levels are reported in 10% steps; wake the mouse if it is waiting.
See [application usage and development](docs/application.md) for CLI commands,
Linux permissions, project structure, testing, and current limits.

## Research

- [Research findings and development options](docs/research.md)
- [Exact hardware target](docs/hardware.md)
- [Next steps and first hardware milestone](docs/next-steps.md)
- [Application usage and development](docs/application.md)
- [First captured color-change sequence](docs/capture-mouse-2026-12-03.md)
- [Battery protocol and manual validation](docs/battery.md)
- [Analysis workflow and next steps](docs/reverse-engineering.md)
- [Initial protocol observations](docs/protocol.md)
- [Read-only Windows HID inspector](tools/reverse-engineering/Inspect-CobraHid.py)
- [Offline capture analyzer](tools/reverse-engineering/Analyze-CobraCapture.py)


The protocol notes contain configuration payload examples and binary fingerprints,
not vendor executables or decompiled implementation files.

## License

This project is licensed under the GNU General Public License, version 3 only
(`GPL-3.0-only`). See [LICENSE](LICENSE) for the full terms.

You may use, modify, and redistribute this software under those terms. When you
distribute the application or a modified version, you must make the corresponding
source available to recipients as required by the GPL. The software is provided
without any warranty; see the license for details.

Third-party components remain subject to their respective licenses.
