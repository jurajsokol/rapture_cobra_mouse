# Hardware target

The initial supported hardware target is:

- **Rapture COBRA STEALTH, black**
- Alza order code: **RPTGM003d**
- [Product code link](https://www.alza.cz/kod/RPTGM003d)
- [Product detail](https://www.alza.cz/rapture-cobra-stealth-cerna-d6900117.htm)

## Published specifications

The product description lists a PixArt 3325 sensor, Kailh Silent switches,
2.4 GHz USB receiver and USB cable operation, a 900 mAh battery, eight buttons
with seven programmable, and seven RGB effects. Default DPI stages are 800,
1200, 2000, 3200, and 5000; it also advertises software adjustment up to 10000.
Those advertised settings have not been measured or validated by this project.

The listing contains inconsistencies: its generic parameter table says Omron
while the Stealth-specific description says Kailh Silent, and its polling-rate
graphic says "1000 MHz". Do not treat those generic fields as authoritative
protocol details.

## Relationship to the current analysis

The product's software link leads to the
[Rapture software page](https://www.alza.cz/rapture-software-cz), which lists
Cobra without a separate Stealth download. This supports continuing with the
installed Cobra software as the research target. It does not establish that
every Cobra revision has identical firmware or configuration commands.

## Connected-device verification, 2026-12-03

Both application targets were observed connected on Windows. `pnputil` and
the Windows HID APIs exposed 14 matching
top-level collections altogether. No input, output, or feature reports were
read or written by the inspection.

| USB identity | Reported device version | Configuration collection | Maximum feature report bytes |
| --- | --- | --- | --- |
| `1d57:fa60` | `0x1101` | Usage Page `0x000b`, Usage `0x0000`, `MI_02/Col04` | 134 |
| `1d57:fa61` | `0x1001` | Usage Page `0x000b`, Usage `0x0000`, `MI_02/Col04` | 129 |

Both identities also expose Usage Page `0x000a`, Usage `0x0000` monitoring
collections (`MI_02/Col03`) with maximum input report length 5 bytes. These
unusual collection usages match the decompiled device-selection checks.

The report lengths above are collection maxima, including the report ID byte,
not proven lengths of individual commands. A local `HidP_InitializeReportForID`
parser probe did not resolve IDs for these feature collections; this does not
mean that the reports or IDs are absent. Confirm the individual report IDs,
lengths, and payloads from vendor traffic.

Both identities were present in one snapshot, so the physical cable/receiver
mapping still needs a controlled disconnect/reconnect observation. The version
numbers are USB-reported device versions, not independently established firmware
versions or PCB revisions.

Local evidence is stored under `local-analysis/hardware/`:

- `pnputil-connected.txt`: target-only connected PnP records.
- `hid-interfaces.json`: paths, IDs, versions, usages, and report capabilities.

Reproduce the metadata check with:

```powershell
python .\tools\reverse-engineering\Inspect-CobraHid.py
```

The inspector opens handles with zero desired access and parses collection
metadata; it never loads the vendor DLLs or sends reports. Restricted execution
environments may deny device handles. The JSON output contains machine-local
device paths and should remain under the ignored analysis directory.

API references:
[HIDP_CAPS](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidpi/ns-hidpi-_hidp_caps),
[HidP_InitializeReportForID](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidpi/nf-hidpi-hidp_initializereportforid).

## Supplied USB capture

The [first capture](capture-mouse-2026-12-03.md) identifies `fa60` and shows
accepted lighting updates on interface 2. This confirms an active configuration
path. Cable versus receiver operation was not established, so that physical
mapping remains unverified.

See [next steps](next-steps.md) for controlled replay and further validation.
