using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using MusicPlayer.Playback;

namespace MusicPlayer.Tests;

/// <summary>화면 스레드를 만들려고 띄우는 빈 앱. 창은 만들기만 하고 띄우지 않는다. 하나도 없으면 DispatcherTimer가 돌지 않는다.</summary>
public sealed partial class TestApp : Application
{
    private readonly Window _hidden;

    public TestApp()
    {
        InitializeComponent();
        _hidden = new Window();
    }
}

/// <summary>화면 스레드가 있어야 하는 코드(Player 등)를 시험한다.</summary>
internal static class Ui
{
    private static readonly Lazy<DispatcherQueue> s_queue = new(Start);
    private static readonly List<Player> s_players = [];

    /// <summary>소리가 나지 않는 플레이어를 만든다. 테스트가 끝나면(실패해도) 저절로 정리된다.</summary>
    public static Player NewPlayer(bool fade = false)
    {
        var player = new Player { Volume = 0, Fade = fade };
        s_players.Add(player);
        return player;
    }

    public static Task Run(Action test) => Run(() => { test(); return Task.CompletedTask; });

    public static Task Run(Func<Task> test)
    {
        var done = new TaskCompletionSource();
        s_queue.Value.TryEnqueue(async () =>
        {
            try { await test(); done.SetResult(); }
            catch (Exception e) { done.SetException(e); }
            finally
            {
                // 앱은 Close 뒤에 바로 끝나지만 여기서는 계속 돈다. 곡을 여는 중에 닫으면 취소 오류가 나므로 먼저 목록을 비운다
                foreach (var player in s_players) { player.Remove([.. player.Tracks]); player.Close(); }
                s_players.Clear();
            }
        });
        return done.Task;
    }

    private static DispatcherQueue Start()
    {
        var ready = new TaskCompletionSource<DispatcherQueue>();
        var thread = new Thread(() =>
        {
            try
            {
                WinRT.ComWrappersSupport.InitializeComWrappers();
                Application.Start(_ =>
                {
                    var queue = DispatcherQueue.GetForCurrentThread();
                    SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(queue));
                    new TestApp();
                    ready.SetResult(queue);
                });
            }
            catch (Exception e) { ready.TrySetException(e); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }
}
