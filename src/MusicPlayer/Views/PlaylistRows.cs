using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MusicPlayer.Views;

/// <summary>재생목록의 줄 위치 계산과, 끄는 동안 함께 쓰는 동작. 위치는 모두 list 기준이다. 줄 높이는 모두 같으므로 화면에 있는 첫 줄을 기준으로 셈한다.</summary>
internal sealed class PlaylistRows(ListView list, ScrollViewer scroller)
{
    /// <summary>끄는 동안 이 간격으로 <see cref="ScrollAtEdge"/>를 부른다.</summary>
    public static readonly TimeSpan ScrollInterval = TimeSpan.FromMilliseconds(16);

    private const double EdgeZone = 40;         // 위아래 끝에서 이 안에 들어가면 목록이 저절로 넘어간다
    private const double MaxScroll = 14;        // 한 번에 넘기는 최대 높이

    /// <summary>몇 번째 줄의 어디쯤인지 (2.5면 셋째 줄 가운데).</summary>
    public double RowAt(double y)
    {
        var (first, top, height) = Shown();
        return first + (y - top) / height;
    }

    /// <summary>가장 가까운 줄 사이. 이 순서의 줄 바로 앞이며, 줄 수와 같으면 맨 끝.</summary>
    public int GapAt(double y) => Math.Clamp((int)Math.Round(RowAt(y)), 0, list.Items.Count);

    /// <summary>놓을 자리에 선을 긋는다.</summary>
    /// <param name="line">list와 같은 자리의 Canvas에 있어야 한다</param>
    public void ShowLine(FrameworkElement line, int gap)
    {
        var (first, top, height) = Shown();
        line.Width = Math.Max(0, list.ActualWidth - line.Margin.Left - line.Margin.Right);
        Canvas.SetTop(line, Math.Clamp(top + (gap - first) * height - line.Height / 2, 0, Math.Max(0, list.ActualHeight - line.Height)));
        line.Visibility = Visibility.Visible;
    }

    /// <summary>마우스가 목록의 위아래 끝에 있으면 그쪽으로 조금 넘긴다. 끝에 있지 않으면 false.</summary>
    public bool ScrollAtEdge(double y, bool up = true, bool down = true)
    {
        double bottom = list.ActualHeight - EdgeZone;
        double over = up && y < EdgeZone ? y - EdgeZone : down && y > bottom ? y - bottom : 0;
        if (over == 0) return false;
        double to = Math.Clamp(scroller.VerticalOffset + Math.Clamp(over / 4, -MaxScroll, MaxScroll), 0, scroller.ScrollableHeight);
        if (to != scroller.VerticalOffset) scroller.ChangeView(null, to, null, true);
        return true;
    }

    private (int First, double Top, double Height) Shown()
    {
        int first = ((ItemsStackPanel)list.ItemsPanelRoot).FirstVisibleIndex;
        if (first < 0 || list.ContainerFromIndex(first) is not FrameworkElement { ActualHeight: > 0 } row) return (0, 0, 1);
        return (first, row.TransformToVisual(list).TransformPoint(default).Y, row.ActualHeight);
    }
}
