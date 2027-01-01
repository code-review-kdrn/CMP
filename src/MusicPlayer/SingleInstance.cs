using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;

namespace MusicPlayer;

/// <summary>
/// 플레이어를 하나만 띄운다. 탐색기에서 파일을 열 때마다 새로 실행되는데, 나중에 실행된 쪽은 이미 켜진 플레이어에 파일을 넘기고 끝난다.
/// </summary>
public static class SingleInstance
{
    /// <summary>나중에 실행된 쪽이 넘기는 것.</summary>
    /// <param name="Files">파일 없이 다시 실행한 것이면 비어 있다.</param>
    /// <param name="Add">true면 재생하지 않고 재생목록에 더하기만 한다 (우클릭 메뉴의 'CMP 재생목록에 추가').</param>
    public sealed record Request(string[] Files, bool Add);

#if DEBUG
    private const string Id = "MusicPlayerPC.Dev";     // 설치한 플레이어가 켜져 있어도 개발 중인 빌드를 따로 열어 볼 수 있게
#else
    private const string Id = "MusicPlayerPC";         // 설치 파일(tools/setup.iss)의 Id와 같아야 한다
#endif
    private static readonly string Name = Id + TestProfile.Suffix;
    private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(5);
    private static readonly string PipeName = $"{Name}.{Process.GetCurrentProcess().SessionId}";    // 로그인한 화면마다 따로
    private static readonly Lock s_lock = new();
    private static readonly List<Request> s_waiting = [];      // 창이 준비되기 전에 들어온 요청
    private static Mutex? s_mutex;                              // 끝날 때까지 쥐고 있어야 한다
    private static Action<Request>? s_opened;
    private static long s_received;                             // 마지막으로 요청이 들어온 시각

    /// <summary>마지막 파일 열기 요청이 들어온 뒤로 흐른 시간.</summary>
    public static TimeSpan Quiet => Stopwatch.GetElapsedTime(Volatile.Read(ref s_received));

    /// <summary>이 실행이 플레이어가 되어야 하면 true. 이미 켜진 플레이어에 파일을 넘겼으면 false.</summary>
    public static bool Claim(string[] args, bool add)
    {
        var request = new Request([.. args.Where(a => a.Length > 0).Select(Path.GetFullPath)], add);    // 받는 쪽은 현재 폴더가 다르다
        var clock = Stopwatch.StartNew();
        s_received = Stopwatch.GetTimestamp();
        do
        {
            s_mutex = new Mutex(false, Name, out bool first);
            if (first)
            {
                s_waiting.Add(request);
                _ = Task.Run(ReceiveAsync);
                return true;
            }
            s_mutex.Dispose();
            s_mutex = null;
            if (Send(request)) return false;      // 실패하면 켜지는 중이거나 끝나는 중이니 다시 확인한다
        }
        while (clock.Elapsed < GiveUp);
        s_waiting.Add(request);                 // 켜진 쪽이 응답하지 않으면 그냥 새로 연다
        return true;
    }

    /// <summary>파일 열기 요청을 받기 시작하고, 그동안 쌓인 요청을 모두 돌려준다.</summary>
    /// <param name="opened">이제부터 들어오는 요청. 아무 스레드에서나 불릴 수 있다.</param>
    public static Request[] Listen(Action<Request> opened)
    {
        lock (s_lock)
        {
            s_opened = opened;
            Request[] requests = [.. s_waiting];
            s_waiting.Clear();
            return requests;
        }
    }

    private static bool Send(Request request)
    {
        try
        {
            // Identification: 받는 쪽이 이 실행의 권한을 빌려 쓰지 못하게 한다
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Identification);
            pipe.Connect(300);
            if (!Me.Equals(pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)))) return false;     // 다른 사용자가 같은 이름으로 만든 것
            AllowSetForegroundWindow(-1);       // 방금 클릭으로 실행된 쪽만 다른 창을 앞으로 보낼 권한을 줄 수 있다
            JsonSerializer.Serialize(pipe, request);
            return true;
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException) { return false; }
    }

    private static SecurityIdentifier Me
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User!;
        }
    }

    // 같은 사용자면 관리자 권한으로 켰든 아니든 서로 파일을 넘길 수 있고, 다른 사용자에게는 닫혀 있다.
    // PipeOptions.CurrentUserOnly는 관리자 권한으로 켜면 사용자가 아니라 Administrators 그룹에만 열어, 일반 권한으로 연 파일을 받지 못한다
    private static PipeSecurity OnlyMe()
    {
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(true, false);
        security.SetOwner(Me);
        security.AddAccessRule(new PipeAccessRule(Me, PipeAccessRights.FullControl, AccessControlType.Allow));
        return security;
    }

    private static async Task ReceiveAsync()
    {
        while (true)
        {
            try
            {
                using var pipe = NamedPipeServerStreamAcl.Create(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous, 0, 0, OnlyMe());
                await pipe.WaitForConnectionAsync();
                if (await JsonSerializer.DeserializeAsync<Request>(pipe) is not { Files: not null } request) continue;
                Volatile.Write(ref s_received, Stopwatch.GetTimestamp());
                lock (s_lock)
                {
                    if (s_opened is null) s_waiting.Add(request);
                    else s_opened(request);
                }
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { await Task.Delay(100); }
        }
    }

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
}
