using Avalonia.Controls;

namespace Rapture.Ui.Controls;

// Uses the shared app title bar with a resizable window border.
public static class WindowChrome
{
    public static void UseCustomTitleBar(Window window)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            window.WindowDecorations = WindowDecorations.BorderOnly;
            window.ExtendClientAreaToDecorationsHint = true;
        }

        if (OperatingSystem.IsLinux())
        {
            window.Classes.Add("roundedFrame");
        }
    }
}
