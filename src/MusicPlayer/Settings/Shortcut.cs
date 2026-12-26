using System.Runtime.InteropServices;
using MusicPlayer.Localization;
using Windows.System;

namespace MusicPlayer.Settings;

/// <summary>단축키 하나. 기본값(Key가 None)은 지정하지 않은 상태.</summary>
public readonly record struct Shortcut(VirtualKey Key, VirtualKeyModifiers Modifiers = VirtualKeyModifiers.None)
{
    /// <summary>화면에 보일 이름. 예: Ctrl + →</summary>
    public override string ToString()
    {
        if (Key == VirtualKey.None) return Strings.NoShortcut;
        string text = "";
        if (Modifiers.HasFlag(VirtualKeyModifiers.Control)) text += "Ctrl + ";
        if (Modifiers.HasFlag(VirtualKeyModifiers.Menu)) text += "Alt + ";
        if (Modifiers.HasFlag(VirtualKeyModifiers.Shift)) text += "Shift + ";
        return text + KeyName();
    }

    private string KeyName() => Key switch
    {
        VirtualKey.Left => "←",
        VirtualKey.Right => "→",
        VirtualKey.Up => "↑",
        VirtualKey.Down => "↓",
        VirtualKey.Back => "Backspace",
        VirtualKey.PageUp => "Page Up",
        VirtualKey.PageDown => "Page Down",
        >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9 => Strings.NumberPad($"{Key - VirtualKey.NumberPad0}"),
        VirtualKey.Multiply => Strings.NumberPad("*"),
        VirtualKey.Add => Strings.NumberPad("+"),
        VirtualKey.Subtract => Strings.NumberPad("-"),
        VirtualKey.Decimal => Strings.NumberPad("."),
        VirtualKey.Divide => Strings.NumberPad("/"),
        // 글자·숫자·기호 키는 찍히는 글자, 나머지는 키 이름
        _ => (char)(MapVirtualKey((uint)Key, 2) & 0xFFFF) is > ' ' and var c ? c.ToString() : Key.ToString(),
    };

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")] private static extern uint MapVirtualKey(uint code, uint type);
}
