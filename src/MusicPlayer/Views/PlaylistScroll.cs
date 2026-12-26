using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Library;
using Windows.UI.ViewManagement;

namespace MusicPlayer.Views;

/// <summary>
/// 곡이 재생목록 가운데에 오도록 스크롤한다. 목록의 처음이나 끝이라 여유가 없으면 갈 수 있는 데까지만 간다.
/// ScrollViewer의 애니메이션은 0.1초 남짓이라 넘어가는 모습이 보이지 않아서 직접 움직인다.
/// </summary>
internal sealed class PlaylistScroll(ListView list, ScrollViewer scroller)
{
    private const double Seconds = 0.5;         // 몇 곡을 건너뛰든 걸리는 시간은 같다
    private const double GiveUp = 0.3;          // 시간이 다 되고도 자리가 맞지 않으면 이만큼만 더 맞춰 본다

    private readonly UISettings _system = new();
    private readonly Stopwatch _clock = new();
    private Track? _track;
    private double _done;                       // 지금까지 간 비율

    /// <summary>지금 화면 가운데쯤에 있는 곡.</summary>
    public Track? Middle
    {
        get
        {
            var rows = (ItemsStackPanel)list.ItemsPanelRoot;
            return rows.FirstVisibleIndex < 0 ? null : (Track)list.Items[(rows.FirstVisibleIndex + rows.LastVisibleIndex) / 2];
        }
    }

    /// <summary>곡이 잘리지 않고 다 보이는지.</summary>
    public bool Shows(Track track)
    {
        list.UpdateLayout();        // 방금 넣은 곡까지 배치돼 있어야 한다
        if (list.ContainerFromItem(track) is not FrameworkElement row) return false;
        double top = row.TransformToVisual(scroller).TransformPoint(default).Y;
        return top >= 0 && top + row.ActualHeight <= scroller.ViewportHeight;
    }

    /// <param name="smooth">false면 스크롤되는 모습 없이 바로 옮긴다.</param>
    public void Center(Track track, bool smooth)
    {
        Stop();
        list.UpdateLayout();        // 방금 넣은 곡까지 배치돼 있어야 한다
        if (Target(track) is not { } to) return;
        if (!smooth || !_system.AnimationsEnabled) { MoveTo(to); return; }
        (_track, _done) = (track, 0);
        _clock.Restart();
        CompositionTarget.Rendering += Step;
    }

    /// <summary>스크롤하던 것을 그 자리에서 멈춘다.</summary>
    public void Stop()
    {
        if (_track is null) return;
        _track = null;
        CompositionTarget.Rendering -= Step;
    }

    // 목록은 화면 근처의 줄만 만들어 두고 나머지 높이는 어림하므로, 넘기는 동안 갈 곳이 달라진다. 매번 남은 거리를 다시 재서 간다
    private void Step(object? sender, object e)
    {
        if (Target(_track!) is not { } to) { Stop(); return; }
        double time = _clock.Elapsed.TotalSeconds, left = to - scroller.VerticalOffset;
        if (time >= Seconds && Math.Abs(left) < 1 || time >= Seconds + GiveUp) { Stop(); return; }
        double done = Ease(Math.Min(1, time / Seconds));
        MoveTo(scroller.VerticalOffset + (done < 1 ? left * (done - _done) / (1 - _done) : left));
        _done = done;
    }

    // 천천히 출발해 천천히 멈춘다
    private static double Ease(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(2 - 2 * t, 3) / 2;

    private void MoveTo(double offset)
    {
        scroller.ChangeView(null, offset, null, true);
        scroller.UpdateLayout();        // VerticalOffset에 바로 반영되게
    }

    // 줄 높이는 모두 같으므로 화면에 있는 첫 줄을 기준으로 셈한다
    private double? Target(Track track)
    {
        int index = list.Items.IndexOf(track), first = ((ItemsStackPanel)list.ItemsPanelRoot).FirstVisibleIndex;
        if (index < 0 || first < 0 || list.ContainerFromIndex(first) is not FrameworkElement row) return null;
        double top = row.ActualOffset.Y + (index - first) * row.ActualHeight;
        return Math.Clamp(top - (scroller.ViewportHeight - row.ActualHeight) / 2, 0, scroller.ScrollableHeight);
    }
}
