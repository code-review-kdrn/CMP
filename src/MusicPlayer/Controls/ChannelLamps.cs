using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace MusicPlayer.Controls;

/// <summary>채널별 소리에 맞춰 깜빡이는 등 두 개. 위가 왼쪽(L), 아래가 오른쪽(R) 채널이다.</summary>
public sealed partial class ChannelLamps : UserControl
{
    private const double LampWidth = 14, LampHeight = 3, RowHeight = 9;
    private const double LetterSize = 7;        // 한 줄 높이에 들어가는 가장 큰 크기
    private const double RiseSeconds = 0.004, FallSeconds = 0.06;

    private readonly Lamp _left, _right;
    private readonly FrameLoop _loop;

    /// <summary>왼쪽과 오른쪽 등의 밝기(0~1). 재생 중이 아니면 null을 돌려준다.</summary>
    public Func<(double Left, double Right)?>? Source { get; set; }

    public ChannelLamps()
    {
        var lamps = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _left = AddLamp(lamps, "L");
        _right = AddLamp(lamps, "R");
        Content = lamps;
        IsHitTestVisible = false;
        _loop = new FrameLoop(this, Step);
    }

    /// <summary>재생이 시작되면 호출한다. 멈추면 등이 꺼진 뒤 스스로 쉰다.</summary>
    public void Start() => _loop.Start();

    public void Stop() => _loop.Stop();

    /// <inheritdoc cref="FrameLoop.Paused" />
    public bool Paused { set => _loop.Paused = value; }

    // 꺼진 등 위에 켜진 등을 겹치고, 켜진 등의 진하기로 밝기를 나타낸다
    private static Lamp AddLamp(StackPanel lamps, string letter)
    {
        Rectangle Bar(string fill) => new()
        {
            Width = LampWidth, Height = LampHeight, RadiusX = LampHeight / 2, RadiusY = LampHeight / 2, Fill = (Brush)Application.Current.Resources[fill],
        };
        Rectangle on = Bar("OnDot"), off = Bar("OffDot");
        var name = new TextBlock
        {
            Text = letter, Width = 8, FontSize = LetterSize, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.Resources["TextSoft"],
        };
        lamps.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Height = RowHeight,
            Children = { name, new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { off, on } } },
        });
        return new Lamp(ElementCompositionPreview.GetElementVisual(on));
    }

    private bool Step(double dt)
    {
        var level = Source?.Invoke();
        _left.Follow(level?.Left ?? 0, dt);
        _right.Follow(level?.Right ?? 0, dt);
        return level is not null || _left.Lit || _right.Lit;
    }

    // XAML의 Opacity를 매 프레임 바꾸면 등 두 개뿐인데도 스펙트럼만큼 GPU를 쓴다. 그 아래의 Visual을 바로 바꾼다
    private sealed class Lamp
    {
        private const double Visible = 1 / 128.0;       // 이보다 작은 밝기 차이는 눈에 보이지 않는다

        private readonly Visual _visual;
        private double _light;
        private float _shown;

        public Lamp(Visual visual)
        {
            _visual = visual;
            _visual.Opacity = 0;
        }

        public bool Lit => _light > 0;

        public void Follow(double target, double dt)
        {
            double gap = target - _light;
            _light += gap * (1 - Math.Exp(-dt / (gap > 0 ? RiseSeconds : FallSeconds)));
            if (_light < Visible) _light = 0;
            if (Math.Abs(_light - _shown) >= Visible || _light == 0 && _shown > 0) _visual.Opacity = _shown = (float)_light;
        }
    }
}
