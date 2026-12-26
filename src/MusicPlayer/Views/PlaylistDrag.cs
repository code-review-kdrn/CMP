using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using MusicPlayer.Controls;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using Windows.Foundation;
using Windows.System;

namespace MusicPlayer.Views;

/// <summary>
/// 재생목록을 마우스로 끄는 동작. 고르지 않은 줄이나 빈 곳에서 끌면 지나간 줄을 모두 고르고(Ctrl이면 더해서 고르고),
/// 고른 줄에서 끌면 고른 곡을 통째로 옮긴다. 오른쪽 버튼으로 끌면 목록을 잡아 넘긴다. ListView의 끌기는 여러 곡을 함께 옮기지 못하고 엉뚱한 줄에 고른 표시를 남겨서 쓰지 않는다.
/// </summary>
internal sealed class PlaylistDrag
{
    private enum Mode { None, Pressed, Selecting, Moving, RightPressed, Scrolling }

    private readonly ListView _list;
    private readonly PlaylistRows _rows;
    private readonly GrabScroll _grab;
    private readonly FrameworkElement _line, _label;
    private readonly TextBlock _labelText;
    private readonly DispatcherTimer _scrollTimer = new() { Interval = PlaylistRows.ScrollInterval };
    private Mode _mode;
    private Point _start, _at;
    private double _startRow;                   // 누른 곳. 몇 번째 줄의 어디쯤인지 (2.5면 셋째 줄 가운데)
    private bool _adding;                       // Ctrl을 누르고 시작해 원래 고른 곡에 더하는 중
    private HashSet<int> _before = [];          // 누르기 전에 고른 줄
    private int _gap;

    /// <summary>고른 곡을 그 자리로 옮겨 달라는 요청. <see cref="Playback.Player.Move"/>와 같은 뜻이다.</summary>
    public event Action<List<Track>, int>? MoveRequested;
    /// <summary>오른쪽 버튼으로 넘기기를 시작하거나(true) 끝냄(false).</summary>
    public event Action<bool>? ScrollingChanged;

