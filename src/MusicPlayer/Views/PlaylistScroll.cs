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
/// 멀리 있는 곡까지 다 훑으면 매 프레임 화면 가득 새 줄을 만드느라 끊긴다. 어차피 알아볼 수 없이 빠르므로, 가장 빠른 순간에 가운데를 건너뛴다.
/// </summary>
internal sealed class PlaylistScroll(ListView list, ScrollViewer scroller)
{
    private const double Seconds = 0.5;         // 몇 곡을 건너뛰든 걸리는 시간은 같다
    private const double Farthest = 2;          // 화면 높이의 이 배수보다 멀면 이만큼만 움직이고 나머지는 건너뛴다
    private const double GiveUp = 0.3;          // 시간이 다 되고도 자리가 맞지 않으면 이만큼만 더 맞춰 본다
    private const int MaxTries = 10;            // 바로 옮길 때 자리를 다시 재 보는 횟수

    private readonly UISettings _system = new();
    private readonly Stopwatch _clock = new();
    private Track? _track;
    private double _done;                       // 지금까지 간 비율
    private double _short;                      // 가운데를 건너뛰기 전이면, 건너뛰고 실제로 움직일 거리. 아래로 갈 때 양수
    private bool _jumped;                       // 스크롤되는 모습 없이 바로 옮겼다

    // 목록을 다른 자리로 옮기는 동안에는 잠깐 없다
    private ItemsStackPanel? Rows => list.ItemsPanelRoot as ItemsStackPanel;

    /// <summary>지금 화면 가운데쯤에 있는 곡.</summary>
    public Track? Middle =>
        Rows is not { FirstVisibleIndex: >= 0 } rows ? null : (Track)list.Items[(rows.FirstVisibleIndex + rows.LastVisibleIndex) / 2];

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
        double left = to - scroller.VerticalOffset, farthest = scroller.ViewportHeight * Farthest;
        _short = Math.Abs(left) > farthest ? Math.CopySign(farthest, left) : 0;
        _jumped = !smooth || !_system.AnimationsEnabled;
        if (_jumped) Jump(track);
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

    // 멀리 있는 줄의 자리는 어림한 것이라 한 번에 맞지 않는다. 옮긴 자리에서 다시 재서 맞을 때까지 간다
    private void Jump(Track track)
    {
        for (int i = 0; i < MaxTries && Target(track) is { } to && Math.Abs(to - scroller.VerticalOffset) >= 1; i++) MoveTo(to);
    }

    // 목록은 화면 근처의 줄만 만들어 두고 나머지 높이는 어림하므로, 넘기는 동안 갈 곳이 달라진다. 매번 남은 거리를 다시 재서 간다
    private void Step(object? sender, object e)
    {
        if (Target(_track!) is not { } to) { Stop(); return; }
        double time = _clock.Elapsed.TotalSeconds, left = to - scroller.VerticalOffset;
        if (_jumped)
        {
            // 목록 전체의 높이는 몇 프레임 늦게 정해지기도 한다. 그러면 끝쪽 곡이 덜 올라와 있으므로 잠깐 더 맞춘다
            if (time >= GiveUp) Stop();
            else if (Math.Abs(left) >= 1) MoveTo(to);
            return;
        }
        double done = Ease(Math.Min(1, time / Seconds));
        if (_short != 0)
        {
            if (done < 0.5) MoveTo(scroller.VerticalOffset + _short * (done - _done));
            else
            {
                Jump(Before(_track!, _short * (1 - done)));
                _short = 0;
            }
            _done = done;
            return;
        }
        if (time >= Seconds && Math.Abs(left) < 1 || time >= Seconds + GiveUp) { Stop(); return; }
        MoveTo(scroller.VerticalOffset + (done < 1 ? left * (done - _done) / (1 - _done) : left));
        _done = done;
    }

    // 가려는 곡보다 distance만큼 앞에 있는 곡
    private Track Before(Track track, double distance)
    {
        double height = list.ContainerFromIndex(Rows!.FirstVisibleIndex) is FrameworkElement { ActualHeight: > 0 } row ? row.ActualHeight : scroller.ViewportHeight;
        return (Track)list.Items[Math.Clamp(list.Items.IndexOf(track) - (int)Math.Round(distance / height), 0, list.Items.Count - 1)];
    }

    // 천천히 출발해 천천히 멈춘다
    private static double Ease(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(2 - 2 * t, 3) / 2;

    private void MoveTo(double offset)
    {
        scroller.ChangeView(null, offset, null, true);
        scroller.UpdateLayout();        // VerticalOffset에 바로 반영되게
    }

    // 줄 높이는 모두 같으므로, 아직 만들지 않은 줄은 화면에 있는 첫 줄을 기준으로 셈한다.
    // 만들어 둔 줄은 그대로 잰다. 멀리 옮긴 직후에는 첫 줄이 옛 자리에 남아 있어 기준으로 삼으면 어긋난다
    private double? Target(Track track)
    {
        int index = list.Items.IndexOf(track), first = Rows?.FirstVisibleIndex ?? -1;
        if (index < 0 || first < 0) return null;
        int from = list.ContainerFromIndex(index) is null ? first : index;
        if (list.ContainerFromIndex(from) is not FrameworkElement row) return null;
        double top = row.ActualOffset.Y + (index - from) * row.ActualHeight;
        return Math.Clamp(top - (scroller.ViewportHeight - row.ActualHeight) / 2, 0, scroller.ScrollableHeight);
    }
}
