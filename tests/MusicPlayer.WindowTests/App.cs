using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Tests;
using Windows.Win32.UI.Accessibility;

namespace MusicPlayer.WindowTests;

/// <summary>
/// 시험용으로 따로 켠 플레이어. 설정 폴더도 '하나만 켜기'의 이름도 따로 쓰므로(CMP_PROFILE) 쓰고 있는 플레이어는 건드리지 않는다.
/// UI Automation과 이 창에 직접 보내는 메시지로만 조작한다. 전역 키와 마우스는 쓰지 않는다.
/// </summary>
internal sealed class App : IDisposable
{
    private static readonly string s_exe = Environment.GetEnvironmentVariable("CMP_APP")
        ?? Path.Combine(Repository.Root, @"src\MusicPlayer\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\MusicPlayer.exe");
    private static readonly List<App> s_running = [];
    private static int s_count;

    public const string Id = "MusicPlayerPC";       // 배포본(Release)의 이름. SingleInstance.cs
    public string Profile { get; }
    public string Folder { get; }
    /// <summary>더 줄 환경 변수. 다음에 켤 때부터 쓰인다.</summary>
    public Dictionary<string, string> Variables { get; } = [];
    public Process Process { get; private set; } = null!;
    public nint Window { get; private set; }

    private App(string? profile)
    {
        Profile = profile ?? $"window{Environment.ProcessId}n{++s_count}";
        Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CMP-" + Profile);
    }

    // ------------------------------------------------------------ 켜고 끄기

    /// <summary>설정을 적어 두고 켠다. 적지 않은 설정은 시험하기 좋은 값(한국어, 소리 없음)이다.</summary>
    public static App Start(object? settings = null, params string[] args)
    {
        var app = new App(null);
        Directory.CreateDirectory(app.Folder);
        var all = new JsonObject { ["Language"] = 1, ["Volume"] = 0, ["Fade"] = false, ["SmoothScroll"] = false, ["Window"] = JsonSerializer.SerializeToNode(new { X = 80, Y = 60, Width = 1312, Height = 784, Maximized = false }) };
        foreach (var (name, value) in JsonSerializer.SerializeToNode(settings ?? new { })!.AsObject().ToList()) all[name] = value?.DeepClone();
        File.WriteAllText(app.SettingsPath, all.ToJsonString());
        app.Launch(args);
        return app;
    }

    /// <summary>끄고, 그대로 다시 켠다.</summary>
    public void Restart(params string[] args)
    {
        if (!Process.HasExited) Close();
        Launch(args);
    }

    private void Launch(string[] args)
    {
        s_running.Add(this);
        Focus.Watch();
        Process = Run(args);
        Until(() => (Window = Windows().FirstOrDefault(w => Native.TitleOf(w).StartsWith("CMP"))) != 0 && Native.IsWindowVisible(Window), "창이 뜨기", 20);
        // 배치되기 전에는 모두 0x0이다. 목록은 화면보다 조금 늦게 채워진다
        bool songs = Saved("Files") is JsonArray { Count: > 0 };
        Until(() => Find("PlayButton") is { Height: > 0 } && (!songs || Find("TrackList") is not { } list || list.Items.Any(row => row.Height > 0)), "화면이 나오기", 20);
    }

    /// <summary>같은 프로필로 하나 더 실행한다. 탐색기에서 파일을 연 것과 같다.</summary>
    public Process Run(params string[] args)
    {
        var start = new ProcessStartInfo(s_exe) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
        start.Environment["CMP_PROFILE"] = Profile;
        foreach (var (name, value) in Variables) start.Environment[name] = value;
        foreach (string arg in args) start.ArgumentList.Add(arg);
        var process = Process.Start(start)!;
        Focus.Add(process);
        return process;
    }

    /// <summary>창의 닫기 버튼을 누른 것처럼 끈다. 오류 없이 끝나야 한다.</summary>
    public void Close()
    {
        Native.PostMessage(Window, 0x0010, 0, 0);       // WM_CLOSE
        Assert.IsTrue(Process.WaitForExit(10_000), "닫아도 끝나지 않음");
        Assert.AreEqual(0, Process.ExitCode, "오류로 끝남");
        s_running.Remove(this);
    }

