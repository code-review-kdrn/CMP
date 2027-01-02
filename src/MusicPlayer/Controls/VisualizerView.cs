using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MusicPlayer.Appearance;
using MusicPlayer.Playback;
using Windows.UI.ViewManagement;

namespace MusicPlayer.Controls;

/// <summary>
/// 설정에서 고른 시각화를 보여준다. 스펙트럼은 <see cref="SpectrumView"/>가, 나머지는 모두 <see cref="LightView"/>가 그린다.
/// 고르지 않은 쪽은 만들지 않거나 숨겨서, 움직이지도 메모리를 쓰지도 않게 한다.
/// </summary>
public sealed partial class VisualizerView : UserControl
{
    private const double OutSeconds = 0.18, InSeconds = 0.35;      // 사라지고 나타나는 시간

    private readonly Grid _root = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(OutSeconds) };
    private readonly UISettings _system = new();
    private SpectrumView? _spectrum;
    private LightView? _light;
    private ISoundSource? _source;
    private SpectrumLook _look = new(SpectrumPalettes.All[0].Colors, false);
    private Visualizer? _shown, _wanted;        // 지금 보이는 것과, 다음에 보일 것
    private bool _paused;

    public VisualizerView()
    {
        Content = _root;
        IsHitTestVisible = false;
        // 숨으면 안의 것도 쉬게 한다. FrameLoop는 바로 그 요소가 숨었는지만 본다
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => ShowChosen());
        _timer.Tick += (_, _) => Change();
    }

    public void Attach(ISoundSource source) => _source = source;

    /// <summary>보여줄 시각화와 그 색. 시각화가 바뀌면 지금 것이 서서히 사라진 다음 새것이 서서히 나타난다.</summary>
    public void Show(Visualizer visualizer, SpectrumLook look)
    {
        _look = look;
        if (_spectrum is not null) _spectrum.Look = look;
        if (_light is not null) _light.Look = look;
        if (visualizer == _wanted) return;
        _wanted = visualizer;
        if (_shown is null || !_system.AnimationsEnabled) { Change(); return; }
        if (_timer.IsEnabled) return;       // 사라지는 중에 또 바꾸면 마지막에 고른 것이 나온다
        Fade(0, OutSeconds);
        _timer.Start();
    }

    private void Fade(double opacity, double seconds)
    {
        _root.OpacityTransition = new() { Duration = TimeSpan.FromSeconds(seconds) };
        _root.Opacity = opacity;
    }

    private void Change()
    {
        _timer.Stop();
        if (_wanted != _shown)
        {
            _shown = _wanted;
            if (_shown!.Painter is null)
            {
                if (_spectrum is null) _root.Children.Add(_spectrum = new SpectrumView { Source = _source!.ReadSpectrum, Look = _look, Paused = _paused });
                if (_light is not null) _light.Painter = null;
            }
            else
            {
                if (_light is null) _root.Children.Add(_light = new LightView { Source = _source, Look = _look, Paused = _paused });
                _light.Painter = _shown.Painter();
            }
            ShowChosen();
            Start();        // 재생 중이 아니면 한 번 그리고 스스로 쉰다
        }
        Fade(1, InSeconds);
    }

    private void ShowChosen()
    {
        bool spectrum = _shown is { Painter: null };
        if (_spectrum is not null) _spectrum.Visibility = spectrum ? Visibility : Visibility.Collapsed;
        if (_light is not null) _light.Visibility = spectrum ? Visibility.Collapsed : Visibility;
    }

    /// <summary>재생이 시작되면 호출한다. 멈추면 가라앉은 뒤 스스로 쉰다.</summary>
    public void Start()
    {
        if (_shown is { Painter: null }) _spectrum?.Start();
        else _light?.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        _spectrum?.Stop();
        _light?.Stop();
    }

    /// <inheritdoc cref="FrameLoop.Paused" />
    public bool Paused
    {
        set
        {
            _paused = value;
            if (_spectrum is not null) _spectrum.Paused = value;
            if (_light is not null) _light.Paused = value;
        }
    }
}
