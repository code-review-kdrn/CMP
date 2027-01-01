using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace MusicPlayer.Controls;

/// <summary>
/// 앨범아트. 곡이 바뀌면 지금 그림이 옆으로 밀려나고 새 그림이 뒤따라 들어온다.
/// 넘어가는 동안에는 양옆 끝이 서서히 투명해진다 (SideFade).
/// 좌우로 끌면 옆 곡의 그림이 이어져 따라오고, 충분히 끌고 놓으면 곡을 넘기라고 알린다.
/// </summary>
public sealed partial class ArtView : UserControl
{
    private const float Gap = 48;           // 나란히 넘어가는 두 그림 사이
    private const float ShadowRoom = 48;    // 위아래로 그림자가 잘리지 않게 더 보일 자리
    private const float RestScale = 0.92f;  // 재생하지 않을 때 물러나 있는 크기
    private const float SwipeShare = 0.2f;  // 그림 폭의 이만큼 넘게 끌고 놓으면 곡을 넘긴다
    private const float FlickLength = 30;   // 재빨리 튕길 때는 이만큼만 끌어도 넘긴다
    private const ulong FlickTime = 250_000;    // 재빨리 튕긴 것으로 보는 시간(마이크로초)
    private static readonly TimeSpan SlideTime = TimeSpan.FromSeconds(0.45);
    private const double Pull = 40;         // 끄는 그림이 마우스 쪽으로 당겨지는 세기. 클수록 바짝 붙고, 작을수록 매끄럽다
    private const float Lead = 0.025f;      // 앱이 알린 움직임이 화면에 닿기까지 늦는 만큼 앞서 셈한다. 재 보니 이쯤에서 가장 고르게 움직였다

    private readonly UISettings _system = new();
    private readonly Compositor _compositor;
    private readonly SideFade _fade;
    private readonly Visual _stack;                     // 두 그림을 한꺼번에 줄인다
    private Visual _held, _spare;                       // 두 그림을 한꺼번에 끄는 겹친 두 층. 하나가 제자리로 돌아가는 중에 다시 끌면 다른 하나를 써서 튀지 않는다
    private readonly CompositionPropertySet _track;     // 끄는 그림의 움직임. Motion은 자리, 빠르기, 그때의 시각이고 Time은 흐르는 시각
    private readonly ArtCard _first = new(), _second = new();
    private ArtCard _front, _back;                      // 보이는 그림과, 밀려났거나 다음에 들어올 그림
    private int _motions;
    private Vector2 _launch;            // 움직이기 시작하는 모습. 가속 곡선의 첫 조절점

    private double? _grabX;         // 누르고 있는 동안, 누른 자리
    private ulong _grabTime;
    private bool _dragging;         // 누른 채 충분히 움직여 끌기가 됐다
    private float _wanted;          // 마우스가 끈 거리
    private double _dragged, _speed;            // 그림이 따라간 거리와 초당 빠르기
    private TimeSpan _began, _followed;         // 끌기 시작한 때와 마지막으로 따라간 때
    private bool? _side;            // 끌려 가 있는 방향. 오른쪽이면 true이고 왼쪽에서 이전 곡이 들어온다. 끌리지 않았으면 null
    private bool _ready;            // 그쪽에서 들어올 그림을 _back에 붙여 두었다

