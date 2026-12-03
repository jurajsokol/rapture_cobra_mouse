# Findings and development options

Date: 2026-12-03.

## Objective

Create an independent open source alternative to the Rapture Cobra Windows
configuration application, supporting Windows and Linux. Initial feature targets
are DPI stages, lighting, and button assignments. Macros, profiles, polling rate,
and battery reporting depend on what the actual device protocol supports.

The initial hardware target is **Rapture COBRA STEALTH, black,
RPTGM003d**. See [the hardware record](hardware.md). Earlier
references to the standard Cobra product establish family context, not proof
that the Stealth revision uses an identical protocol.

## Confirmed from the installed application

Static inspection of PE headers, imports, exports, strings, and file hashes found:

| File | Observation |
| --- | --- |
| `Config.exe` | 604,672 bytes; x86 PE; no CLR directory; imports Visual C++ 2013 runtime libraries and DuiLib. Native code, not a conventional .NET assembly. |
| `hiddriver_1.dll` | 45,056 bytes; x86 PE; imports standard Windows HID and device enumeration APIs. |
| `hiddriver_2.dll` | Same size and SHA-256 as `hiddriver_1.dll`; identical contents. |
| `Hook.dll` | Exports keyboard/mouse hook functions. This establishes host input-hook functionality, but does not establish where every macro executes. |
| `res/*.xml` | Readable UI layout resources, including DPI, lighting, buttons, macros, and profiles. |
| `Data/ms_1/Config_1.data` | 164,364-byte data file; its format and role have not yet been established. |

Relevant HID DLL imports:

- `HidD_SetFeature`, `HidD_GetFeature`
- `HidD_GetAttributes`, `HidD_GetPreparsedData`, `HidP_GetCaps`
- `HidD_GetHidGuid`, `HidD_FreePreparsedData`
- SetupAPI device enumeration functions, `CreateFileA`, `ReadFile`, `WriteFile`

Relevant HID DLL exports:

`Close_DevMonitor`, `Close_FeatureDevice`, `GetFeature`, `Hid_Read`, `Hid_Write`,
`Open_DevMonitor`, `Open_FeatureDevice`, `SetFeature`, `Set_VIDPID`.

Both `SetFeature` and `GetFeature` also appear as strings in `Config.exe`, making
dynamic resolution of those exports a useful tracing target. The first Ghidra
pass confirmed both dynamic resolution and the DLLs' direct forwarding to the
Windows HID API; see [protocol observations](protocol.md).

### Binary fingerprints

| File | SHA-256 |
| --- | --- |
| `Config.exe` | `ed2382c8872427398687beb35ba8c802504909e84e61c59d233044cd40b95395` |
| `hiddriver_1.dll`, `hiddriver_2.dll` | `0a4645fda8568af469c5b02ea41cb23d8ceda77d2c3a1c4ae53717f3ef5f5e32` |
| `Hook.dll` | `f082e2a4bbca692bcdab1243a6c86f5ba13c2c9fede55a82991187764da8bae7` |

## Inferences to validate

- Standard HID feature-report APIs are a strong indication that a normal
  cross-platform HID library can replace the vendor's Windows communication DLL.
  This does not yet prove which commands the application sends.
- The native executable is a suitable target for Ghidra. ILSpy is intended for
  .NET assemblies and is not the appropriate first tool for this executable.
- The proprietary application's settings-to-packet logic may be in `Config.exe`,
  while the HID DLL handles transport. Trace the call sites to confirm this.
- Hook exports do not prove that macros require a running host application.
  Onboard execution and host execution need separate tests.

## Options

| Approach | Fit | Tradeoff |
| --- | --- | --- |
| Standalone shared library, CLI, and desktop app | Best fit for one Windows/Linux product | Maintain protocol implementation, packaging, and UI |
| Add a backend to libratbag/Piper | Existing Linux mouse configuration architecture and UI | Windows still needs a separate solution |
| Add a controller to OpenRGB | Cross-platform RGB control | Covers lighting, not a complete mouse configurator |
| WebHID configurator | Convenient browser delivery | Depends on an accessible vendor-defined collection; standard mouse collections are protected |