    public void Dispose()
    {
        if (!Process.HasExited) { Process.Kill(); Process.WaitForExit(5000); }
        s_running.Remove(this);
        for (int i = 0; i < 20 && Directory.Exists(Folder); i++)
            try { Directory.Delete(Folder, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
    }

    // ------------------------------------------------------------ 저장된 것

    public string SettingsPath => Path.Combine(Folder, "settings.json");

    public JsonNode? Saved(string name)
    {
        try
        {
            using var file = new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return JsonNode.Parse(file)![name];
        }
        catch (Exception e) when (e is IOException or JsonException) { return null; }
    }

    /// <summary>저장된 설정을 이름과 값으로. 창의 자리처럼 저절로 바뀌는 것은 뺀다.</summary>
    public Dictionary<string, string> SavedSettings()
    {
        using var file = new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return JsonNode.Parse(file)!.AsObject().Where(p => p.Key is not ("Window" or "Files" or "CurrentFile" or "PlayedFile")).ToDictionary(p => p.Key, p => p.Value?.ToJsonString() ?? "null");
    }

    public string SavedFiles => string.Join(" ", Saved("Files")!.AsArray().Select(f => Path.GetFileNameWithoutExtension((string)f!)));

    // ------------------------------------------------------------ 찾기

    /// <summary>이 프로세스의 최상위 창들. 메뉴와 버튼에 붙어 열리는 것도 따로 뜨는 창이다.</summary>
    public List<nint> Windows()
    {
        var found = new List<nint>();
        Native.EnumWindows((hwnd, _) =>
        {
            Native.GetWindowThreadProcessId(hwnd, out uint owner);
            if (owner == Process.Id) found.Add(hwnd);
            return true;
        }, 0);
        return found;
    }

    private IEnumerable<Element> Roots() => Windows().Where(Native.IsWindowVisible).Select(Element.Of).OfType<Element>();

    /// <summary>x:Name이나 화면에 보이는 이름으로 찾는다. 글자와 이름이 같은 버튼이나 막대가 있으면 그것이 먼저다. 없으면 null.</summary>
    public Element? Find(string id) => All(id) is var found && found.Count > 1 ? found.Find(e => e.IsControl) ?? found[0] : found.FirstOrDefault();

    public List<Element> All(string id)
    {
        for (int tries = 0; ; tries++)
            try { return [.. Roots().SelectMany(r => r.Find(id))]; }
            catch (COMException) when (tries < 5) { Thread.Sleep(50); }        // 보는 사이에 사라진 것이 있다
    }

    public bool Has(string id) => Find(id) is not null;

    /// <summary>나올 때까지 기다린다.</summary>
    public Element Get(string id, double seconds = 5)
    {
        Element? found = null;
        Until(() => (found = Find(id)) is not null, $"'{id}' 나오기", seconds);
        return found!;
    }

    public string Name(string id) => Get(id).Name;

    /// <summary>재생목록에 보이는 곡들의 제목.</summary>
    public string Rows() => string.Join(" ", Get("TrackList").Items.Select(Title));

    public Element Row(string title) => Get("TrackList").Items.First(r => Title(r) == title);

    private static string Title(Element row) => row.Texts.FirstOrDefault() ?? "";

    /// <summary>작업 표시줄에 나오는 이름에서 읽은 지금 곡.</summary>
    public string Now => Native.TitleOf(Window) is { Length: > 6 } title ? title[6..] : "";
    /// <summary>재생 화면에 보이는 글자인지. 재생목록에 있는 같은 글자는 세지 않는다.</summary>
    public bool Shows(string text)
    {
        int list = Get("TrackList").Bounds.Left;
        return All(text).Exists(e => e.Bounds.Right < list);
    }

    public bool Playing => Name("PlayButton") == "일시정지";

    // ------------------------------------------------------------ 조작

    /// <summary>버튼을 누르거나 켜고 끈다.</summary>
    public void Click(string id) => Get(id).Click();

    /// <summary>설정 창의 화면을 연다.</summary>
    public void OpenPage(string title)
    {
        Get("PageList").Items.First(p => p.Name == title).Select();
        Same(title, () => Name("PageTitle"), "설정 화면");
    }

    /// <summary>펼치는 목록에서 하나를 고른다.</summary>
    public void Choose(string label, string choice)
    {
        Element box = null!;
        Until(() => (box = All(label).Find(e => e.Type == UIA_CONTROLTYPE_ID.UIA_ComboBoxControlTypeId)!) is not null, $"'{label}' 나오기");
        box.Expand();
        Element item = null!;
        Until(() => (item = All(choice).Find(e => e.Type == UIA_CONTROLTYPE_ID.UIA_ListItemControlTypeId && e.Visible)!) is not null, $"'{choice}' 나오기");
        item.Select();
        box.Collapse();
        Until(() => !All(choice).Exists(e => e.Type == UIA_CONTROLTYPE_ID.UIA_ListItemControlTypeId && e.Visible), "펼친 목록이 닫히기");
        Same(choice, () => All(label).Concat(Roots().SelectMany(r => r.Find(UIA_CONTROLTYPE_ID.UIA_ComboBoxControlTypeId))).Where(e => e.Type == UIA_CONTROLTYPE_ID.UIA_ComboBoxControlTypeId).Select(e => e.State).FirstOrDefault(s => s == choice), $"'{label}'에서 고르기");
    }

    /// <summary>창에 키를 눌렀다 뗀다. 키보드의 상태는 바꾸지 않으므로 Ctrl 등과 함께 누를 수는 없다.</summary>
    public void Key(int key, nint? window = null)
    {
        nint site = 0;
        Native.EnumChildWindows(window ?? Window, (child, _) => { if (Native.ClassOf(child) == "InputSiteWindowClass") { site = child; return false; } return true; }, 0);
        Assert.AreNotEqual(0, site, "키를 받을 창이 없음");
        nint scan = (nint)Native.MapVirtualKey((uint)key, 0) << 16;
        Native.PostMessage(site, 0x0100, key, 1 | scan);
        Native.PostMessage(site, 0x0101, key, 1 | scan | unchecked((nint)0xC0000000));
    }

    /// <summary>배율 100% 기준의 크기로 바꾼다.</summary>
    public void Resize(double width, double height)
    {
        double scale = Native.GetDpiForWindow(Window) / 96.0;
        Native.SetWindowPos(Window, 0, 0, 0, (int)(width * scale), (int)(height * scale), 0x0016);      // 자리, 순서, 포커스는 그대로
        Thread.Sleep(300);
    }

    // ------------------------------------------------------------ 기다리기

    public void Until(Func<bool> done, string what, double seconds = 5)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try { if (done()) return; }
            catch (Exception e) when (e is COMException or InvalidOperationException && clock.Elapsed.TotalSeconds < seconds) { }
            if (Process.HasExited) Assert.Fail($"도중에 꺼짐 (코드 0x{Process.ExitCode:X8}): {what}");
            if (clock.Elapsed.TotalSeconds > seconds) Assert.Fail($"{seconds}초를 기다려도 되지 않음: {what}");
            Thread.Sleep(30);
        }
    }

