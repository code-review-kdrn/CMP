using Microsoft.UI.Composition;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using MusicPlayer.Appearance;
using MusicPlayer.Controls;
using MusicPlayer.Localization;
using Windows.Foundation;
using Windows.System;
using Windows.Win32;

namespace MusicPlayer.Views;

/// <summary>
/// 가사. 휠이나 스크롤바로 넘기고, 재생목록처럼 오른쪽 버튼으로 잡아 끌어서도 넘긴다.
/// <see cref="AutoScroll"/>을 켜면 곡이 흐르는 만큼 저절로 넘어가, 곡이 끝날 때 가사도 끝에 닿는다.
/// </summary>
public sealed partial class LyricsView : UserControl
{
    private const int LeadLines = 5;            // 저절로 넘길 때 가사 앞에 두는 빈 줄. 전주 동안 첫 줄이 지나가 버리지 않게 한다
    private const double HandsOff = 0.8;        // 손으로 넘기고 이만큼(초) 지나면 다시 저절로 넘긴다
    private const double GlideRate = 6;         // 재생 위치를 옮기는 등으로 멀어진 자리를 따라잡는 빠르기

    private const float SlideShift = 28;        // 곡이 바뀔 때 가사가 밀려나는 거리. 앨범아트와의 사이보다 넓으면 그림에 겹친다
    private const double OutSeconds = 0.15, InSeconds = 0.35;       // 밀려나고 들어오는 시간. 앨범아트가 넘어가는 시간과 비슷하게 맞춘다

    private readonly GrabScroll _grab;
    private readonly FrameLoop _auto;
    private EdgeFade? _fade;
    private bool _pressed, _grabbing;       // 오른쪽 버튼을 누름, 그대로 끌어서 넘기는 중
    private Point _start;
    private string _lyrics = "";
    private int _turn;                      // 가사를 바꾼 횟수
    private bool _changing;                 // 앞 곡의 가사가 밀려나는 중
    private double _offset, _shown;         // 저절로 넘기는 중인 스크롤 위치와, 화면에 보인 위치
    private (double Time, double Place) _pin;   // 손으로 넘겨 맞춰 둔 때와 자리(0~1). 처음에서 여기를 지나 끝까지 고르게 넘어간다
    private double _wait;                   // 손으로 넘긴 뒤 다시 저절로 넘기기까지 남은 시간

