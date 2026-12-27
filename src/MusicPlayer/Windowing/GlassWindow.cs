using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Color = Windows.UI.Color;

namespace MusicPlayer.Windowing;

/// <summary>유리 창을 만들 때 함께 쓰는 처리: 투명 바탕, 제목 표시줄, 크기와 위치.</summary>
public static class GlassWindow
{
    private static readonly List<ClearWindow.SubclassProc> s_watchers = [];      // GC 방지용 참조

    /// <summary>Windows 11부터 창 모서리를 둥글게 자르고, 창 테두리 선을 없앨 수 있고, 아이콘 글꼴이 새것이다.</summary>
    public static bool IsWindows11 { get; } = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    /// <summary>창 바탕을 비우고 제목 표시줄을 유리에 맞춘다. 유리 모양은 GlassPanel이 그린다.</summary>
    /// <param name="root">창 내용의 최상위 요소</param>
    /// <param name="dragArea">창을 끌 수 있는 곳. 버튼은 이 영역 밖에 둔다</param>
    public static void SetUp(Window window, FrameworkElement root, UIElement dragArea)
    {
        window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Icons", "app.ico"));
        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(dragArea);
        var bar = window.AppWindow.TitleBar;
        bar.PreferredHeightOption = TitleBarHeightOption.Tall;
        bar.ButtonBackgroundColor = Colors.Transparent;
        bar.ButtonInactiveBackgroundColor = Colors.Transparent;
        bar.ButtonForegroundColor = Colors.White;
        bar.ButtonInactiveForegroundColor = Color.FromArgb(255, 210, 215, 225);
        bar.ButtonHoverBackgroundColor = Color.FromArgb(50, 255, 255, 255);
        bar.ButtonHoverForegroundColor = Colors.White;

        nint hwnd = Handle(window);
        window.SystemBackdrop = new ClearBackdrop();
        ClearWindow.Enable(hwnd);
        root.Loaded += (_, _) => ClearWindow.CoverTopLine(hwnd);

        // 시스템이 그리는 창 테두리 선 제거 (직접 그린 유리 테두리를 사용)
        uint none = 0xFFFFFFFE;
        DwmSetWindowAttribute(hwnd, 34, ref none, sizeof(uint));
        // 맨 윗줄 테두리 밑에 비치는 시스템 제목 표시줄 색을 유리와 비슷한 톤으로 (0x00BBGGRR)
        uint caption = 0x00584C46;
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(uint));
    }

    /// <summary>창을 끌어 옮기거나 크기를 바꾸기 시작하면 true, 놓으면 false로 알린다. 제목 표시줄을 누르기만 한 것은 알리지 않는다.</summary>
    public static void WatchMoving(Window window, Action<bool> moving)
    {
        const uint enterSizeMove = 0x0231, exitSizeMove = 0x0232;       // Windows가 끌기의 앞뒤에 보낸다
        bool held = false, moved = false;
        window.AppWindow.Changed += (_, e) =>
        {
            if (held && !moved && (e.DidPositionChange || e.DidSizeChange)) moving(moved = true);
        };

        s_watchers.Add(OnMessage);
        ClearWindow.SetWindowSubclass(Handle(window), s_watchers[^1], 3, 0);

        nint OnMessage(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data)
        {
            if (msg == enterSizeMove) held = true;
            if (msg == exitSizeMove)
            {
                held = false;
                if (moved) moving(moved = false);
            }
            return ClearWindow.DefSubclassProc(hwnd, msg, w, l);
        }
    }

    /// <summary>window가 늘 owner 위에 뜨고, owner를 최소화하면 함께 사라지게 한다.</summary>
    public static void SetOwner(Window window, Window owner) => SetWindowLongPtr(Handle(window), -8, Handle(owner));

    /// <summary>최소화되어 있으면 되돌리고 다른 창 앞으로 가져온다.</summary>
    public static void BringToFront(Window window)
    {
        if (window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter) presenter.Restore();
        window.Activate();
        SetForegroundWindow(Handle(window));
    }

    /// <summary>화면 배율. 배율 100%에서 1.</summary>
    public static double Scale(Window window) => GetDpiForWindow(Handle(window)) / 96.0;

    /// <summary>owner 가운데에, 화면 밖으로 나가지 않게 놓는다. 크기는 배율 100% 기준.</summary>
    public static void CenterOver(Window window, Window owner, double width, double height)
    {
        double scale = Scale(owner);
        var o = owner.AppWindow;
        int w = (int)(width * scale), h = (int)(height * scale);
        window.AppWindow.Move(o.Position);      // 배율이 다른 화면이면 크기를 정하기 전에 먼저 옮겨야 한다
        window.AppWindow.MoveAndResize(KeepOnScreen(o, o.Position.X + (o.Size.Width - w) / 2, o.Position.Y + (o.Size.Height - h) / 2, w, h));
    }

    /// <summary>window가 있는 화면의 작업 영역 안으로 위치를 조정한다.</summary>
    public static Windows.Graphics.RectInt32 KeepOnScreen(AppWindow window, int x, int y, int width, int height)
    {
        var area = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
        return new(
            Math.Max(area.X, Math.Min(x, area.X + area.Width - width)),
            Math.Max(area.Y, Math.Min(y, area.Y + area.Height - height)),
            width, height);
    }

    private static nint Handle(Window window) => WinRT.Interop.WindowNative.GetWindowHandle(window);

    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref uint value, int size);
}