    public void Same<T>(T expected, Func<T> actual, string what, double seconds = 5)
    {
        T last = default!;
        var clock = Stopwatch.StartNew();
        do
        {
            try { if (EqualityComparer<T>.Default.Equals(last = actual(), expected)) return; }
            catch (COMException) { }
            if (Process.HasExited) Assert.Fail($"도중에 꺼짐 (코드 0x{Process.ExitCode:X8}): {what}");
            Thread.Sleep(30);
        }
        while (clock.Elapsed.TotalSeconds < seconds);
        Assert.AreEqual(expected, last, what);
    }

    /// <summary>화면에 있는 것을 모두 적는다. 시험이 왜 실패했는지 볼 때 쓴다.</summary>
    public string Dump()
    {
        var text = new StringBuilder();
        foreach (var root in Roots()) Add(root, 0);
        return text.ToString();

        void Add(Element e, int depth)
        {
            text.AppendLine($"{new string(' ', depth * 2)}{e}");
            foreach (var child in e.Children) Add(child, depth + 1);
        }
    }
}

/// <summary>
/// 시험 창이 앞으로 나오면 바로 원래 창으로 포커스를 돌려주고, 시험 창은 다른 창들 뒤로 보낸다.
/// 같은 PC에서 일하는 사람의 글자와 클릭이 시험 창으로 가지 않게 한다. 창은 가려져 있어도 똑같이 움직이고 찍힌다.
/// </summary>
internal static class Focus
{
    private static readonly HashSet<int> s_tests = [];
    private static nint s_last;
    private static Thread? s_thread;