    public LyricsView()
    {
        InitializeComponent();
        _auto = new FrameLoop(this, Step);
        ElementCompositionPreview.SetIsTranslationEnabled(Faded, true);
        Languages.Changed += Bindings.Update;
        _grab = new GrabScroll(Scroller);
        // ScrollViewer가 먼저 처리한 입력도 받는다
        AddHandler(PointerPressedEvent, new PointerEventHandler(OnPressed), true);
        AddHandler(PointerMovedEvent, new PointerEventHandler(OnMoved), true);
        AddHandler(PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
        AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => End()), true);
        // 손으로 넘기는 동안에는 저절로 넘기지 않는다
        AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, _) => TakeOver()), true);
        AddHandler(KeyDownEvent, new KeyEventHandler((_, _) => TakeOver()), true);
        Scroller.ViewChanged += (_, _) => { if (_wait > 0) _wait = Math.Max(_wait, 0.3); };      // 밀려 가는 중이면 멈출 때까지 기다린다
    }

    /// <summary>가사를 바꾸고 처음부터 보여준다.</summary>
    /// <param name="back">보이던 가사가 옅어지며 밀려나고 새 가사가 뒤따라 들어온다. true면 오른쪽으로, false면 왼쪽으로. null이면 바로 바꾼다.</param>
    public void Show(string lyrics, bool? back)
    {
        int turn = ++_turn;
        _changing = back is not null;
        if (back is null) { Change(); Slide(0, 0, 1, 0, null); return; }
        float way = back.Value ? 1 : -1;
        Slide(null, way * SlideShift, 0, OutSeconds, () =>
        {
            if (turn != _turn) return;      // 밀려나는 사이 곡이 또 바뀌었다
            _changing = false;
            Change();
            Slide(-way * SlideShift, 0, 1, InSeconds, null);
            Follow();
        });

        void Change()
        {
            _lyrics = lyrics;
            _pin = default;
            _wait = 0;
            ShowText();
            MoveTo(0);
        }
    }

    // 보이는 가사(Faded)를 옆으로 옮기며 투명도를 바꾼다
    /// <param name="from">움직이기 시작하는 자리. null이면 지금 자리에서 이어 간다.</param>
    private void Slide(float? from, float to, float opacity, double seconds, Action? done)
    {
        var visual = ElementCompositionPreview.GetElementVisual(Faded);
        var compositor = visual.Compositor;
        if (seconds == 0)
        {
            visual.StopAnimation("Translation.X");
            visual.StopAnimation("Opacity");
            visual.Properties.InsertVector3("Translation", new(to, 0, 0));
            visual.Opacity = opacity;
            return;
        }
        var ease = done is null ? compositor.CreateCubicBezierEasingFunction(new(0.1f, 0.9f), new(0.2f, 1)) : compositor.CreateCubicBezierEasingFunction(new(0.4f, 0), new(1, 1));
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        visual.StartAnimation("Translation.X", To(from, to));
        visual.StartAnimation("Opacity", To(null, opacity));
        batch.End();
        if (done is not null) batch.Completed += (_, _) => done();

        ScalarKeyFrameAnimation To(float? start, float end)
        {
            var animation = compositor.CreateScalarKeyFrameAnimation();
            animation.Duration = TimeSpan.FromSeconds(seconds);
            if (start is { } s) animation.InsertKeyFrame(0, s);
            animation.InsertKeyFrame(1, end, ease);
            return animation;
        }
    }

    // ------------------------------------------------------------ 저절로 넘기기

    /// <summary>곡이 흐른 정도(0~1). 지금 보이는 가사의 곡이 아니면 null.</summary>
    public Func<double?>? Progress { get; set; }

    /// <summary>곡이 흐르는 만큼 가사를 저절로 넘긴다.</summary>
    public bool AutoScroll
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            _pin = default;
            _wait = 0;
            // 앞에 빈 줄이 생기거나 없어져도 보던 줄은 제자리에 둔다
            double offset = Scroller.VerticalOffset + (value ? 1 : -1) * LeadLines * LyricsText.LineHeight;
            ShowText();
            Scroller.UpdateLayout();
            MoveTo(offset);
            if (value) Follow();
            else _auto.Stop();
        }
    }

    /// <summary>재생 위치가 바뀌었다. 재생 중에는 계속 불러야 한다.</summary>
    public void Follow()
    {
        if (AutoScroll) _auto.Start();
    }

    /// <inheritdoc cref="FrameLoop.Paused" />
    public bool Paused { set => _auto.Paused = value; }

    private void ShowText() => LyricsText.Text = AutoScroll ? new string('\n', LeadLines) + _lyrics : _lyrics;

    private void MoveTo(double offset)
    {
        _offset = _shown = Math.Clamp(offset, 0, Scroller.ScrollableHeight);
        Scroller.ChangeView(null, _offset, null, true);
    }

    private void TakeOver()
    {
        if (!AutoScroll) return;
        _wait = HandsOff;
        _auto.Start();
    }

    private bool Step(double dt)
    {
        if (_changing || Progress?.Invoke() is not { } time) return false;
        double height = Scroller.ScrollableHeight;
        if (_wait > 0)
        {
            if (Gripping) { _wait = HandsOff; return true; }
            if ((_wait -= dt) > 0) return true;
            _offset = _shown = Scroller.VerticalOffset;
            _pin = height > 0 ? (time, _offset / height) : default;
        }
        double target = PlaceAt(time) * height, left = target - _offset;
        if (Math.Abs(left) < 0.05) return false;       // 재생 중이면 Follow가 다시 부른다
        _offset += left * (1 - Math.Exp(-GlideRate * dt));
        // 화면은 픽셀 단위로만 움직이므로, 다음 픽셀에 닿았을 때만 옮긴다
        double scale = XamlRoot.RasterizationScale, shown = Math.Round(_offset * scale) / scale;
        if (shown != _shown) Scroller.ChangeView(null, _shown = shown, null, true);
        return true;
    }

    private double PlaceAt(double time) =>
        time < _pin.Time ? _pin.Place * time / _pin.Time
        : _pin.Time < 1 ? double.Lerp(_pin.Place, 1, (time - _pin.Time) / (1 - _pin.Time))
        : _pin.Place;

    // 스크롤바나 가사를 잡고 가만히 있는 동안. 가사 밖에서 놓으면 알림이 오지 않으므로 버튼을 직접 본다
    private static bool Gripping => IsDown(VirtualKey.LeftButton) || IsDown(VirtualKey.RightButton);

    private static bool IsDown(VirtualKey button) => (PInvoke.GetAsyncKeyState((int)button) & 0x8000) != 0;

    // ------------------------------------------------------------ 모양

    /// <summary>글자 크기를 바꾼다. 읽던 곳이 멀리 밀려나지 않게 스크롤도 같은 비율의 자리로 옮긴다.</summary>
    public void Resize(LyricsSize size)
    {
        double at = Scroller.ExtentHeight > 0 ? Scroller.VerticalOffset / Scroller.ExtentHeight : 0;
        (LyricsText.FontSize, LyricsText.LineHeight) = (size.Font, size.Line);
        Scroller.UpdateLayout();
        MoveTo(at * Scroller.ExtentHeight);
    }

    // 처음 화면에 나타나야 스크롤 영역의 안쪽이 생긴다
    private void Scroller_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_fade is null && Scroller.Find<ScrollContentPresenter>() is { } content) _fade = new EdgeFade(Scroller, content, Faded);
    }

    // ------------------------------------------------------------ 끌기

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        TakeOver();
        var point = e.GetCurrentPoint(this);
        // 손가락으로 끄는 것은 원래 스크롤이다
        if (_grabbing || point.PointerDeviceType == PointerDeviceType.Touch || !point.Properties.IsRightButtonPressed) return;
        _grab.Hold();
        _start = point.Position;
        _pressed = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_pressed) return;
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsRightButtonPressed) { End(); return; }
        if (!_grabbing)
        {
            if (Math.Abs(point.Position.X - _start.X) < GrabScroll.Threshold && Math.Abs(point.Position.Y - _start.Y) < GrabScroll.Threshold) return;
            if (!CapturePointer(e.Pointer)) { End(); return; }
            _grabbing = true;
            _grab.Begin(point.Position.Y);
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeNorthSouth);
        }
        _grab.Move(point.Position.Y, point.Timestamp);
        e.Handled = true;
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        bool grabbing = _grabbing;
        End();
        if (!grabbing) return;
        _grab.Release(e.GetCurrentPoint(this).Timestamp);
        e.Handled = true;
    }

    private void End()
    {
        bool grabbing = _grabbing;
        _pressed = _grabbing = false;       // 아래에서 놓치는 알림이 다시 올 때는 할 일이 없게 먼저 바꾼다
        if (!grabbing) return;
        ReleasePointerCaptures();
        ProtectedCursor = null;
    }
}
