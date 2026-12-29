using Rapture.Core;
using Rapture.Hid;

namespace Rapture.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            Console.WriteLine("Rapture Cobra tools");
            Console.WriteLine("  list                       Inspect configuration interfaces (read-only)");
            Console.WriteLine("  battery [device-path]      Read battery level (up to 10 seconds, read-only)");
            Console.WriteLine("  switch-profile N [device-path]  Switch one FA60 device to profile 1–5");
            Console.WriteLine("  preview HEX                Print profile 1 / Breathing reports (offline)");
            Console.WriteLine("  apply HEX [device-path]    Send the lighting sequence to one FA60 device");
            return 0;
        }

        try
        {
            if (args[0] == "list" && args.Length == 1)
            {
                CobraDiscovery result = await new HidCobraDeviceService().DiscoverAsync();
                foreach (CobraDeviceInfo device in result.Devices)
                {
                    Console.WriteLine($"{device.DisplayName} · {device.SupportDescription}");
                    Console.WriteLine($"  version={device.DeviceVersion:X4}; max feature bytes={device.MaxFeatureReportLength}");
                    Console.WriteLine($"  {device.DevicePath}");
                }
                foreach (string warning in result.Warnings)
                {
                    Console.Error.WriteLine(warning);
                }
                if (result.Devices.Count == 0)
                {
                    Console.WriteLine("No Cobra configuration interfaces found.");
                }
                return result.Warnings.Count > 0 ? 1 : 0;
            }

            if (args[0] == "battery" && args.Length is 1 or 2)
            {
                HidCobraDeviceService service = new HidCobraDeviceService();
                CobraDiscovery result = await service.DiscoverAsync();
                CobraDeviceInfo[] candidates = result.Devices.Where(d => args.Length == 1 ||
                    string.Equals(d.DevicePath, args[1], StringComparison.Ordinal)).ToArray();
                if (candidates.Length != 1)
                {
                    throw new InvalidOperationException("Select exactly one device. Use list to inspect device paths.");
                }

                using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
                try
                {
                    await foreach (CobraBatteryStatus update in service.WatchBatteryAsync(candidates[0], timeout.Token))
                    {
                        if (update.Percentage is int percentage)
                        {
                            Console.WriteLine($"Battery: {percentage}%" + (update.IsAwake == false ? " · Asleep" : ""));
                            return 0;
                        }
                    }
                }
                catch (OperationCanceledException) when (timeout.IsCancellationRequested)
                {
                    throw new TimeoutException("No battery level received within 10 seconds. Wake the mouse and try again.");
                }

                throw new IOException("The battery monitor stopped before receiving a battery level.");
            }

            if (args[0] == "switch-profile" && args.Length is 2 or 3)
            {
                if (!int.TryParse(args[1], out int profile) ||
                    profile is < CobraLightingSettings.MinimumProfile or > CobraLightingSettings.MaximumProfile)
                {
                    throw new ArgumentException("Supply a profile number from 1 to 5.");
                }

                HidCobraDeviceService service = new HidCobraDeviceService();
                CobraDiscovery result = await service.DiscoverAsync();
                CobraDeviceInfo[] candidates = result.Devices.Where(d => d.SupportsProfileSwitch &&
                    (args.Length == 2 || string.Equals(d.DevicePath, args[2], StringComparison.Ordinal))).ToArray();
                if (candidates.Length != 1)
                {
                    throw new InvalidOperationException("Select exactly one supported device. Use list to inspect device paths.");
                }

                await service.SwitchProfileAsync(candidates[0], profile);
                return 0;
            }

            if (args.Length < 2 || !RgbColor.TryParse(args[1], out RgbColor color))
            {
                throw new ArgumentException("Supply a six-digit RGB color, such as FFB400.");
            }

            if (args[0] == "preview" && args.Length == 2)
            {
                Console.WriteLine(Convert.ToHexString(CobraLightingProtocol.CreatePreparationReport()));
                Console.WriteLine($"Wait {CobraLightingProtocol.ReportDelay.TotalMilliseconds} ms");
                Console.WriteLine(Convert.ToHexString(CobraLightingProtocol.CreateLightingReport(color)));
                return 0;
            }

            if (args[0] == "apply" && args.Length is 2 or 3)
            {
                HidCobraDeviceService service = new HidCobraDeviceService();
                CobraDiscovery result = await service.DiscoverAsync();
                CobraDeviceInfo[] candidates = result.Devices.Where(d => d.SupportsCapturedLighting &&
                    (args.Length == 2 || string.Equals(d.DevicePath, args[2], StringComparison.Ordinal))).ToArray();
                if (candidates.Length != 1)
                {
                    throw new InvalidOperationException("Select exactly one supported device. Use list to inspect device paths.");
                }
                await service.ApplyColorAsync(candidates[0], color);
                Console.WriteLine($"Sent {color} to profile 1 in Breathing mode. Verify the mouse's color.");
                return 0;
            }

            throw new ArgumentException("Unknown command or arguments. Run with --help for usage.");
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }
}
