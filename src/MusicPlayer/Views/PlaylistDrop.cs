using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MusicPlayer.Views;

internal enum DropSpot { Top, Gap, Bottom }

/// <summary>
/// 탐색기에서 끌어온 파일을 놓을 자리를 보여준다. 줄 사이에는 선을 긋고, 목록 위아래에는 맨 위와 맨 아래에 넣는 칸을 보여준다.
/// 칸이 줄을 가리면 그 줄 사이에는 놓을 수 없으므로, 끄는 동안 목록을 그만큼 줄여 자리를 낸다.
/// </summary>
internal sealed class PlaylistDrop
{
    private const double ZoneSpace = 56;        // 칸 하나의 높이와 목록과의 간격

    private readonly ListView _list;
    private readonly ScrollViewer _scroller;
    private readonly PlaylistRows _rows;
    private readonly FrameworkElement _area, _line;
    private readonly (UIElement Zone, UIElement On) _top, _bottom;
    private readonly DispatcherTimer _scrollTimer = new() { Interval = PlaylistRows.ScrollInterval };
    private Point _at;

    /// <param name="area">목록과 그 위에 겹쳐 그리는 것을 모두 담은 것. 끄는 동안 위아래를 줄인다</param>
    /// <param name="line">놓을 자리를 보여줄 선. list와 같은 자리의 Canvas에 있어야 한다</param>
    /// <param name="top">맨 위에 넣는 칸과, 거기에 놓일 때 켤 것</param>
    /// <param name="bottom">맨 아래에 넣는 칸과, 거기에 놓일 때 켤 것</param>
    public PlaylistDrop(ListView list, ScrollViewer scroller, PlaylistRows rows, FrameworkElement area, FrameworkElement line,
        (UIElement, UIElement) top, (UIElement, UIElement) bottom)
    {
        (_list, _scroller, _rows, _area, _line, _top, _bottom) = (list, scroller, rows, area, line, top, bottom);
        _scrollTimer.Tick += (_, _) =>
        {
            if (At == DropSpot.Gap && _rows.ScrollAtEdge(_at.Y)) Update();      // 마우스가 가만히 있어도 밑에 온 줄이 바뀐다
        };
    }

    /// <summary>파일을 끄는 중인지.</summary>
    public bool Active { get; private set; }

    /// <summary>놓일 자리. 끌기가 끝난 뒤에도 마지막 값이 남는다.</summary>
    public DropSpot At { get; private set; }

    /// <summary><see cref="At"/>이 Gap일 때, 보이는 목록에서 이 순서의 줄 바로 앞. 줄 수와 같으면 맨 끝.</summary>
    public int Gap { get; private set; }

    /// <summary>창 안에서 파일을 끌고 있다.</summary>
    /// <param name="at">받은 요소를 기준으로 한 마우스 위치</param>
    public void Over(Func<UIElement, Point> at)
    {
        if (!Active)
        {
            Active = true;
            Resize(ZoneSpace);
            _scrollTimer.Start();
        }
        _at = at(_list);        // 자리를 낸 다음에 셈해야 한다
        Update();
    }

    /// <summary>놓았거나 창 밖으로 나갔다.</summary>
    public void End()
    {
        if (!Active) return;
        Active = false;
        _scrollTimer.Stop();
        _line.Visibility = Visibility.Collapsed;
        Resize(0);
    }

    /// <summary>끄는 동안 자리를 보여주지 못하고 바로 놓았을 때(<see cref="Windowing.FileDrop"/>), 놓은 자리가 보이는 목록에서 몇 번째 줄 앞인지. 목록 밖이라 맨 아래에 넣을 것이면 null.</summary>
    /// <param name="at">list 기준 위치</param>
    public static int? GapAt(ListView list, ScrollViewer scroller, Point at) => SpotAt(list, at) switch
    {
        DropSpot.Top => 0,
        DropSpot.Bottom => null,
        _ => new PlaylistRows(list, scroller).GapAt(at.Y),
    };

    private static DropSpot SpotAt(ListView list, Point at)
    {
        // 재생 화면 쪽에 놓으면 맨 아래에 들어간다
        bool aside = at.X < -list.Margin.Left || list.Items.Count == 0;
        return !aside && at.Y < 0 ? DropSpot.Top : aside || at.Y > list.ActualHeight ? DropSpot.Bottom : DropSpot.Gap;
    }

    private void Update()
    {
        At = SpotAt(_list, _at);
        _top.On.Visibility = At == DropSpot.Top ? Visibility.Visible : Visibility.Collapsed;
        _bottom.On.Visibility = At == DropSpot.Bottom ? Visibility.Visible : Visibility.Collapsed;
        if (At != DropSpot.Gap) { _line.Visibility = Visibility.Collapsed; return; }
        Gap = _rows.GapAt(_at.Y);
        _rows.ShowLine(_line, Gap);
    }

    // 목록의 위아래를 줄이거나 되돌린다. 맨 위를 보고 있지 않으면 줄이 화면에서 제자리에 있게 그만큼 넘긴다
    private void Resize(double space)
    {
        double offset = _scroller.VerticalOffset, moved = space - _area.Margin.Top;
        _area.Margin = new Thickness(0, space, 0, space);
        _top.Zone.Visibility = _bottom.Zone.Visibility = space > 0 ? Visibility.Visible : Visibility.Collapsed;
        _list.UpdateLayout();
        if (offset > 0) _scroller.ChangeView(null, Math.Max(0, offset + moved), null, true);
    }
}