    /// <param name="line">놓을 자리를 보여줄 선</param>
    /// <param name="label">옮기는 곡을 보여주며 마우스를 따라다닐 것. line과 함께 list와 같은 자리의 Canvas에 있어야 한다</param>
    public PlaylistDrag(ListView list, ScrollViewer scroller, PlaylistRows rows, FrameworkElement line, FrameworkElement label, TextBlock labelText)
    {
        (_list, _rows, _line, _label, _labelText) = (list, rows, line, label, labelText);
        _grab = new GrabScroll(scroller);
        // ListViewItem이 먼저 처리한 입력도 받는다
        list.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnMoved), true);
        list.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
        list.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, e) =>
        {
            // 끌기를 시작하며 줄에서 넘겨받을 때는 줄이 놓쳤다는 알림이 온다
            if (Active && ReferenceEquals(e.OriginalSource, list)) Cancel();
        }), true);
        _scrollTimer.Tick += (_, _) => ScrollAtEdge();
    }

    /// <summary>끄는 중인지.</summary>
    public bool Active => _mode is Mode.Selecting or Mode.Moving or Mode.Scrolling;

    /// <summary>마지막으로 누른 오른쪽 버튼으로 목록을 넘겼는지. 그렇다면 놓을 때 메뉴를 열지 않아야 한다.</summary>
    public bool RightScrolled { get; private set; }

    /// <summary>목록을 눌렀다. ListView가 고른 곡을 바꾸기 전에 불러야 한다.</summary>
    public void Press(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_list);
        // 손가락으로 끄는 것은 스크롤이다
        if (Active || point.PointerDeviceType == PointerDeviceType.Touch) return;
        bool right = point.Properties.IsRightButtonPressed;
        if (right) RightScrolled = false;
        if (_list.Items.Count == 0 || !right && !point.Properties.IsLeftButtonPressed) return;
        _start = _at = point.Position;
        _startRow = _rows.RowAt(_start.Y);
        if (right)
        {
            _grab.Hold();
            _mode = Mode.RightPressed;
            return;
        }
        _before = SelectedRows();
        _adding = e.KeyModifiers.HasFlag(VirtualKeyModifiers.Control);
        _mode = Mode.Pressed;
    }

    /// <summary>끌기 전으로 되돌린다.</summary>
    public void Cancel()
    {
        if (_mode is Mode.Selecting or Mode.Moving) Select(_before);
        End();
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_mode == Mode.None) return;
        var point = e.GetCurrentPoint(_list);
        bool right = _mode is Mode.RightPressed or Mode.Scrolling;
        if (!(right ? point.Properties.IsRightButtonPressed : point.Properties.IsLeftButtonPressed)) { Cancel(); return; }
        double last = _at.Y;
        _at = point.Position;
        if (_mode is Mode.Pressed or Mode.RightPressed)
        {
            if (Math.Abs(_at.X - _start.X) < GrabScroll.Threshold && Math.Abs(_at.Y - _start.Y) < GrabScroll.Threshold) return;
            // 누를 때 줄이 마우스를 붙잡았을 수 있다. 놓게 해야 넘겨받고, 놓을 때 그 줄만 골라지는 일도 없다
            (_list.ContainerFromIndex((int)Math.Floor(_startRow)) as UIElement)?.ReleasePointerCaptures();
            if (!_list.CapturePointer(e.Pointer)) { End(); return; }
            if (right) BeginScroll(last);
            else Begin();
        }
        if (right) _grab.Move(_at.Y, point.Timestamp);
        else Update();
        e.Handled = true;
    }

    private void Begin()
    {
        int row = (int)Math.Floor(_startRow);
        (_list.ContainerFromIndex(row) as Control)?.Focus(FocusState.Pointer);      // 끌고 나서 Delete, Esc를 쓸 수 있게
        _mode = _before.Contains(row) ? Mode.Moving : Mode.Selecting;
        if (_mode == Mode.Moving)
        {
            Select(_before);        // 누르면서 ListView가 바꿨을 수 있다
            _labelText.Text = _before.Count > 1 ? Strings.SongCount(_before.Count) : ((Track)_list.Items[row]).Title;
            _label.Visibility = Visibility.Visible;
        }
        _scrollTimer.Start();
    }

    private void BeginScroll(double y)
    {
        _mode = Mode.Scrolling;
        RightScrolled = true;
        _grab.Begin(y);
        ScrollingChanged?.Invoke(true);
    }

    private void Update()
    {
        if (_mode == Mode.Selecting)
        {
            double row = _rows.RowAt(_at.Y);
            int first = Math.Max(0, (int)Math.Floor(Math.Min(_startRow, row)));
            int last = Math.Min(_list.Items.Count - 1, (int)Math.Floor(Math.Max(_startRow, row)));
            var rows = Enumerable.Range(first, Math.Max(0, last - first + 1)).ToHashSet();
            if (_adding) rows.UnionWith(_before);
            Select(rows);
            return;
        }
        _gap = _rows.GapAt(_at.Y);
        _rows.ShowLine(_line, _gap);
        Canvas.SetLeft(_label, Math.Clamp(_at.X + 16, 0, Math.Max(0, _list.ActualWidth - _label.ActualWidth)));
        Canvas.SetTop(_label, Math.Clamp(_at.Y + 12, 0, Math.Max(0, _list.ActualHeight - _label.ActualHeight)));
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        bool moving = _mode == Mode.Moving, scrolling = _mode == Mode.Scrolling, active = Active;
        int gap = _gap;
        End();
        if (active) e.Handled = true;
        if (scrolling) _grab.Release(e.GetCurrentPoint(_list).Timestamp);
        if (moving) MoveRequested?.Invoke(_before.Order().Select(i => (Track)_list.Items[i]).ToList(), gap);
    }

    private void End()
    {
        bool active = Active, scrolling = _mode == Mode.Scrolling;
        _mode = Mode.None;      // 아래에서 놓치는 것을 취소로 보지 않게 먼저 바꾼다
        _scrollTimer.Stop();
        _line.Visibility = _label.Visibility = Visibility.Collapsed;
        if (active) _list.ReleasePointerCaptures();
        if (scrolling) ScrollingChanged?.Invoke(false);
    }

    private void ScrollAtEdge()
    {
        // 끝에 있는 줄에서 끌기 시작하자마자 넘어가지 않게, 그쪽으로 움직였을 때만 넘긴다
        if (_rows.ScrollAtEdge(_at.Y, up: _at.Y < _start.Y, down: _at.Y > _start.Y)) Update();     // 마우스가 가만히 있어도 밑에 온 줄이 바뀐다
    }

    // ------------------------------------------------------------ 고르기

    private HashSet<int> SelectedRows() =>
        _list.SelectedRanges.SelectMany(r => Enumerable.Range(r.FirstIndex, (int)r.Length)).ToHashSet();

    private void Select(HashSet<int> rows)
    {
        var now = SelectedRows();
        foreach (int i in now) if (!rows.Contains(i)) _list.DeselectRange(new ItemIndexRange(i, 1));
        foreach (int i in rows) if (!now.Contains(i)) _list.SelectRange(new ItemIndexRange(i, 1));
    }
}
