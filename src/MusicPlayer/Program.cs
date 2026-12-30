using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Settings;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MusicPlayer;

internal static class Program
{
    /// <summary>저장된 설정. 화면을 준비하는 동안 뒤에서 읽어 둔다.</summary>
    public static Task<AppSettings> Settings { get; private set; } = null!;
    /// <summary>저장된 곡 정보. 이것도 뒤에서 읽어 둔다.</summary>
    public static Task<Dictionary<string, SongInfo>> Songs { get; private set; } = null!;

    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--link-files"]) { LinkFiles(); return; }
        bool add = false;
        if (args is [ExplorerMenu.Argument])
        {
            (args, add) = ExplorerMenu.Receive();
            if (args.Length == 0) return;
        }
        else if (NormalRights.Restart()) return;
        // 이미 켜져 있으면 화면을 준비하기 전에 파일만 넘기고 바로 끝낸다
        if (!SingleInstance.Claim(args, add)) return;
        Settings = Task.Run(AppSettings.Load);
        Songs = Task.Run(SongCache.Load);
        XamlGeneratedProgram.XamlGeneratedMain();
    }

    // 처음 설치할 때 설치 파일이 부른다 (tools/setup.iss)
    private static void LinkFiles()
    {
        Languages.Use(AppSettings.Load().Language);
        var left = FileLinks.LinkAsync(FileLinks.Formats).GetAwaiter().GetResult();
        if (left.Length > 0)
            PInvoke.MessageBox(default, Strings.LinksLeft(string.Join(", ", left)),
                "CMP", MESSAGEBOX_STYLE.MB_ICONINFORMATION | MESSAGEBOX_STYLE.MB_SETFOREGROUND);
    }
}
