using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using MusicPlayer.Library;
using MusicPlayer.Windowing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.Shell;

namespace MusicPlayer.Settings;

/// <summary>
/// 음악 파일의 연결 프로그램을 이 플레이어로 바꾼다. 윈도우는 앱이 기본 앱을 직접 바꾸는 것을 막으므로,
/// 윈도우 설정의 기본 앱 화면을 열어 사용자가 하듯이 형식마다 CMP를 고르고 '기본값 설정'을 누른다.
/// 화면 구성이 달라져서 실패하면 설정 화면을 열어 둔 채 남은 형식을 알려준다. 여기는 윈도우 11 기준이고, 윈도우 10은 FileLinks.Windows10.cs에 있다.
/// </summary>
public static partial class FileLinks
{
    // 설치 파일(tools/setup.iss)이 등록한 이름과 같아야 한다
    internal const string AppId = "MusicPlayerPC";
    private const string AppName = "CMP";
    private const string FrameClass = "ApplicationFrameWindow", ChooserClass = "Open With";

    /// <summary>연결할 수 있는 형식 (".mp3"처럼 점 포함).</summary>
    public static string[] Formats { get; } = [.. Track.Formats];

    /// <summary>설치 파일로 설치되어 연결할 수 있는 상태인지.</summary>
    public static bool Available
    {
        get
        {
            using var apps = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications");
            return apps?.GetValue(AppId) is not null;
        }
    }

    public static bool IsLinked(string format) =>
        string.Equals(Query(format, ASSOCSTR.ASSOCSTR_PROGID), AppId + format, StringComparison.OrdinalIgnoreCase);

    /// <summary>지금 연결된 앱 이름. 없으면 빈 문자열.</summary>
    public static string CurrentApp(string format) => Query(format, ASSOCSTR.ASSOCSTR_FRIENDLYAPPNAME);

    /// <summary>형식들을 차례로 연결하고, 바꾸지 못한 형식을 돌려준다. 그동안 설정 창이 앞에 있어야 한다.</summary>
    /// <param name="linked">한 형식이 바뀔 때마다 불린다 (다른 스레드).</param>
    public static Task<string[]> LinkAsync(IEnumerable<string> formats, Action? linked = null) => Task.Run(() =>
    {
        var todo = formats.Where(f => !IsLinked(f)).ToArray();
        if (todo.Length == 0) return [];
        // 윈도우 설정 화면은 버전마다 달라 어떤 오류가 날지 다 알 수 없다. 프로그램이 꺼지지 않게 하고, 남은 형식으로 실패를 알린다
        try { LinkInSettings(todo, linked); }
        catch (Exception) { }
        return todo.Where(f => !IsLinked(f)).ToArray();
    });

    private static void LinkInSettings(string[] todo, Action? linked)
    {
        var openBefore = Windows(FrameClass).ToHashSet();
        Process.Start(new ProcessStartInfo("ms-settings:defaultapps" + (GlassWindow.IsWindows11 ? $"?registeredAppUser={AppId}" : "")) { UseShellExecute = true });
        var ui = (IUIAutomation)new CUIAutomation();
        HWND settings = GlassWindow.IsWindows11 ? default : OpenPageOn10(ui);
        if (settings.IsNull && !GlassWindow.IsWindows11) return;
        foreach (string format in todo)
        {
            if (GlassWindow.IsWindows11 ? Link(ui, format, ref settings) : LinkOn10(ui, format, settings)) linked?.Invoke();
            else if (settings.IsNull) break;        // 화면 구성이 다른 윈도우라 나머지도 안 된다
        }
        // 이번에 열린 설정 창이면 닫는다. 남은 형식이 있으면 직접 고를 수 있게 둔다
        if (todo.All(IsLinked) && !openBefore.Contains(settings)) PInvoke.PostMessage(settings, PInvoke.WM_CLOSE, default, default);
    }

