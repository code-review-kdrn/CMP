using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MusicPlayer.Windowing;

/// <summary>
/// 관리자 권한으로 켰을 때 탐색기에서 끌어온 파일을 받는다. Windows는 권한이 낮은 프로그램이 높은 프로그램의 OLE 드롭 대상을 부르지 못하게 막는다.
/// 그래서 WinUI의 끌어다 놓기는 쓸 수 없고, 메시지로 오는 예전 방식(WM_DROPFILES)을 연다.
/// 이 방식은 놓은 다음에만 알려 주므로, 끄는 중인 것은 마우스 커서를 보고 알아낸다.
/// </summary>
internal static class FileDrop
{
    private const uint WM_COPYGLOBALDATA = 0x0049;      // WM_DROPFILES에 딸린 파일 목록을 다른 프로그램에서 옮겨 온다. 공개된 이름이 없다
    private static readonly TimeSpan Watching = TimeSpan.FromMilliseconds(100), Following = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan Late = TimeSpan.FromSeconds(0.3);      // 버튼을 놓고 나서 WM_DROPFILES가 올 때까지 기다려 주는 시간

    private static readonly ClearWindow.SubclassProc s_proc = OnMessage;        // GC 방지용 참조
    private static readonly DispatcherTimer s_timer = new() { Interval = Watching };
    private static HWND s_window;
    private static Action<Point?>? s_dragging;
    private static Action<string[], Point>? s_dropped;
    private static bool s_over;             // 파일을 창 위에서 끄는 중이라고 알렸다
    private static long s_held;             // 그때 버튼이 눌려 있던 마지막 시각
    private static HCURSOR s_cursor;        // 마지막으로 살펴본 커서와, 그것이 놓을 수 있다는 커서인지
    private static bool s_accepts;

    /// <summary>탐색기보다 높은 권한으로 켜졌는지. UAC를 끈 PC처럼 탐색기도 관리자 권한이면 WinUI의 끌어다 놓기가 된다.</summary>
    public static bool Needed { get; } = Environment.IsPrivilegedProcess && !IsShellElevated();

    /// <summary>창에 놓은 파일을 받기 시작한다. 자리는 모두 창 안의 화면 픽셀이다.</summary>
    /// <param name="dragging">창 위에서 파일을 끄는 동안의 자리. 놓지 않고 나가거나 그만두면 null</param>
    /// <param name="dropped">놓은 파일과 자리. 이때는 dragging에 null을 따로 알리지 않는다</param>
    public static unsafe void Accept(Window window, Action<Point?> dragging, Action<string[], Point> dropped)
    {
        (s_dragging, s_dropped) = (dragging, dropped);
        s_window = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(window);
        PInvoke.ChangeWindowMessageFilterEx(s_window, PInvoke.WM_DROPFILES, WINDOW_MESSAGE_FILTER_ACTION.MSGFLT_ALLOW, null);
        PInvoke.ChangeWindowMessageFilterEx(s_window, WM_COPYGLOBALDATA, WINDOW_MESSAGE_FILTER_ACTION.MSGFLT_ALLOW, null);
        ClearWindow.SetWindowSubclass(s_window, s_proc, 4, 0);
        PInvoke.DragAcceptFiles(s_window, true);
        s_timer.Tick += (_, _) => Watch();
        s_timer.Start();
    }

    private static unsafe nint OnMessage(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data)
    {
        if (msg != PInvoke.WM_DROPFILES) return ClearWindow.DefSubclassProc(hwnd, msg, w, l);
        var drop = (HDROP)w;
        var files = new string[PInvoke.DragQueryFile(drop, uint.MaxValue, null, 0)];
        for (uint i = 0; i < files.Length; i++)
        {
            var name = new char[PInvoke.DragQueryFile(drop, i, null, 0) + 1];
            fixed (char* p = name) files[i] = new(name, 0, (int)PInvoke.DragQueryFile(drop, i, p, (uint)name.Length));
        }
        PInvoke.DragQueryPoint(drop, out var at);
        PInvoke.DragFinish(drop);
        SetOver(false);
        s_dropped?.Invoke(files, new(at.X, at.Y));
        return 0;
    }

    private static void SetOver(bool over)
    {
        s_over = over;
        s_timer.Interval = over ? Following : Watching;
    }

    private static void Watch()
    {
        bool held = IsDown(1) || IsDown(2);     // 왼쪽, 오른쪽 버튼
        if (held && FileAt() is { } at)
        {
            if (!s_over) SetOver(true);
            s_held = Environment.TickCount64;
            s_dragging?.Invoke(at);
            return;
        }
        if (!s_over || !held && Environment.TickCount64 - s_held < Late.TotalMilliseconds) return;
        SetOver(false);
        s_dragging?.Invoke(null);
    }

    private static bool IsDown(int button) => (PInvoke.GetAsyncKeyState(button) & 0x8000) != 0;

    // 마우스가 이 창 위에 있고, 끄는 것을 여기에 놓을 수 있으면 그 자리
    private static unsafe Point? FileAt()
    {
        var info = new CURSORINFO { cbSize = (uint)sizeof(CURSORINFO) };
        if (!PInvoke.GetCursorInfo(ref info) || !Accepts(info.hCursor)) return null;
        var at = info.ptScreenPos;
        if (PInvoke.GetAncestor(PInvoke.WindowFromPoint(at), GET_ANCESTOR_FLAGS.GA_ROOT) != s_window) return null;
        PInvoke.ScreenToClient(s_window, ref at);
        return new(at.X, at.Y);
    }

    // 예전 방식으로 받는 창 위에서 파일을 끌면 OLE가 자기 커서를 보여준다. 1은 놓을 수 없음이고, 나머지는 이동, 복사, 바로 가기 등이다
    private static unsafe bool Accepts(HCURSOR cursor)
    {
        if (cursor == s_cursor) return s_accepts;
        var icon = new ICONINFOEXW { cbSize = (uint)sizeof(ICONINFOEXW) };
        if (!PInvoke.GetIconInfoEx((HICON)(nint)cursor.Value, &icon)) return false;
        PInvoke.DeleteObject((HGDIOBJ)(nint)icon.hbmMask.Value);
        PInvoke.DeleteObject((HGDIOBJ)(nint)icon.hbmColor.Value);
        s_cursor = cursor;
        return s_accepts = icon.wResID > 1 && Path.GetFileName(icon.szModName.ToString()).Equals("ole32.dll", StringComparison.OrdinalIgnoreCase);
    }

    private static unsafe bool IsShellElevated()
    {
        uint id;
        if (PInvoke.GetWindowThreadProcessId(PInvoke.GetShellWindow(), &id) == 0) return false;
        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, id);
        if (process.IsInvalid || !PInvoke.OpenProcessToken(process, TOKEN_ACCESS_MASK.TOKEN_QUERY, out var token)) return false;
        using (token)
        {
            TOKEN_ELEVATION elevation;
            return PInvoke.GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation, (uint)sizeof(TOKEN_ELEVATION), out _)
                && elevation.TokenIsElevated != 0;
        }
    }
}
