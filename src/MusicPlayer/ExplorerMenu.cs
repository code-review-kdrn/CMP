using System.Runtime.InteropServices;
using Microsoft.Win32;
using MusicPlayer.Localization;
using MusicPlayer.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;

namespace MusicPlayer;

/// <summary>
/// 탐색기의 '열기'와 우클릭 메뉴의 'CMP에서 재생', 'CMP 재생목록에 추가'로 고른 파일을 받는다. 파일을 명령줄로 받으면 100개가 넘을 때 윈도우가 메뉴를 감추거나 한 곡만 넘기므로,
/// 탐색기가 COM으로 이 프로그램을 실행해 고른 목록을 한 번에 넘기게 한다. 등록은 설치 파일(tools/setup.iss)이 한다.
/// </summary>
internal static class ExplorerMenu
{
    /// <summary>COM이 프로그램을 실행할 때 붙이는 인자.</summary>
    public const string Argument = "-Embedding";

    private const string ClassId = "8DEFC524-D33C-46B7-A487-52C45321F43E";      // setup.iss의 MenuClass와 같아야 한다
    private const string AddVerb = FileLinks.AppId + ".Queue";                  // 'CMP 재생목록에 추가'. 레지스트리의 이름 순서대로 보이므로 .Play 뒤에 오는 이름을 쓴다
    private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(30);          // 탐색기가 부르지 않으면 끝낸다

    /// <summary>지금 이 프로그램이 설치된 플레이어인지. 개발 중인 빌드가 설치된 플레이어의 등록을 건드리지 않게 할 때 쓴다.</summary>
    public static bool IsInstalled
    {
        get
        {
            using var server = Registry.CurrentUser.OpenSubKey($@"Software\Classes\CLSID\{{{ClassId}}}\LocalServer32");
            return string.Equals(server?.GetValue(null) as string, $"\"{Environment.ProcessPath}\"", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>메뉴 글자를 지금 언어로 바꾼다. 설치된 플레이어가 아니면 아무것도 하지 않는다.</summary>
    public static void ShowLanguage()
    {
        if (!IsInstalled || TestProfile.IsOn) return;
        foreach (string format in FileLinks.Formats)
        {
            Name(format, FileLinks.AppId + ".Play", Strings.PlayHere);
            Name(format, AddVerb, Strings.AddHere);
        }

        static void Name(string format, string verb, string text)
        {
            using var menu = Registry.CurrentUser.OpenSubKey($@"Software\Classes\SystemFileAssociations\{format}\shell\{verb}", writable: true);
            menu?.SetValue(null, text);
        }
    }

    /// <summary>탐색기가 고른 파일을 넘길 때까지 기다린다. 넘어오지 않으면 비어 있다. Add는 재생목록에 추가만 하는 메뉴를 골랐는지.</summary>
    public static (string[] Files, bool Add) Receive()
    {
        var command = new Command();
        // 화면을 그리는 스레드가 아닌 곳에 등록해야 메시지를 처리하지 않고도 부름을 받는다. SINGLEUSE: 다음에 메뉴를 누르면 새로 실행된다
        uint registration = Task.Run(() =>
        {
            Marshal.ThrowExceptionForHR(CoRegisterClassObject(new Guid(ClassId), new Factory(command), (uint)CLSCTX.CLSCTX_LOCAL_SERVER, 0, out uint id));
            return id;
        }).GetAwaiter().GetResult();
        command.Done.Wait(GiveUp);
        CoRevokeClassObject(registration);
        return (command.Files, command.Add);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class Factory(Command command) : IClassFactory
    {
        public int CreateInstance(nint outer, in Guid type, out nint instance)
        {
            instance = 0;
            if (outer != 0) return unchecked((int)0x80040110);      // CLASS_E_NOAGGREGATION
            nint unknown = Marshal.GetIUnknownForObject(command);
            try { return Marshal.QueryInterface(unknown, type, out instance); }
            finally { Marshal.Release(unknown); }
        }

        public int LockServer(bool locked) => 0;
    }

    // 탐색기는 Initialize로 고른 메뉴를, SetSelection으로 고른 파일을 알려준 다음 Execute를 부른다
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class Command : IInitializeCommand, IExecuteCommand, IObjectWithSelection
    {
        private IShellItemArray? _selection;

        public string[] Files { get; private set; } = [];
        public bool Add { get; private set; }
        public ManualResetEventSlim Done { get; } = new();

        public void Initialize(string? verb, nint properties) => Add = string.Equals(verb, AddVerb, StringComparison.OrdinalIgnoreCase);

        public void SetSelection(IShellItemArray? selection) => _selection = selection;

        public int GetSelection(in Guid type, out nint selection) { selection = 0; return unchecked((int)0x80004001); }     // E_NOTIMPL

        public void Execute()
        {
            try { Files = Read(_selection); }
            finally { Done.Set(); }
        }

        public void SetKeyState(uint keys) { }
        public void SetParameters(string? parameters) { }
        public void SetPosition(System.Drawing.Point at) { }
        public void SetShowWindow(int show) { }
        public void SetNoShowUI(bool quiet) { }
        public void SetDirectory(string? directory) { }

        private static unsafe string[] Read(IShellItemArray? selection)
        {
            if (selection is null) return [];
            selection.GetCount(out uint count);
            var files = new List<string>((int)count);
            for (uint i = 0; i < count; i++)
            {
                selection.GetItemAt(i, out var item);
                try
                {
                    item.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out PWSTR path);
                    files.Add(path.ToString());
                    Marshal.FreeCoTaskMem((nint)path.Value);
                }
                catch (Exception e) when (e is COMException or ArgumentException) { }      // 압축 파일 안처럼 경로가 없는 항목
            }
            return [.. files];
        }
    }

    // ------------------------------------------------------------ COM 선언. 메서드 순서를 바꾸면 안 된다

    [ComImport, Guid("00000001-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClassFactory
    {
        [PreserveSig] int CreateInstance(nint outer, in Guid type, out nint instance);
        [PreserveSig] int LockServer([MarshalAs(UnmanagedType.Bool)] bool locked);
    }

    [ComImport, Guid("85075ACF-231F-40EA-9610-D26B7B58F638"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IInitializeCommand
    {
        void Initialize([MarshalAs(UnmanagedType.LPWStr)] string? verb, nint properties);
    }

    [ComImport, Guid("7F9185B0-CB92-43C5-80A9-92277A4F7B54"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IExecuteCommand
    {
        void SetKeyState(uint keys);
        void SetParameters([MarshalAs(UnmanagedType.LPWStr)] string? parameters);
        void SetPosition(System.Drawing.Point at);
        void SetShowWindow(int show);
        void SetNoShowUI([MarshalAs(UnmanagedType.Bool)] bool quiet);
        void SetDirectory([MarshalAs(UnmanagedType.LPWStr)] string? directory);
        void Execute();
    }

    [ComImport, Guid("1C9CD5BB-98E9-4491-A60F-31AACC72B83C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IObjectWithSelection
    {
        void SetSelection(IShellItemArray? selection);
        [PreserveSig] int GetSelection(in Guid type, out nint selection);
    }

    [DllImport("ole32.dll")]
    private static extern int CoRegisterClassObject(in Guid id, [MarshalAs(UnmanagedType.IUnknown)] object factory, uint context, uint flags, out uint registration);
    [DllImport("ole32.dll")] private static extern int CoRevokeClassObject(uint registration);
}