    public ArtView()
    {
        var stack = new Grid();
        var held = new Grid { Children = { stack } };
        var root = new Grid { Children = { held } };
        var canvas = new Border { IsHitTestVisible = false };
        Content = new Grid { Children = { root, canvas } };
        (_front, _back) = (_first, _second);
        _stack = ElementCompositionPreview.GetElementVisual(stack);
        _compositor = _stack.Compositor;
        _stack.Scale = new(RestScale);
        ElementCompositionPreview.SetIsTranslationEnabled(stack, true);
        ElementCompositionPreview.SetIsTranslationEnabled(held, true);
        (_held, _spare) = (ElementCompositionPreview.GetElementVisual(held), _stack);
        _track = _compositor.CreatePropertySet();
        _track.InsertVector3("Motion", Vector3.Zero);
        _track.InsertScalar("Time", 0);
        foreach (var card in new[] { _back, _front })
        {
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            ElementCompositionPreview.SetIsTranslationEnabled(card, true);
            stack.Children.Add(card);
        }
        ElementCompositionPreview.GetElementVisual(_back).Opacity = 0;

        // 두 그림 가운데 제자리에 더 가까운 것이 제자리에서 떨어진 거리
        var motion = _compositor.CreatePropertySet();
        motion.InsertScalar("Away", 0);
        const string Dragged = "c.Translation.X + d.Translation.X";
        var away = _compositor.CreateExpressionAnimation($"Min(Abs(a.Translation.X + {Dragged}), Abs(b.Translation.X + {Dragged}))");
        away.SetReferenceParameter("c", _held.Properties);
        away.SetReferenceParameter("d", _spare.Properties);
        away.SetReferenceParameter("a", ElementCompositionPreview.GetElementVisual(_first).Properties);
        away.SetReferenceParameter("b", ElementCompositionPreview.GetElementVisual(_second).Properties);
        motion.StartAnimation("Away", away);
        _fade = new SideFade(root, canvas, ShadowRoom, motion);

        SizeChanged += (_, e) =>
        {
            _front.Width = _front.Height = _back.Width = _back.Height = Math.Min(e.NewSize.Width, e.NewSize.Height);
            _stack.CenterPoint = new(e.NewSize.ToVector2() / 2, 0);
        };
    }

    /// <summary>그림을 끌어서 넘겼다. 오른쪽으로 끌어 이전 곡을 부르면 true. 받는 쪽은 Slide, Show, Settle 중 하나로 마무리한다.</summary>
    public event Action<bool>? Swiped;

    /// <summary>끌기 시작하거나 방향을 바꿨다. 이전 곡 쪽이면 true. 받는 쪽은 들어올 그림을 Prepare로 준다.</summary>
    public event Action<bool>? Peeking;

