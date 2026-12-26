using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace MusicPlayer.Settings;

public static class ShortcutKeys
{
    /// <summary>눌린 키를 단축키로 읽는다. Ctrl만 누른 때처럼 단축키가 될 수 없으면 null.</summary>
    public static Shortcut? Read(KeyRoutedEventArgs e)
    {
        var modifiers = VirtualKeyModifiers.None;
        if (IsDown(VirtualKey.Control)) modifiers |= VirtualKeyModifiers.Control;
        if (IsDown(VirtualKey.Menu)) modifiers |= VirtualKeyModifiers.Menu;
        if (IsDown(VirtualKey.Shift)) modifiers |= VirtualKeyModifiers.Shift;
        return CanUse(e.Key, modifiers) ? new(e.Key, modifiers) : null;
    }

    private static bool CanUse(VirtualKey key, VirtualKeyModifiers modifiers) => key switch
    {
        VirtualKey.None or VirtualKey.Tab or VirtualKey.Escape => false,        // 화면 이동과 취소에 쓴다
        VirtualKey.Shift or VirtualKey.Control or VirtualKey.Menu => false,
        >= VirtualKey.LeftShift and <= VirtualKey.RightMenu => false,
        VirtualKey.LeftWindows or VirtualKey.RightWindows or VirtualKey.Application => false,
        VirtualKey.CapitalLock or VirtualKey.NumberKeyLock or VirtualKey.Scroll => false,
        >= VirtualKey.Kana and <= VirtualKey.ModeChange => false,     // 한/영, 한자
        >= (VirtualKey)173 and <= (VirtualKey)183 => false,                     // 음량·미디어 키는 Windows가 맡는다
        VirtualKey.F4 when modifiers == VirtualKeyModifiers.Menu => false,      // 창 닫기
        >= (VirtualKey)229 => false,
        _ => true,
    };

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}