    /// <summary>시험 창이 앞에 있는 짧은 사이에 사람이 키보드나 마우스를 썼다. 그 입력이 시험 창으로 갔을 수 있다.</summary>
    public static bool Touched { get; set; }

    public static void Watch()
    {
        s_last = Native.GetForegroundWindow();
        if (s_thread is not null) return;
        s_thread = new Thread(Loop) { IsBackground = true };
        s_thread.Start();
    }

    public static void Add(Process process) { lock (s_tests) s_tests.Add(process.Id); }

    private static void Loop()
    {
        uint input = Native.LastInput();        // 시험 창이 앞에 오기 전 마지막 입력
        while (true)
        {
            Thread.Sleep(10);
            nint front = Native.GetForegroundWindow();
            if (front == 0) continue;
            uint thread = Native.GetWindowThreadProcessId(front, out uint owner);
            bool ours;
            lock (s_tests) ours = s_tests.Contains((int)owner);
            uint latest = Native.LastInput();
            if (!ours) { (s_last, input) = (front, latest); continue; }
            if (latest != input) (Touched, input) = (true, latest);
            if (s_last == 0) continue;
            // 앞에 있는 창과 입력을 잠깐 묶어야 다른 창을 앞으로 보낼 수 있다
            uint me = Native.GetCurrentThreadId();
            Native.AttachThreadInput(me, thread, true);
            Native.SetForegroundWindow(s_last);
            Native.AttachThreadInput(me, thread, false);
            // 맨 뒤로. 자리, 크기, 포커스는 그대로 둔다. '항상 위'를 켠 창은 뒤로 보내면 그것이 풀리므로 그냥 둔다
            nint main = Native.GetWindow(front, 4) is var parent and not 0 ? parent : front;       // 설정 창은 플레이어 창에 딸려 있다
            if (!Native.IsTopmost(main) && !Native.IsTopmost(front)) Native.SetWindowPos(front, 1, 0, 0, 0, 0, 0x4013);
        }
    }
}

internal static class Native
{
    public delegate bool WindowProc(nint hwnd, nint data);

    [DllImport("user32.dll")] public static extern bool EnumWindows(WindowProc proc, nint data);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(nint parent, WindowProc proc, nint data);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] public static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLong(nint hwnd, int index);
    public static bool IsTopmost(nint hwnd) => (GetWindowLong(hwnd, -20) & 8) != 0;
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] public static extern bool PostMessage(nint hwnd, uint message, nint w, nint l);
    [DllImport("user32.dll", EntryPoint = "SendMessageW")] public static extern nint SendMessage(nint hwnd, uint message, nint w, nint l);
    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")] public static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] public static extern nint GetWindow(nint hwnd, uint which);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint me, uint other, bool attach);
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref Input info);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetWindowTextW")] private static extern int GetWindowText(nint hwnd, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")] private static extern int GetClassName(nint hwnd, StringBuilder text, int size);

    public static string TitleOf(nint hwnd) { var text = new StringBuilder(300); GetWindowText(hwnd, text, text.Capacity); return text.ToString(); }
    public static string ClassOf(nint hwnd) { var text = new StringBuilder(300); GetClassName(hwnd, text, text.Capacity); return text.ToString(); }

    [DllImport("user32.dll")] public static extern nint MonitorFromPoint(Point point, uint flags);

    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    /// <summary>사람이 마지막으로 키보드나 마우스를 쓴 때. 시험이 창에 직접 보내는 것은 들어가지 않는다.</summary>
    public static uint LastInput()
    {
        var info = new Input { Size = 8 };
        GetLastInputInfo(ref info);
        return info.Time;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Size, Time; }
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
}
