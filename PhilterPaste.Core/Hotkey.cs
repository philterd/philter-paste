using System.Text.Json.Serialization;

namespace PhilterPaste.Core;

/// <summary>Modifier keys of a hotkey. The values are Win32's <c>MOD_*</c> flags.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Windows = 0x8,
}

/// <summary>A system-wide keyboard shortcut: modifiers plus one Win32 virtual key.</summary>
public sealed record Hotkey(HotkeyModifiers Modifiers, int VirtualKey)
{
    /// <summary>Ctrl+Shift+R.</summary>
    public static Hotkey Default { get; } = new(HotkeyModifiers.Control | HotkeyModifiers.Shift, 0x52);

    /// <summary>
    /// True if this can be a hotkey: one non-modifier key, with Ctrl, Alt or Windows held, so that it
    /// doesn't take over a key people type (Shift+R alone would).
    /// </summary>
    [JsonIgnore]
    public bool IsValid =>
        (Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Windows)) != 0
        && VirtualKey is > 0 and < 0xFF
        && !IsModifierKey(VirtualKey);

    /// <summary>The shortcut as people write it, e.g. "Ctrl+Shift+R".</summary>
    public override string ToString() => ModifiersText(Modifiers) + KeyName(VirtualKey);

    /// <summary>Held modifiers as people write them, ending in "+", e.g. "Ctrl+Shift+"; empty for none.</summary>
    public static string ModifiersText(HotkeyModifiers modifiers)
    {
        var text = string.Empty;
        if (modifiers.HasFlag(HotkeyModifiers.Control)) text += "Ctrl+";
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) text += "Alt+";
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) text += "Shift+";
        if (modifiers.HasFlag(HotkeyModifiers.Windows)) text += "Win+";
        return text;
    }

    /// <summary>True for Shift, Ctrl, Alt and Windows keys, left, right or either.</summary>
    public static bool IsModifierKey(int virtualKey) => virtualKey is
        0x10 or 0x11 or 0x12 // Shift, Control, Menu (Alt)
        or 0x5B or 0x5C // left and right Windows
        or >= 0xA0 and <= 0xA5; // left and right Shift, Control, Alt

    /// <summary>The name of a virtual key as shown on the keyboard.</summary>
    public static string KeyName(int virtualKey) => virtualKey switch
    {
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
        >= 0x60 and <= 0x69 => $"Num {virtualKey - 0x60}",
        >= 0x70 and <= 0x87 => $"F{virtualKey - 0x6F}",
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x13 => "Pause",
        0x1B => "Esc",
        0x20 => "Space",
        0x21 => "Page Up",
        0x22 => "Page Down",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "Left",
        0x26 => "Up",
        0x27 => "Right",
        0x28 => "Down",
        0x2C => "Print Screen",
        0x2D => "Insert",
        0x2E => "Delete",
        0x6A => "Num *",
        0x6B => "Num +",
        0x6D => "Num -",
        0x6E => "Num .",
        0x6F => "Num /",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"Key {virtualKey}",
    };
}
