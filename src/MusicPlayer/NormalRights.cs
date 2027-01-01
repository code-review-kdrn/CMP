using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;

namespace MusicPlayer;

/// <summary>
/// 관리자 권한으로 켜졌으면 일반 권한으로 다시 켠다. 음악을 듣는 데는 관리자 권한이 필요 없고, WinUI의 끌어다 놓기는 관리자 권한에서 되지 않는다.
/// 탐색기의 권한을 빌려 켜므로 새로 켜진 쪽은 늘 일반 권한이고, 다시 켜기가 되풀이되지 않는다.
/// </summary>
internal static class NormalRights
{
    // exe 속성에서 '관리자 권한으로 실행'을 켜 두었어도 일반 권한으로 켜지게 하는 Windows의 환경 변수
    private const string Layer = "__COMPAT_LAYER";
    private const int MaxCommand = 1024;        // CreateProcessWithTokenW가 받는 명령줄 길이

    /// <summary>
    /// 받은 명령줄 그대로 다시 켰으면 true. 이 실행은 바로 끝내면 된다.
    /// UAC를 끈 PC처럼 탐색기도 관리자 권한이거나 다시 켜지 못했으면 false. 그때는 관리자 권한인 채로 켠다.
    /// </summary>
    public static bool Restart()
    {
        if (!Environment.IsPrivilegedProcess)
        {
            Environment.SetEnvironmentVariable(Layer, null);        // 여기서 여는 다른 프로그램에까지 물려주지 않는다
            return false;
        }
        try { return StartLikeShell(); }
        catch (Exception e) when (e is ExternalException or IOException or UnauthorizedAccessException) { return false; }
    }

    private static unsafe bool StartLikeShell()
    {
        uint id;
        if (PInvoke.GetWindowThreadProcessId(PInvoke.GetShellWindow(), &id) == 0) return false;
        using var shell = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, id);
        if (shell.IsInvalid || !PInvoke.OpenProcessToken(shell, TOKEN_ACCESS_MASK.TOKEN_QUERY | TOKEN_ACCESS_MASK.TOKEN_DUPLICATE, out var theirs)) return false;
        using (theirs)
        {
            TOKEN_ELEVATION elevation;
            if (!PInvoke.GetTokenInformation(theirs, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation, (uint)sizeof(TOKEN_ELEVATION), out _)
                || elevation.TokenIsElevated != 0) return false;
            const TOKEN_ACCESS_MASK Needed = TOKEN_ACCESS_MASK.TOKEN_QUERY | TOKEN_ACCESS_MASK.TOKEN_DUPLICATE | TOKEN_ACCESS_MASK.TOKEN_ASSIGN_PRIMARY
                | TOKEN_ACCESS_MASK.TOKEN_ADJUST_DEFAULT | TOKEN_ACCESS_MASK.TOKEN_ADJUST_SESSIONID;
            if (!PInvoke.DuplicateTokenEx(theirs, Needed, null, SECURITY_IMPERSONATION_LEVEL.SecurityImpersonation, TOKEN_TYPE.TokenPrimary, out var token)) return false;
            using (token) return Start(token);
        }
    }

    private static unsafe bool Start(SafeHandle token)
    {
        string line = PInvoke.GetCommandLine().ToString();
        if (line.Length >= MaxCommand) return false;
        char[] command = [.. line, '\0'];
        var startup = new STARTUPINFOW { cb = (uint)sizeof(STARTUPINFOW) };
        PROCESS_INFORMATION started;
        fixed (char* exe = Environment.ProcessPath, text = command, variables = Variables(token))
        {
            if (!PInvoke.CreateProcessWithToken((HANDLE)token.DangerousGetHandle(), 0, exe, text,
                PROCESS_CREATION_FLAGS.CREATE_UNICODE_ENVIRONMENT, variables, null, &startup, &started)) return false;
        }
        PInvoke.AllowSetForegroundWindow(started.dwProcessId);      // 방금 클릭으로 실행된 이쪽만 새 창을 앞에 띄울 권한을 줄 수 있다
        PInvoke.CloseHandle(started.hThread);
        PInvoke.CloseHandle(started.hProcess);
        return true;
    }

    // 다시 켤 사용자의 환경 변수에 Layer를 더한 것. '이름=값'마다, 그리고 맨 끝에 '\0'이 붙는다
    private static unsafe char[] Variables(SafeHandle token)
    {
        void* block;
        if (!PInvoke.CreateEnvironmentBlock(&block, (HANDLE)token.DangerousGetHandle(), false)) throw new IOException();
        try
        {
            var all = new List<string> { Layer + "=RunAsInvoker" };
            // 새로 만든 환경 변수에는 없으므로 넘겨준다. 빠지면 시험하던 것이 진짜 설정으로 켜진다
            if (TestProfile.IsOn) all.Add($"{TestProfile.Variable}={TestProfile.Name}");
            for (char* p = (char*)block; *p != '\0'; p += all[^1].Length + 1) all.Add(new(p));
            return [.. string.Concat(all.Order(StringComparer.OrdinalIgnoreCase).Select(v => v + '\0')), '\0'];
        }
        finally { PInvoke.DestroyEnvironmentBlock(block); }
    }
}