    private static bool Link(IUIAutomation ui, string format, ref HWND settings)
    {
        string id = $"SystemSettings_DefaultApps_App_User_{AppId}{format}";
        string row = id + "DefaultAssociation_ButtonEntityItem", emptyRow = id + "ChooseDefault_ButtonEntityItem";     // 뒤는 연결된 앱이 없을 때
        bool openedBefore = !settings.IsNull;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                HWND frame = default;
                var button = WaitFor(openedBefore ? 3 : 10, () =>
                {
                    foreach (var window in Windows(FrameClass))
                    {
                        var page = ui.ElementFromHandle(window);
                        if ((Find(ui, page, row) ?? Find(ui, page, emptyRow)) is { } found) { frame = window; return Find(ui, found, "EntityItemButton"); }
                    }
                    return null;
                });
                if (button is null) return false;
                settings = frame;
                if (WaitFor(3, () => Windows(ChooserClass).Count == 0 ? "" : null) is null) continue;       // 앞 형식의 선택 창이 아직 닫히는 중

                Pattern<IUIAutomationScrollItemPattern>(button, UIA_PATTERN_ID.UIA_ScrollItemPatternId).ScrollIntoView();
                Thread.Sleep(200);
                PInvoke.SetForegroundWindow(frame);     // 설정 창이 앞에 있어야 앱 선택 창이 열린다
                button.SetFocus();
                Pattern<IUIAutomationInvokePattern>(button, UIA_PATTERN_ID.UIA_InvokePatternId).Invoke();
                if (Choose(ui, format) && WaitFor(3, () => IsLinked(format) ? "" : null) is not null) return true;
            }
            catch (COMException) { }                    // 화면이 바뀌는 중이라 요소가 사라졌으면 다시 한다
            foreach (var chooser in Windows(ChooserClass)) PInvoke.PostMessage(chooser, PInvoke.WM_CLOSE, default, default);
            Thread.Sleep(500);
        }
        return false;
    }

    /// <summary>앱 선택 창에서 이 플레이어를 고르고 '기본값 설정'을 누른다.</summary>
    private static bool Choose(IUIAutomation ui, string format)
    {
        IUIAutomationElement? content = null;
        var app = WaitFor(4, () =>
        {
            foreach (var window in Windows(ChooserClass))
            {
                var bridge = PInvoke.FindWindowEx(window, default, "Microsoft.UI.Content.DesktopChildSiteBridge", null);
                var site = PInvoke.FindWindowEx(bridge, default, "InputSiteWindowClass", null);
                if (bridge.IsNull || site.IsNull) continue;
                content = ui.ElementFromHandle(site);
                if (Find(ui, content, "HeaderTextBlock")?.CurrentName.ToString() is not { } header || !Mentions(header, format)) continue;      // 다른 형식의 창
                foreach (var item in All(ui, content, UIA_CONTROLTYPE_ID.UIA_ListItemControlTypeId))
                    if (IsThisApp(item.CurrentName.ToString())) return item;
            }
            return null;
        });
        if (app is null) return false;
        // 고른 것이 확인된 뒤에만 누른다. 목록이 마저 채워지면서 선택이 풀리면 다시 고른다
        var choice = Pattern<IUIAutomationSelectionItemPattern>(app, UIA_PATTERN_ID.UIA_SelectionItemPatternId);
        if (WaitFor(2, () => { if (choice.CurrentIsSelected) return ""; choice.Select(); return null; }) is null) return false;
        Thread.Sleep(200);
        if (!choice.CurrentIsSelected) return false;
        if (Find(ui, content!, "OpenWith_SingleButton") is not { } set) return false;
        Pattern<IUIAutomationInvokePattern>(set, UIA_PATTERN_ID.UIA_InvokePatternId).Invoke();
        return true;
    }

    // ------------------------------------------------------------ 도우미

    // 형식 뒤에 오는 말은 윈도우 언어마다 다르다. .m4a를 .m4ab로 잘못 보지 않게 영문자나 숫자가 이어지는지만 본다
    private static bool Mentions(string text, string format)
    {
        int at = text.IndexOf(format, StringComparison.OrdinalIgnoreCase), end = at + format.Length;
        return at >= 0 && (end == text.Length || !char.IsAsciiLetterOrDigit(text[end]));
    }

    // 뒤에 ", 신규"처럼 붙기도 하는데, 쉼표도 윈도우 언어마다 다르다
    private static bool IsThisApp(string name) =>
        name.StartsWith(AppName) && (name.Length == AppName.Length || char.IsPunctuation(name[AppName.Length]));

    private static T? WaitFor<T>(double seconds, Func<T?> probe) where T : class
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try { if (probe() is { } found) return found; }
            catch (COMException) { }        // 아직 그려지는 중
            if (clock.Elapsed.TotalSeconds > seconds) return null;
            Thread.Sleep(100);
        }
    }

    private static IUIAutomationElement? Find(IUIAutomation ui, IUIAutomationElement within, string automationId) =>
        within.FindFirst(TreeScope.TreeScope_Descendants, ui.CreatePropertyCondition(UIA_PROPERTY_ID.UIA_AutomationIdPropertyId, automationId));

    private static IEnumerable<IUIAutomationElement> All(IUIAutomation ui, IUIAutomationElement within, UIA_CONTROLTYPE_ID type)
    {
        var found = within.FindAll(TreeScope.TreeScope_Descendants, ui.CreatePropertyCondition(UIA_PROPERTY_ID.UIA_ControlTypePropertyId, (int)type));
        for (int i = 0; i < found.Length; i++) yield return found.GetElement(i);
    }

    private static T Pattern<T>(IUIAutomationElement element, UIA_PATTERN_ID id) => (T)element.GetCurrentPattern(id);

    private static List<HWND> Windows(string className)
    {
        var found = new List<HWND>();
        for (HWND w = default; !(w = PInvoke.FindWindowEx(default, w, className, null)).IsNull;) if (PInvoke.IsWindowVisible(w) || className == ChooserClass) found.Add(w);
        return found;
    }

    private static string Query(string format, ASSOCSTR what)
    {
        uint length = 260;
        Span<char> text = stackalloc char[(int)length];
        return PInvoke.AssocQueryString(ASSOCF.ASSOCF_NONE, what, format, null, text, ref length).Succeeded ? text[..((int)length - 1)].ToString() : "";
    }
}
