using System;
using System.IO;
using System.Text.Json;
using Avalonia.Platform;

namespace Nightblade.Controls;

internal sealed record KeyboardLayout(double[] ViewBox, KeyboardKey[] Keys)
{
    public static KeyboardLayout Default { get; } = Load();

    private static KeyboardLayout Load()
    {
        using Stream asset = AssetLoader.Open(new Uri("avares://Nightblade/Assets/keyboard-keys.json"));
        return JsonSerializer.Deserialize<KeyboardLayout>(asset, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("The Nightblade keyboard layout is missing.");
    }
}
