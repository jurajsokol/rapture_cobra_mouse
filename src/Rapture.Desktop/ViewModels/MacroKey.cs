using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Input;

namespace Rapture.Desktop.ViewModels;

public sealed record MacroKey(byte Code, string Name)
{
    public static IReadOnlyList<MacroKey> Keys { get; } = BuildKeys();

    public static MacroKey? Find(PhysicalKey key) => Keys.FirstOrDefault(item => item.Name == key.ToString());

    private static List<MacroKey> BuildKeys()
    {
        List<MacroKey> keys = [];
        Add(0x04, "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z");
        Add(0x1e, "Digit1 Digit2 Digit3 Digit4 Digit5 Digit6 Digit7 Digit8 Digit9 Digit0");
        Add(0x28, "Enter Escape Backspace Tab Space Minus Equal BracketLeft BracketRight Backslash NonUSHash Semicolon Quote Backquote Comma Period Slash CapsLock");
        Add(0x3a, "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12");
        Add(0x46, "PrintScreen ScrollLock Pause Insert Home PageUp Delete End PageDown ArrowRight ArrowLeft ArrowDown ArrowUp");
        Add(0x53, "NumLock NumPadDivide NumPadMultiply NumPadSubtract NumPadAdd NumPadEnter NumPad1 NumPad2 NumPad3 NumPad4 NumPad5 NumPad6 NumPad7 NumPad8 NumPad9 NumPad0 NumPadDecimal IntlBackslash ContextMenu Power NumPadEqual");
        Add(0x68, "F13 F14 F15 F16 F17 F18 F19 F20 F21 F22 F23 F24");
        Add(0xe0, "ControlLeft ShiftLeft AltLeft MetaLeft ControlRight ShiftRight AltRight MetaRight");
        Add(0xf1, "MouseLeft MouseRight MouseMiddle MouseForward MouseBack");
        return keys;

        void Add(byte code, string names)
        {
            foreach (string name in names.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                keys.Add(new(code++, name));
            }
        }
    }
}
