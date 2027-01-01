using System.Security;
using Microsoft.Win32;

namespace MusicPlayer.Settings;

/// <summary>
/// 윈도우에 로그인할 때 플레이어를 함께 켠다. 작업 관리자나 윈도우 설정에서도 끌 수 있으므로,
/// 설정 파일에 따로 적지 않고 늘 윈도우에 등록된 것을 읽는다. 제거할 때는 설치 파일(tools/setup.iss)이 지운다.
/// </summary>
public static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    // 작업 관리자에서 끄면 등록은 그대로 두고 여기에 표시만 남긴다. 첫 바이트가 홀수면 꺼진 것이다
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private static readonly string s_command = $"\"{Environment.ProcessPath}\"";

    public static bool IsOn
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            if (!string.Equals(run?.GetValue(FileLinks.AppId) as string, s_command, StringComparison.OrdinalIgnoreCase)) return false;
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return approved?.GetValue(FileLinks.AppId) is not byte[] { Length: > 0 } mark || mark[0] % 2 == 0;
        }
    }

    /// <summary>켜거나 끈다. 윈도우가 막으면 그대로 둔다.</summary>
    public static void Set(bool on)
    {
        if (TestProfile.IsOn) return;       // 등록은 하나뿐이라 쓰고 있는 플레이어의 것을 바꾸게 된다
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) run.SetValue(FileLinks.AppId, s_command);
            else run.DeleteValue(FileLinks.AppId, false);
            // 작업 관리자에서 꺼 둔 표시가 남아 있으면 여기서 켜도 켜지지 않는다
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(FileLinks.AppId, false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException) { }
    }
}