No verified existing Rapture Cobra backend was found during the initial web
search. This is not a comprehensive absence claim: device IDs and a possible OEM
protocol match remain to be checked. Rapture Cobra must not be confused with
Razer Cobra.

The first implementation uses C#/.NET 11, Avalonia 12.2.1, and HidSharp 2.6.4.
The protocol library is
separate from HID transport and UI, shared by desktop and CLI frontends. See
[application usage and validation](application.md). C/C++ + HIDAPI remains an
alternative implementation approach, rather than the current project stack.

## Open questions

- Hardware revision and complete physical-device descriptors for Cobra Stealth
  RPTGM003d. Both app-targeted identities, `1d57:fa60` and `1d57:fa61`, have now
  been observed connected; map them to wired/wireless connections using a
  controlled disconnect/reconnect.
- Report IDs, buffer lengths, command codes, acknowledgements, checksums,
  initialization, and any commit/save sequence.
- How DPI values, RGB effects, and button actions are encoded.
- Whether settings survive app exit, unplug/replug, and moving to another OS.
- Whether macros execute onboard or through the host application.
- Whether other branded devices use the same protocol. The sensor model alone
  is insufficient to identify a compatible configuration protocol.

The [first color-change USB capture](capture-mouse-2026-12-03.md) confirms
the vendor lighting report and its preliminary command on `fa60`. Independent
replay and persistence still need validation. Read-only Windows HID inspection
confirmed both device IDs, the expected
configuration and monitoring collections, and maximum feature report lengths
of 134 bytes (`fa60`) and 129 bytes (`fa61`). See [hardware.md](hardware.md).

## Completed Ghidra pass

Ghidra analyzed and saved both programs successfully. The exporter wrote
pseudocode for 134 non-thunk functions in the HID DLL and 523 in `Config.exe`,
along with function, string-reference, and symbol indexes. Its project and
outputs are under `local-analysis/`.

The analyzer reported a warning at executable address `0x0040a020` about an
unreadable address `0x03020100`. This does not invalidate the entire analysis,
but that function needs instruction-level review before relying on its output.
Warnings from parsing resources in dependency DLLs were also logged. No PDB
debug symbols were available. Function names and many types remain inferred.

## Sources

- [Cobra Stealth RPTGM003d product details](https://www.alza.cz/rapture-cobra-stealth-cerna-d6900117.htm)
  identifies the hardware target. Its software link leads to the
  [Czech Rapture software page](https://www.alza.cz/rapture-software-cz), which
  lists a Cobra download without a separate Stealth entry.
- [Official Rapture software downloads](https://www.alza.de/rapture-software-de)
  lists Cobra software and describes the software as Windows-only. Its Cobra
  download resolves to `https://dwn.alza.cz/manual/111498`. The installed files,
  rather than a downloaded installer, are the binary evidence for this project.
- [Alza Cobra product description](https://www.alza.cz/rapture-cobra-cerna-sleva-d7188662.htm)
  describes DPI, lighting, and macro software features. Product listings are not
  a substitute for confirming the user's exact hardware revision.
- [libratbag](https://github.com/libratbag/libratbag)
- [Piper](https://github.com/libratbag/piper)
- [OpenRGB](https://openrgb.org/)
- [HIDAPI](https://github.com/libusb/hidapi)
- [HidSharp](https://github.com/IntergatedCircuits/HidSharp)
- [Avalonia supported platforms](https://docs.avaloniaui.net/docs/supported-platforms)
- [Ghidra](https://github.com/NationalSecurityAgency/ghidra)
- [ILSpy](https://github.com/icsharpcode/ILSpy)
- [Microsoft: HidD_SetFeature](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidsdi/nf-hidsdi-hidd_setfeature)
- [Wireshark USB capture](https://wiki.wireshark.org/CaptureSetup/USB)
- [WebHID restrictions](https://developer.chrome.com/docs/capabilities/hid)
