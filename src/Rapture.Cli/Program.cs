using Rapture.Core;
using Rapture.Hid;

namespace Rapture.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            Console.WriteLine("Rapture Cobra lighting tools");
            Console.WriteLine("  list                       Inspect configuration interfaces (read-only)");
            Console.WriteLine("  preview HEX                Print profile 1 / Breathing reports (offline)");
            Console.WriteLine("  apply HEX [device-path]    Send the lighting sequence to one FA60 device");
            return 0;
        }

        try
        {
            if (args[0] == "list" && args.Length == 1)
            {
                CobraDiscovery result = await new HidCobraDeviceService().DiscoverAsync();
                foreach (var device in result.Devices)
                {
                    Console.WriteLine($"{device.DisplayName} · {device.SupportDescription}");
                    Console.WriteLine($"  version={device.DeviceVersion:X4}; max feature bytes={device.MaxFeatureReportLength}");
                    Console.WriteLine($"  {device.DevicePath}");
                }
                foreach (string warning in result.Warnings) Console.Error.WriteLine(warning);
                if (result.Devices.Count == 0) Console.WriteLine("No Cobra configuration interfaces found.");
                return result.Warnings.Count > 0 ? 1 : 0;
            }

            if (args.Length < 2 || !RgbColor.TryParse(args[1], out RgbColor color))
                throw new ArgumentException("Supply a six-digit RGB color, such as FFB400.");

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
                    throw new InvalidOperationException("Select exactly one supported device. Use list to inspect device paths.");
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
