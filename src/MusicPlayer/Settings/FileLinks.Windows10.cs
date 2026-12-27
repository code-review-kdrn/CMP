using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace MusicPlayer.Settings;

/// <summary>
/// 윈도우 10용. '앱별 기본값 설정'에서 CMP의 화면을 열어 두고, 형식마다 눌러서 나오는 앱 목록에서 CMP를 고른다.
/// 이 화면의 버튼은 UI 자동화의 '누르기'를 무시하므로 Enter를 보낸다.
/// </summary>
public static partial class FileLinks
{
    private const string PageOn10 = "SystemSettings_DefaultApps_DefaultAppsList_";

    /// <summary>윈도우 설정에서 CMP가 여는 형식들이 나오는 화면으로 간다. 찾지 못하면 빈 값.</summary>
    private static HWND OpenPageOn10(IUIAutomation ui)
    {
        HWND frame = default;
        var apps = WaitFor(10, () =>
        {
            foreach (var window in Windows(FrameClass))
            {
                if (Find(ui, ui.ElementFromHandle(window), "SettingsPageAppsDefaultsDefaultAppsListView_HyperlinkButton") is not { } found) continue;
                frame = window;
                return found;
            }
            return null;
        });
        if (apps is null || !Press(frame, apps)) return default;

        var manage = WaitFor(10, () =>
        {
            var page = ui.ElementFromHandle(frame);
            if (Find(ui, page, $"{PageOn10}{AppId}_Button") is { } found) return found;
            if (Find(ui, page, PageOn10 + "ListView") is not { } list) return null;
            foreach (var item in All(ui, list, UIA_CONTROLTYPE_ID.UIA_ListItemControlTypeId))
                if (IsThisApp(item.CurrentName.ToString())) Pattern<IUIAutomationExpandCollapsePattern>(item, UIA_PATTERN_ID.UIA_ExpandCollapsePatternId).Expand();    // 펼쳐야 '관리' 버튼이 생긴다
            return null;
        });
        return manage is not null && Press(frame, manage) ? frame : default;
    }

    private static bool LinkOn10(IUIAutomation ui, string format, HWND frame)
    {
        string id = $"{PageOn10}{AppId}_{format}_Button";
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (!PInvoke.IsWindowVisible(frame)) return false;      // 도중에 설정 창을 닫았다
            try
            {
                if (attempt > 0 && Chooser(ui, frame) is not null && PInvoke.GetForegroundWindow() == frame) SendKey(VIRTUAL_KEY.VK_ESCAPE);
                var row = WaitFor(5, () => Find(ui, ui.ElementFromHandle(frame), id));
                if (row is null) return false;
                if (Press(frame, row)
                    && WaitFor(3, () => Chooser(ui, frame) is { } list ? All(ui, list, UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId).FirstOrDefault(b => IsThisApp(b.CurrentName.ToString())) : null) is { } app
                    && Press(frame, app)
                    && WaitFor(3, () => IsLinked(format) ? "" : null) is not null
                    && WaitFor(3, () => Chooser(ui, frame) is null ? "" : null) is not null) return true;
            }
            catch (COMException) { }                    // 화면이 바뀌는 중이라 요소가 사라졌으면 다시 한다
            if (IsLinked(format)) return true;
            Thread.Sleep(500);
        }
        return false;
    }

    private static IUIAutomationElement? Chooser(IUIAutomation ui, HWND frame) => Find(ui, ui.ElementFromHandle(frame), "DefaultAppsFlyoutPresenter");

    /// <summary>버튼에 Enter를 보낸다. 다른 창에 입력되지 않게, 설정 창이 앞에 있고 그 버튼이 키를 받을 때만 보낸다.</summary>
    private static bool Press(HWND frame, IUIAutomationElement button)
    {
        var ready = WaitFor(3, () =>
        {
            if (PInvoke.GetForegroundWindow() == frame && button.CurrentHasKeyboardFocus) return "";
            Pattern<IUIAutomationScrollItemPattern>(button, UIA_PATTERN_ID.UIA_ScrollItemPatternId).ScrollIntoView();
            PInvoke.SetForegroundWindow(frame);
            button.SetFocus();
            return null;
        });
        if (ready is null) return false;
        SendKey(VIRTUAL_KEY.VK_RETURN);
        return true;
    }

    private static void SendKey(VIRTUAL_KEY key)
    {
        INPUT Key(KEYBD_EVENT_FLAGS flags) => new() { type = INPUT_TYPE.INPUT_KEYBOARD, Anonymous = { ki = new() { wVk = key, dwFlags = flags } } };
        PInvoke.SendInput([Key(0), Key(KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP)], Marshal.SizeOf<INPUT>());
    }
}
