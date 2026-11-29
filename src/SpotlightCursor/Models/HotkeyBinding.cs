using System;
using System.Collections.Generic;
using System.Windows.Input;
using SpotlightCursor.Native;

namespace SpotlightCursor.Models;

public sealed class HotkeyBinding : IEquatable<HotkeyBinding>
{
    public Key Key { get; set; } = Key.None;
    public ModifierKeys Modifiers { get; set; } = ModifierKeys.None;

    public HotkeyBinding() { }

    public HotkeyBinding(ModifierKeys modifiers, Key key)
    {
        Modifiers = modifiers;
        Key = key;
    }

    public bool IsValid => Key != Key.None && Modifiers != ModifierKeys.None;

    public uint ToWin32Modifiers()
    {
        uint mod = Win32Constants.MOD_NOREPEAT;
        if (Modifiers.HasFlag(ModifierKeys.Control)) mod |= Win32Constants.MOD_CONTROL;
        if (Modifiers.HasFlag(ModifierKeys.Alt)) mod |= Win32Constants.MOD_ALT;
        if (Modifiers.HasFlag(ModifierKeys.Shift)) mod |= Win32Constants.MOD_SHIFT;
        if (Modifiers.HasFlag(ModifierKeys.Windows)) mod |= Win32Constants.MOD_WIN;
        return mod;
    }

    public uint ToVirtualKey() => (uint)KeyInterop.VirtualKeyFromKey(Key);

    public string ToDisplayString()
    {
        if (Key == Key.None) return "Sin asignar";

        var parts = new List<string>(5);
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(FormatKeyName(Key));
        return string.Join(" + ", parts);
    }

    private static string FormatKeyName(Key key)
    {
        if (key >= Key.D0 && key <= Key.D9)
        {
            return ((int)(key - Key.D0)).ToString();
        }
        return key.ToString();
    }

    public HotkeyBinding Clone() => new(Modifiers, Key);

    public bool Equals(HotkeyBinding? other) =>
        other is not null && Key == other.Key && Modifiers == other.Modifiers;

    public override bool Equals(object? obj) => Equals(obj as HotkeyBinding);

    public override int GetHashCode() => HashCode.Combine(Key, Modifiers);

    public override string ToString() => ToDisplayString();
}
