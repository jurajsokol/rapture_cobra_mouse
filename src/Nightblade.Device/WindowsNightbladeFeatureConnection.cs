using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Nightblade.Device;

[SupportedOSPlatform("windows")]
internal sealed class WindowsNightbladeFeatureConnection : INightbladeFeatureConnection
{
    private readonly SafeFileHandle handle;

    public WindowsNightbladeFeatureConnection(string devicePath)
    {
        // Windows reserves generic read/write access to the keyboard collection.
        // Feature reports work on the same collection through a query handle.
        handle = CreateFile(devicePath, 0, FileShare.ReadWrite, IntPtr.Zero,
            FileMode.Open, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            Win32Exception error = new(Marshal.GetLastPInvokeError());
            handle.Dispose();
            throw new IOException($"Could not open the GK600 HID collection. {error.Message}", error);
        }
    }

    public void SetFeature(byte[] report)
    {
        if (SetFeatureReport(handle, report, report.Length) == 0)
        {
            Win32Exception error = new(Marshal.GetLastPInvokeError());
            throw new IOException($"Could not send the GK600 feature report. {error.Message}", error);
        }
    }

    public void GetFeature(byte[] report)
    {
        if (GetFeatureReport(handle, report, report.Length) == 0)
        {
            Win32Exception error = new(Marshal.GetLastPInvokeError());
            throw new IOException($"Could not read the GK600 feature report. {error.Message}", error);
        }
    }

    public void Dispose() => handle.Dispose();

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode,
        ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, FileShare shareMode,
        IntPtr securityAttributes, FileMode creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("hid.dll", EntryPoint = "HidD_SetFeature", ExactSpelling = true, SetLastError = true)]
    private static extern byte SetFeatureReport(SafeFileHandle device, byte[] report, int reportLength);

    [DllImport("hid.dll", EntryPoint = "HidD_GetFeature", ExactSpelling = true, SetLastError = true)]
    private static extern byte GetFeatureReport(SafeFileHandle device, [In, Out] byte[] report, int reportLength);
}
