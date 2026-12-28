using System.Runtime.InteropServices;

namespace MusicPlayer.Windowing;

/// <summary>
/// 화면 스레드가 잠금 등을 기다리는 동안 창 메시지를 처리하지 않게 한다. 나머지는 원래 것에 그대로 넘긴다.
/// .NET은 화면 스레드가 기다리는 동안 메시지를 처리하는데, 화면을 그리는 도중이었으면 그 안에서 그리기가 또 시작되어 WinUI가 프로그램을 끝낸다.
/// 뒤에서 소리 장치를 여는 동안에는 WinRT 라이브러리 안의 잠금까지 서로 기다릴 수 있어, 기다리는 자리마다 막을 수는 없다.
/// </summary>
internal sealed partial class QuietContext : SynchronizationContext
{
    private const int Timeout = 258;        // WAIT_TIMEOUT
    // 기다리는 스레드가 거꾸로 화면 스레드의 응답을 기다리고 있을 수도 있다. 이만큼 지나면 메시지를 처리하며 기다린다
    private const int QuietMs = 200;

    private readonly SynchronizationContext _inner;

    private QuietContext(SynchronizationContext inner)
    {
        _inner = inner;
        SetWaitNotificationRequired();
    }

    /// <summary>지금 스레드에 적용한다. 화면 스레드에서 다른 것을 만들기 전에 한 번 부른다.</summary>
    public static void Install()
    {
        if (Current is { } inner and not QuietContext) SetSynchronizationContext(new QuietContext(inner));
    }

    public override void Post(SendOrPostCallback d, object? state) => _inner.Post(d, state);
    public override void Send(SendOrPostCallback d, object? state) => _inner.Send(d, state);
    public override SynchronizationContext CreateCopy() => this;

    public override int Wait(nint[] waitHandles, bool waitAll, int millisecondsTimeout)
    {
        bool brief = millisecondsTimeout is >= 0 and <= QuietMs;
        int result = WaitForMultipleObjectsEx((uint)waitHandles.Length, waitHandles, waitAll, (uint)(brief ? millisecondsTimeout : QuietMs), false);
        if (result != Timeout || brief) return result;
        return WaitHelper(waitHandles, waitAll, millisecondsTimeout < 0 ? millisecondsTimeout : millisecondsTimeout - QuietMs);
    }

    [LibraryImport("kernel32.dll")]
    private static partial int WaitForMultipleObjectsEx(uint count, nint[] handles, [MarshalAs(UnmanagedType.Bool)] bool all, uint milliseconds, [MarshalAs(UnmanagedType.Bool)] bool alertable);
}