    /// <summary>재생 중이면 앞으로 나와 있고, 아니면 살짝 작아져 물러난다.</summary>
    public bool Forward
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            var scale = new Vector3(value ? 1 : RestScale);
            if (!_system.AnimationsEnabled) { _stack.Scale = scale; return; }
            var spring = _compositor.CreateSpringVector3Animation();
            spring.FinalValue = scale;
            spring.DampingRatio = 0.7f;
            spring.Period = TimeSpan.FromSeconds(0.07);
            _stack.StartAnimation("Scale", spring);
        }
    }

    /// <summary>보이는 그림의 번호. 0이나 1이며, 나머지 하나는 밀려났거나 들어올 그림이다.</summary>
    public int Front => _front == _first ? 0 : 1;

    /// <summary>끌거나 넘기던 그림이 다 멈췄다.</summary>
    public event Action? Stopped;

    /// <summary>다른 요소가 그림과 똑같이 옅어지고 진해지게 한다.</summary>
    /// <param name="card">따라갈 그림의 번호</param>
    public void FadeWith(UIElement element, int card)
    {
        var opacity = _compositor.CreateExpressionAnimation("card.Opacity");
        opacity.SetReferenceParameter("card", ElementCompositionPreview.GetElementVisual(card == 0 ? _first : _second));
        ElementCompositionPreview.GetElementVisual(element).StartAnimation("Opacity", opacity);
    }

    /// <summary>넘어가는 그림이 이 영역의 양옆 밖으로 얼마나 더 보일지 정한다.</summary>
    public void SetRoom(double left, double right) => _fade.SetRoom(left, right);

    /// <summary>넘어가는 모습 없이 바로 바꾼다.</summary>
    public void Show(LoadedImageSurface? art)
    {
        LetGo();
        Put(_front, art);
        Settle();
    }

    /// <summary>같은 곡의 그림이 바뀌었다. 넘어가거나 끌리는 중이어도 움직임은 그대로 두고 그림만 바꾼다.</summary>
    public void Replace(LoadedImageSurface? art) => Put(_front, art);

    /// <summary>옆으로 넘기며 바꾼다. 넘어가는 중에 또 부르면 그 자리에서 이어서 넘긴다.</summary>
    /// <param name="back">true면 왼쪽에서, false면 오른쪽에서 들어온다.</param>
    public void Slide(LoadedImageSurface? art, bool back)
    {
        if (!_system.AnimationsEnabled || ActualWidth == 0) { Show(art); return; }

        (_front, _back) = (_back, _front);
        Put(_front, art);
        float away = Away(back);
        bool ready = _ready && _side == back;       // 끌면서 이미 들어오던 그림이면 그 자리와 진하기에서 이어진다
        LetGo();
        Launch(-away - _dragged);
        Run(() =>
        {
            Move(_front, ready ? null : away, 0, ready ? null : 0, 1);
            Move(_back, null, -away, null, 0);
            Return();       // 끌어서 넘긴 것이면 끌린 자리에서 이어진다
        });
    }

    /// <summary>끌려 간 그림을 제자리로 돌려보낸다. 아직 끌고 있으면 그대로 둔다.</summary>
    public void Settle()
    {
        if (_dragging || _side is null) return;
        Launch(-_dragged);
        Run(() =>
        {
            Return();
            ElementCompositionPreview.GetElementVisual(_front).StartAnimation("Opacity", Ease(null, 1, SlideTime));
            ElementCompositionPreview.GetElementVisual(_back).StartAnimation("Opacity", Ease(null, 0, SlideTime));
        });
    }

    /// <summary>끄는 쪽에서 들어올 그림을 옆에 붙인다. 그사이 놓았거나 방향을 바꿨으면 그대로 두고 false.</summary>
    public bool Prepare(LoadedImageSurface? art, bool back)
    {
        if (!_dragging || _side != back) return false;
        Put(_back, art);
        ElementCompositionPreview.GetElementVisual(_back).Properties.InsertVector3("Translation", new(Away(back), 0, 0));
        _ready = true;
        return true;
    }

    private void Put(ArtCard card, LoadedImageSurface? art)
    {
        var old = card.Art;
        card.Art = art;
        Discard(old);
    }

    /// <summary>다 쓴 그림을 닫는다. 지금 붙어 있는 그림이면 그대로 둔다.</summary>
    public void Discard(LoadedImageSurface? art)
    {
        if (art != _first.Art && art != _second.Art) art?.Dispose();
    }

    // 들어올 그림이 기다리는 자리
    private float Away(bool back) => ((float)_front.Width + Gap) * (back ? -1 : 1);

    // 끌다 놓은 그림은 놓을 때의 빠르기로 출발해, 천천히 끌다 놓아도 갑자기 튀어 나가지 않는다
    private void Launch(double distance)
    {
        const double First = 0.3;
        double pace = _side is null || distance == 0 ? 0 : _speed * SlideTime.TotalSeconds / distance;
        _launch = _side is null ? new(0.25f, 0.1f) : new((float)First, (float)(First * Math.Clamp(pace, 0, 3)));
    }

    private void Run(Action start)
    {
        int motion = ++_motions;
        _fade.On = true;
        var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        start();
        batch.End();
        batch.Completed += (_, _) =>
        {
            if (motion != _motions) return;     // 그사이 다시 움직이기 시작했다
            _fade.On = false;
            Put(_back, null);       // 큰 그림을 붙잡아 두지 않는다
            Stopped?.Invoke();
        };
    }

    // 시작 값이 null이면 지금 있는 자리와 진하기에서 출발한다
    private void Move(ArtCard card, float? fromX, float toX, float? fromOpacity, float toOpacity)
    {
        var visual = ElementCompositionPreview.GetElementVisual(card);
        visual.StartAnimation("Translation.X", Ease(fromX, toX, SlideTime));
        visual.StartAnimation("Opacity", Ease(fromOpacity, toOpacity, SlideTime));
    }

    // 여기까지 끌면 들어올 그림이 한가운데에 온다
    private float Reach => Math.Abs(Away(false)) * (Forward ? 1 : RestScale);

    private ScalarKeyFrameAnimation Ease(float? from, float to, TimeSpan time)
    {
        var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.Duration = time;
        if (from is { } start) animation.InsertKeyFrame(0, start);
        animation.InsertKeyFrame(1, to, _compositor.CreateCubicBezierEasingFunction(_launch, new Vector2(0.2f, 1)));
        return animation;
    }

    // ------------------------------------------------------------ 끌어서 넘기기

    protected override void OnPointerPressed(PointerRoutedEventArgs e)
    {
        var at = e.GetCurrentPoint(this);
        if (_grabX is not null || !at.Properties.IsLeftButtonPressed || !CapturePointer(e.Pointer)) return;
        (_grabX, _grabTime) = (at.Position.X, at.Timestamp);
    }

    protected override void OnPointerMoved(PointerRoutedEventArgs e)
    {
        if (_grabX is not { } from) return;
        float x = (float)(e.GetCurrentPoint(this).Position.X - from);
        if (!_dragging)
        {
            if (Math.Abs(x) < GrabScroll.Threshold) return;
            _dragging = true;
            _motions++;             // 앞서 넘어가던 것이 끝나도 흐린 끝을 거두지 않게 한다
            _fade.On = true;
            if (_side is null) StartFollowing();        // 넘길 그림을 기다리는 사이 다시 잡았으면 이미 따라가는 중이다
        }
        if (_side != x > 0)
        {
            (_side, _ready) = (x > 0, false);
            Peeking?.Invoke(x > 0);
        }
        _wanted = Math.Clamp(x, -Reach, Reach);
    }

    // 앱이 바꾼 자리는 화면에 초당 40번쯤만 전해져서, 앱이 직접 옮기면 천천히 끌 때 끊겨 보인다.
    // 그래서 자리와 빠르기만 알려 주고, 그 사이의 자리는 화면을 그리는 쪽이 프레임마다 셈하게 한다
    private void StartFollowing()
    {
        (_held, _spare) = (_spare, _held);
        _began = _followed = TimeSpan.Zero;
        _track.InsertVector3("Motion", Vector3.Zero);

        const float Long = 1000;
        var time = _compositor.CreateScalarKeyFrameAnimation();
        time.Duration = TimeSpan.FromSeconds(Long);
        time.InsertKeyFrame(0, Lead);
        time.InsertKeyFrame(1, Long + Lead, _compositor.CreateLinearEasingFunction());
        _track.StartAnimation("Time", time);
        var place = _compositor.CreateExpressionAnimation("track.Motion.X + track.Motion.Y * Clamp(track.Time - track.Motion.Z, -0.1, 0.1)");
        place.SetReferenceParameter("track", _track);
        _held.StartAnimation("Translation.X", place);
        CompositionTarget.Rendering += Follow;
    }

    // 그림을 마우스 쪽으로 당긴다. 용수철처럼 당기되 넘치지 않게 멈춘다 (임계 감쇠).
    // 끌린 만큼 지금 그림은 옅어지고 들어올 그림은 진해진다. 넘어가는 모습을 손으로 움직이는 셈이다
    private void Follow(object? sender, object e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (_began == TimeSpan.Zero) _began = _followed = now;
        double dt = (now - _followed).TotalSeconds, left = _dragged - _wanted, push = (_speed + Pull * left) * dt, fade = Math.Exp(-Pull * dt);
        _followed = now;
        (_dragged, _speed) = (_wanted + (left + push) * fade, (_speed - Pull * push) * fade);
        _track.InsertVector3("Motion", new((float)_dragged, (float)_speed, (float)(now - _began).TotalSeconds));
        float share = _ready ? (float)Math.Min(1, Math.Abs(_dragged) / Reach) : 0;
        ElementCompositionPreview.GetElementVisual(_front).Opacity = 1 - share;
        ElementCompositionPreview.GetElementVisual(_back).Opacity = share;
    }

    // 끌린 그림을 지금 보이는 자리에서 제자리로 돌려보낸다
    private void Return()
    {
        if (_side is null) return;
        CompositionTarget.Rendering -= Follow;
        _held.StartAnimation("Translation.X", Ease(null, 0, SlideTime));
        _track.StopAnimation("Time");
        (_wanted, _dragged, _speed, _side, _ready) = (0, 0, 0, null, false);
    }

    protected override void OnPointerReleased(PointerRoutedEventArgs e)
    {
        bool dragged = _dragging;
        ulong held = e.GetCurrentPoint(this).Timestamp - _grabTime;
        LetGo();
        if (!dragged) return;
        float far = Math.Abs(_wanted);
        if (far > _front.Width * SwipeShare || far > FlickLength && held < FlickTime) Swiped?.Invoke(_wanted > 0);
        else Settle();
    }

    protected override void OnPointerCaptureLost(PointerRoutedEventArgs e)
    {
        if (_grabX is null) return;     // 스스로 놓았다
        LetGo();
        Settle();
    }

    private void LetGo()
    {
        if (_grabX is null) return;
        _grabX = null;
        _dragging = false;
        ReleasePointerCaptures();
    }
}
