using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nightblade.Device;

internal sealed class WindowsHighResolutionTimer : WaitHandle
{
    private const uint HighResolution = 0x00000002;
    private const uint ModifyAndWait = 0x00100002;

    private WindowsHighResolutionTimer(SafeWaitHandle handle)
    {
        SafeWaitHandle = handle;
    }

    public static WindowsHighResolutionTimer? TryCreate()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134))
        {
            return null;
        }

        SafeWaitHandle handle = CreateWaitableTimerEx(IntPtr.Zero, IntPtr.Zero, HighResolution, ModifyAndWait);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        return new WindowsHighResolutionTimer(handle);
    }

    public bool TryWait(int milliseconds)
    {
        long dueTime = -milliseconds * TimeSpan.TicksPerMillisecond;
        return SetWaitableTimer(SafeWaitHandle, in dueTime, 0, IntPtr.Zero, IntPtr.Zero, false) && WaitOne();
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", ExactSpelling = true)]
    private static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, IntPtr name, uint flags, uint access);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, in long dueTime, int period,
        IntPtr completion, IntPtr state, [MarshalAs(UnmanagedType.Bool)] bool resume);
}
