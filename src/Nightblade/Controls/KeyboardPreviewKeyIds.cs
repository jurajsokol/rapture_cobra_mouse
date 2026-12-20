using System;
using Avalonia.Input;

namespace Nightblade.Controls;

internal static class KeyboardPreviewKeyIds
{
    public static string FromPhysicalKey(PhysicalKey key)
    {
        string name = key.ToString();
        if (key is >= PhysicalKey.Digit0 and <= PhysicalKey.Digit9)
        {
            return $"D{name[^1]}";
        }

        if (key is >= PhysicalKey.NumPad0 and <= PhysicalKey.NumPad9)
        {
            return $"Num{name[^1]}";
        }

        if (name.StartsWith("Arrow", StringComparison.Ordinal))
        {
            return name["Arrow".Length..];
        }

        return key switch
        {
            // The preview artwork uses QWERTZ labels, and PhysicalKey uses US key positions.
            PhysicalKey.Y => "Z",
            PhysicalKey.Z => "Y",
            PhysicalKey.Escape => "Esc",
            PhysicalKey.PrintScreen => "PrtSc",
            PhysicalKey.ScrollLock => "Scroll",
            PhysicalKey.Backquote => "Grave",
            PhysicalKey.BracketLeft => "LBracket",
            PhysicalKey.BracketRight => "RBracket",
            PhysicalKey.ShiftLeft => "LShift",
            PhysicalKey.ShiftRight => "RShift",
            PhysicalKey.ControlLeft => "LCtrl",
            PhysicalKey.ControlRight => "RCtrl",
            PhysicalKey.AltLeft => "LAlt",
            PhysicalKey.AltRight => "RAlt",
            PhysicalKey.MetaLeft => "LWin",
            PhysicalKey.ContextMenu => "Menu",
            PhysicalKey.NumPadDivide => "NumDivide",
            PhysicalKey.NumPadMultiply => "NumMultiply",
            PhysicalKey.NumPadSubtract => "NumMinus",
            PhysicalKey.NumPadAdd => "NumPlus",
            PhysicalKey.NumPadEnter => "NumEnter",
            PhysicalKey.NumPadDecimal => "NumDecimal",
            PhysicalKey.AudioVolumeUp => "VolUp",
            PhysicalKey.AudioVolumeDown => "VolDown",
            PhysicalKey.AudioVolumeMute => "Mute",
            PhysicalKey.LaunchApp2 => "Calc",
            _ => name
        };
    }
}
