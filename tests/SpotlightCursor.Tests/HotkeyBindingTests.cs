using System.Windows.Input;
using SpotlightCursor.Models;
using SpotlightCursor.Native;
using Xunit;

namespace SpotlightCursor.Tests;

public class HotkeyBindingTests
{
    [Fact]
    public void ToDisplayString_FormatsModifiersAndKey()
    {
        var hk = new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.H);
        Assert.True(hk.IsValid);
        Assert.Equal("Ctrl + Alt + H", hk.ToDisplayString());

        var num = new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Shift, Key.D2);
        Assert.Equal("Ctrl + Shift + 2", num.ToDisplayString());

        var empty = new HotkeyBinding(ModifierKeys.None, Key.None);
        Assert.False(empty.IsValid);
        Assert.Equal("Sin asignar", empty.ToDisplayString());
    }

    [Fact]
    public void ToWin32Modifiers_IncludesNoRepeatAndSelectedFlags()
    {
        var hk = new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Alt, Key.S);
        uint flags = hk.ToWin32Modifiers();
        Assert.True((flags & Win32Constants.MOD_CONTROL) != 0);
        Assert.True((flags & Win32Constants.MOD_ALT) != 0);
        Assert.True((flags & Win32Constants.MOD_NOREPEAT) != 0);
        Assert.Equal((uint)'S', hk.ToVirtualKey());
    }
}
