using System.Runtime.InteropServices;

namespace MusicPlayer.Windowing;

/// <summary>Win32 창의 바탕을 투명하게 만들고, 창 맨 위 1px에 비치는 시스템 제목 표시줄 색을 가린다.</summary>
public static class ClearWindow
{
    private const uint WM_ERASEBKGND = 0x0014, WM_WINDOWPOSCHANGING = 0x0046, SWP_NOMOVE = 2, SWP_NOSIZE = 1;
    // GC 방지용 참조
    private static readonly SubclassProc s_proc = OnMessage, s_contentProc = OnContentMessage;

    public static void Enable(nint hwnd)
    {
        SetWindowSubclass(hwnd, s_proc, 1, 0);
        nint region = CreateRectRgn(-2, -2, -1, -1);
        var blur = new BlurBehind { Flags = 3, Enable = 1, Region = region };
        DwmEnableBlurBehindWindow(hwnd, ref blur);
        DeleteObject(region);
        InvalidateRect(hwnd, 0, true);
    }

    private static nint OnMessage(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data)
    {
        if (msg != WM_ERASEBKGND) return DefSubclassProc(hwnd, msg, w, l);
        GetClientRect(hwnd, out var rc);
        FillRect(w, ref rc, GetStockObject(4));     // 검정 = 알파 0
        return 1;
    }

    /// <summary>
    /// WinUI는 UI 영역을 창 위에서 1px 아래에 두는데, 그 틈으로 시스템 제목 표시줄 색이 선처럼 보인다.
    /// UI 영역의 위치가 정해질 때마다 틈만큼 위로 늘린다. UI가 만들어진 뒤에 호출해야 한다.
    /// </summary>
    public static void CoverTopLine(nint hwnd)
    {
        nint content = FindWindowEx(hwnd, 0, "Microsoft.UI.Content.DesktopChildSiteBridge", null);
        if (content == 0) return;
        SetWindowSubclass(content, s_contentProc, 1, 0);
        GetClientRect(hwnd, out var rc);
        SetWindowPos(content, 0, 0, 1, rc.Right, rc.Bottom - 1, 0x14);
    }

    private static unsafe nint OnContentMessage(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data)
    {
        if (msg == WM_WINDOWPOSCHANGING)
        {
            var pos = (WindowPos*)l;
            if ((pos->Flags & (SWP_NOMOVE | SWP_NOSIZE)) == 0 && pos->Y == 1)
            {
                pos->Y = 0;
                pos->Height += 1;
            }
        }
        return DefSubclassProc(hwnd, msg, w, l);
    }

    internal delegate nint SubclassProc(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos { public nint Hwnd, After; public int X, Y, Width, Height; public uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlurBehind { public uint Flags; public int Enable; public nint Region; public int TransitionOnMaximized; }

    [DllImport("comctl32.dll")] internal static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] internal static extern nint DefSubclassProc(nint hwnd, uint msg, nint w, nint l);
    [DllImport("dwmapi.dll")] private static extern int DwmEnableBlurBehindWindow(nint hwnd, ref BlurBehind blur);
    [DllImport("gdi32.dll")] private static extern nint CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] private static extern nint GetStockObject(int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowEx(nint parent, nint after, string cls, string? title);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern int FillRect(nint dc, ref Rect rc, nint brush);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd, out Rect rc);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(nint hwnd, nint rc, bool erase);
}
