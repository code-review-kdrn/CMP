namespace MusicPlayer.Library;

/// <summary>뒤에서 돌고 있는 일(곡 추가, 목록의 앨범아트 읽기)을 센다. UI 스레드에서만 쓴다.</summary>
public static class BackgroundWork
{
    private static int s_count;

    public static bool Running => s_count > 0;

    /// <summary>일이 하나라도 시작되거나 모두 끝남.</summary>
    public static event Action? Changed;

    /// <summary>일을 시작한다. 돌려준 것을 Dispose하면 끝난 것이다.</summary>
    public static IDisposable Begin()
    {
        if (s_count++ == 0) Changed?.Invoke();
        return new Job();
    }

    private sealed class Job : IDisposable
    {
        public void Dispose() { if (--s_count == 0) Changed?.Invoke(); }
    }
}
