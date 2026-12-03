using Avalonia.Media;
using Avalonia.Media.Immutable;
using Rapture.Core;

namespace Rapture.Desktop.ViewModels;

// A preset lighting color. Hex is the value sent to the mouse when the preset is applied.
public sealed record ColorPresetOption(string Name, string Hex)
{
    public IBrush Brush
    {
        get
        {
            RgbColor.TryParse(Hex, out RgbColor color);
            return new ImmutableSolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue));
        }
    }
}
