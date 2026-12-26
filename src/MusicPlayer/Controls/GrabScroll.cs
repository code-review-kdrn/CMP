using Microsoft.UI.Xaml.Controls;

namespace MusicPlayer.Controls;

/// <summary>내용을 마우스로 잡아 넘긴다. 잡은 곳이 마우스를 따라오고, 움직이던 채로 놓으면 조금 더 밀려 간다.</summary>
public sealed class GrabScroll(ScrollViewer scroller)
{
    public const double Threshold = 6;          // 이만큼 움직이면 누른 것이 아니라 끄는 것으로 본다
    private const ulong ThrowWindow = 80_000;   // 놓기 직전 이 시간(마이크로초) 동안의 빠르기로 밀려 간다
    private const double ThrowSeconds = 0.3;    // 놓을 때의 빠르기로 이만큼 더 간 곳까지 밀려 간다

    private double _offset;                     // 넘기는 중인 스크롤 위치. 스크롤 영역의 값은 한 박자 늦게 바뀐다
    private double _y;
    private readonly Queue<(ulong Time, double Y)> _trail = [];     // 마우스가 최근에 지나온 곳

    /// <summary>밀려 가던 중이면 잡아 세운다.</summary>
    public void Hold() => ScrollTo(scroller.VerticalOffset, false);

    /// <param name="y">마우스를 누른 높이</param>
    public void Begin(double y)
    {
        _y = y;
        _offset = scroller.VerticalOffset;
        _trail.Clear();
    }

    public void Move(double y, ulong time)
    {
        ForgetOld(time);
        _trail.Enqueue((time, y));
        double moved = y - _y;
        _y = y;
        ScrollTo(_offset - moved, false);
    }

    public void Release(ulong time)
    {
        ForgetOld(time);
        if (_trail.Count < 2) return;
        var from = _trail.Peek();
        double speed = (_y - from.Y) / Math.Max(1, time - from.Time) * 1_000_000;
        ScrollTo(_offset - speed * ThrowSeconds, true);
    }

    private void ForgetOld(ulong time)
    {
        while (_trail.TryPeek(out var old) && time - old.Time > ThrowWindow) _trail.Dequeue();
    }

    private void ScrollTo(double offset, bool smooth)
    {
        _offset = Math.Clamp(offset, 0, scroller.ScrollableHeight);
        scroller.ChangeView(null, _offset, null, !smooth);
    }
}
