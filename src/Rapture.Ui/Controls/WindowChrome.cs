using Avalonia.Controls;

namespace Rapture.Ui.Controls;

// Turns on the custom caption that AppTitleBar draws. Only on Windows: other platforms keep their
// native decorations, and AppTitleBar then hides its caption buttons.
public static class WindowChrome
{
    public static void UseCustomTitleBar(Window window)
    {
        if (OperatingSystem.IsWindows())
        {
            window.WindowDecorations = WindowDecorations.BorderOnly;
            window.ExtendClientAreaToDecorationsHint = true;
        }
    }
}
