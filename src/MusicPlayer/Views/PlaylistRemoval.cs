using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Library;
using Windows.UI.ViewManagement;

namespace MusicPlayer.Views;

/// <summary>
/// 곡을 뺄 때 그 줄이 흐려져 사라지고 나머지 줄이 미끄러져 빈자리를 메운다.
/// ListView의 삭제 애니메이션은 앞의 것이 끝나기 전에 또 지우거나 위에 걸친 줄, 맨 끝 줄을 지우면 나오지 않아서 직접 움직인다.
/// </summary>
internal sealed class PlaylistRemoval(ListView list, ScrollViewer scroller)
{
    private static readonly TimeSpan FadeTime = TimeSpan.FromSeconds(0.1);
    private const double SlideSeconds = 0.25;

    private readonly UISettings _system = new();
    private readonly HashSet<Track> _leaving = [];              // 흐려지는 중이고 아직 목록에 있는 곡
    private readonly Stopwatch _clock = new();
    private Dictionary<Track, double> _from = [];               // 미끄러지기 시작할 때 제자리에서 벗어나 있던 거리
    private readonly HashSet<UIElement> _moved = [];
    private bool _sliding;

    public bool IsLeaving(Track track) => _leaving.Contains(track);

    /// <param name="take">실제로 목록에서 뺀다. 줄이 흐려진 다음에 불린다.</param>
    public async void Remove(List<Track> tracks, Action<List<Track>> take)
    {
        List<Track> gone = [.. tracks.Where(_leaving.Add)];     // 같은 줄을 연달아 눌러도 한 번만
        if (gone.Count == 0) return;
        bool smooth = _system.AnimationsEnabled;
        List<UIElement> rows = smooth ? [.. gone.Select(list.ContainerFromItem).OfType<UIElement>()] : [];
        foreach (var row in rows)
        {
            row.OpacityTransition = new ScalarTransition { Duration = FadeTime };
            row.Opacity = 0;
        }
        if (rows.Count > 0) await Task.Delay(FadeTime);
        foreach (var row in rows)       // 이 줄은 다른 곡에 다시 쓰인다
        {
            row.OpacityTransition = null;
            row.Opacity = 1;
        }

        if (smooth) TakeAndSlide(gone, take);
        else take(gone);
        _leaving.ExceptWith(gone);
    }

    private void TakeAndSlide(List<Track> gone, Action<List<Track>> take)
    {
        var before = Shown();
        List<int> holes = [.. gone.Select(list.Items.IndexOf).Where(i => i >= 0).Order()];
        double slid = Remaining;

        var transitions = list.ItemContainerTransitions;        // 곡을 넣거나 옮길 때 쓰는 것이라 잠깐만 꺼 둔다
        list.ItemContainerTransitions = null;
        take(gone);
        list.UpdateLayout();
        list.ItemContainerTransitions = transitions;

        if (before is not var (first, top, height) || Shown() is not var (nowFirst, nowTop, _)) { Stop(); return; }
        var from = new Dictionary<Track, double>();
        var panel = (ItemsStackPanel)list.ItemsPanelRoot;
        for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++)
        {
            int old = i;        // 빼기 전의 순서
            foreach (int hole in holes) if (hole <= old) old++;
            var track = (Track)list.Items[i];
            double away = top + (old - first) * height - (nowTop + (i - nowFirst) * height);
            from[track] = Math.Clamp(away + _from.GetValueOrDefault(track) * slid, -scroller.ViewportHeight, scroller.ViewportHeight);
        }
        _from = from;
        _clock.Restart();
        Place();        // 새 자리에 먼저 한 번 보이지 않게
        if (_sliding) return;
        _sliding = true;
        CompositionTarget.Rendering += Step;
    }

    // 줄 높이는 모두 같으므로 화면에 있는 첫 줄을 기준으로 셈한다. 위치는 보이는 영역 기준
    private (int First, double Top, double Height)? Shown()
    {
        if (list.ItemsPanelRoot is not ItemsStackPanel { FirstVisibleIndex: >= 0 and var first }) return null;
        if (list.ContainerFromIndex(first) is not FrameworkElement { ActualHeight: > 0 } row) return null;
        return (first, row.ActualOffset.Y - scroller.VerticalOffset, row.ActualHeight);
    }

    // 남은 거리의 비율. 빠르게 출발해 천천히 멈춘다
    private double Remaining => _sliding ? Math.Pow(1 - Math.Min(1, _clock.Elapsed.TotalSeconds / SlideSeconds), 3) : 0;

    private void Step(object? sender, object e)
    {
        if (Remaining == 0) Stop();
        else Place();
    }

    private void Place()
    {
        double left = _sliding ? Remaining : 1;
        if (list.ItemsPanelRoot is not ItemsStackPanel panel) return;       // 미끄러지는 사이 재생목록이 닫혔다
        for (int i = Math.Max(0, panel.FirstCacheIndex); i <= panel.LastCacheIndex; i++)
        {
            if (list.ContainerFromIndex(i) is not UIElement row) continue;
            row.Translation = new(0, (float)(_from.GetValueOrDefault((Track)list.Items[i]) * left), 0);
            _moved.Add(row);
        }
    }

    private void Stop()
    {
        if (_sliding) CompositionTarget.Rendering -= Step;
        _sliding = false;
        foreach (var row in _moved) row.Translation = default;
        _moved.Clear();
        _from.Clear();
    }
}
