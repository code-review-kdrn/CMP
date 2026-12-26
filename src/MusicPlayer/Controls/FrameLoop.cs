using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace MusicPlayer.Controls;

/// <summary>
/// 재생하는 동안 화면을 계속 움직이는 반복. 한 프레임을 그릴 때마다 창 전체를 다시 내보내는 비용이 들기 때문에,
/// 보이지 않는 동안(숨겨진 요소, 최소화한 창)에는 쉬고 주사율이 높은 모니터에서는 프레임을 건너뛴다.
/// </summary>
public sealed class FrameLoop
{
    private const double MinSeconds = 0.0105;       // 95Hz까지는 매 프레임, 120Hz는 60번, 144Hz는 72번
    private const double SparseSeconds = 0.0245;    // 60Hz는 30번, 75Hz는 37번, 120Hz는 40번, 144Hz는 36번

    private readonly FrameworkElement _owner;
    private readonly Func<double, bool> _step;
    private bool _wanted, _running;
    private TimeSpan _last;

    /// <param name="owner">움직이는 요소. 보이지 않으면 반복을 쉰다.</param>
    /// <param name="step">지난 프레임부터 흐른 시간(초)을 받아 화면을 바꾼다. 더 움직일 것이 없으면 false를 돌려준다.</param>
    public FrameLoop(FrameworkElement owner, Func<double, bool> step)
    {
        (_owner, _step) = (owner, step);
        owner.Loaded += (_, _) => { owner.XamlRoot.Changed += OnRootChanged; Update(); };
        owner.Unloaded += (_, _) => Stop();
        owner.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => Update());
    }

    public void Start() { _wanted = true; Update(); }

    public void Stop() { _wanted = false; Update(); }

    /// <summary>true인 동안 그 자리에 멈춰 있다가, false가 되면 이어서 움직인다.</summary>
    public bool Paused { get; set { field = value; Update(); } }

    /// <summary>true면 부하를 줄이려고 절반쯤만 움직인다.</summary>
    public bool Sparse { get; set; }

    private bool Visible => _owner.Visibility == Visibility.Visible && _owner.XamlRoot is { IsHostVisible: true };

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs e) => Update();

    private void Update()
    {
        bool run = _wanted && !Paused && Visible;
        if (run == _running) return;
        _running = run;
        _last = TimeSpan.Zero;
        if (run) CompositionTarget.Rendering += OnRendering;
        else CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, object e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        double least = Sparse ? SparseSeconds : MinSeconds;
        double dt = _last == TimeSpan.Zero ? least : (now - _last).TotalSeconds;       // 첫 프레임은 건너뛰지 않는다
        if (dt < least) return;
        _last = now;
        if (!_step(Math.Min(dt, 0.1))) Stop();
    }
}
