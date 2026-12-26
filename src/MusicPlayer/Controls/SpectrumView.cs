using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using MusicPlayer.Appearance;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary>
/// 재생 중 계속 움직이는 스펙트럼. 막대는 바닥선에서 위로 뻗고, 아래에는 물에 비친 듯 짧고 흐린 반사가 생긴다.
/// 막대(<see cref="SpectrumBars"/>)와 둘레의 빛(<see cref="SpectrumGlow"/>)을 각각 작은 그림 한 장에 그려 GPU로 늘려 보여준다.
/// </summary>
public sealed partial class SpectrumView : UserControl
{
    private const float Pitch = 3, BarWidth = 1.5f;
    private const float FloorAt = 0.66f;        // 바닥선의 높이 비율. 그 아래가 반사 자리
    private const float FloorGap = 2;           // 막대와 반사 사이 틈
    private const float GlowStrength = 2, NeonGlowStrength = 3.2f;
    private const float MinMove = 0.25f;        // 막대 끝이 이보다 적게(픽셀) 움직이면 그대로 둔다
    private const double RiseSeconds = 0.025, FallSeconds = 0.13;

    private const int LineSteps = 12;

    // 위에서 아래로
    private static readonly FadeStop[] BarFade = [new(0, 130), new(0.35f, 240), new(1, 255)];
    private static readonly FadeStop[] NeonBarFade = [new(0, 180, 0.35f), new(0.35f, 240, 0.22f), new(1, 255)];
    private static readonly FadeStop[] MirrorFade = [new(0, 92), new(0.5f, 42), new(1, 0)];

    private readonly Grid _root = new();
    private readonly Compositor _compositor;
    private readonly ContainerVisual _layer;
    private readonly SpriteVisual _line;
    private readonly SpectrumGlow _glow;
    private readonly SpectrumBars _bars;
    private readonly CompositionColorGradientStop[] _lineStops = new CompositionColorGradientStop[LineSteps + 1];
    private float[] _target = [], _level = [], _shown = [];      // 목표 높이, 지금 높이, 화면에 그려 둔 높이
    private float _minMove, _scale;
    private bool _resized;
    private SpectrumLook _look = new(SpectrumPalettes.All[0].Colors, false);
    private readonly FrameLoop _loop;

    /// <summary>막대 높이(0~1)를 채운다. 재생 중이 아니면 false를 돌려준다.</summary>
    public Func<float[], bool>? Source { get; set; }

    /// <summary>왼쪽에서 오른쪽으로 고르게 이어지는 그라데이션 색(2개 이상)과 그리는 방식.</summary>
    public SpectrumLook Look
    {
        get => _look;
        set
        {
            if (value == _look with { Colors = value.Colors } && value.Colors.SequenceEqual(_look.Colors)) return;
            _look = value;
            _loop.Sparse = !value.Full;
            Paint();
            Draw();
        }
    }

    public SpectrumView()
    {
        Content = _root;
        IsHitTestVisible = false;
        _compositor = ElementCompositionPreview.GetElementVisual(_root).Compositor;

        _layer = _compositor.CreateContainerVisual();
        _line = _compositor.CreateSpriteVisual();
        var lineBrush = _compositor.CreateLinearGradientBrush();
        lineBrush.EndPoint = new Vector2(1, 0);
        for (int i = 0; i <= LineSteps; i++)
            lineBrush.ColorStops.Add(_lineStops[i] = _compositor.CreateColorGradientStop((float)i / LineSteps, default));
        _line.Brush = lineBrush;
        _layer.Children.InsertAtBottom(_line);
        _glow = new SpectrumGlow(_compositor, Pitch, BarWidth);
        _layer.Children.InsertAtBottom(_glow.Visual);
        _bars = new SpectrumBars(_compositor, Pitch, BarWidth);
        _layer.Children.InsertAtTop(_bars.Visual);
        ElementCompositionPreview.SetElementChildVisual(_root, _layer);

        // 최대화하면 재생목록 폭이 뒤따라 정해지며 크기가 두 번 바뀐다. 배치가 다 끝난 다음 한 번만 만든다
        SizeChanged += (_, _) => _resized = true;
        LayoutUpdated += (_, _) =>
        {
            if (!_resized) return;
            _resized = false;
            Build();
        };
        // 배율이 다른 모니터로 옮기면 크기는 그대로여도 픽셀에 맞춰 다시 만들어야 한다
        Loaded += (_, _) => XamlRoot.Changed += (root, _) => { if ((float)root.RasterizationScale != _scale) Build(); };
        _loop = new FrameLoop(this, Step);
        Paint();
    }

    /// <summary>재생이 시작되면 호출한다. 멈추면 막대가 가라앉은 뒤 스스로 쉰다.</summary>
    public void Start() => _loop.Start();

    public void Stop() => _loop.Stop();

    /// <inheritdoc cref="FrameLoop.Paused" />
    public bool Paused { set => _loop.Paused = value; }

    private void Build()
    {
        float w = (float)ActualWidth, h = (float)ActualHeight;
        if (w < Pitch || h < 8) return;
        float floor = MathF.Round(h * FloorAt);
        _layer.Size = new Vector2(w, h);
        _line.Size = new Vector2(w, 1);
        _line.Offset = new Vector3(0, floor, 0);

        int n = (int)(w / Pitch);
        float left = MathF.Floor((w - n * Pitch) / 2);
        _scale = (float)XamlRoot.RasterizationScale;
        _minMove = MinMove / floor;
        _glow.Resize(n, left, floor, h);
        _bars.Resize(n, left, floor, FloorGap, h, _scale);
        if (n != _level.Length)
        {
            _target = new float[n];
            _level = new float[n];
            _shown = new float[n];
            Paint();
        }
        Draw();
    }

    private void Draw()
    {
        _level.CopyTo(_shown, 0);
        _glow.Draw(_shown);
        _bars.Draw(_shown);
    }

    private bool Step(double dt)
    {
        bool live = Source?.Invoke(_target) == true;
        if (!live) Array.Clear(_target);
        float rise = (float)(1 - Math.Exp(-dt / RiseSeconds)), fall = (float)(1 - Math.Exp(-dt / FallSeconds));
        float highest = 0;
        bool moved = false;
        for (int i = 0; i < _level.Length; i++)
        {
            float gap = _target[i] - _level[i];
            _level[i] += gap * (gap > 0 ? rise : fall);
            highest = Math.Max(highest, _level[i]);
            moved |= Math.Abs(_level[i] - _shown[i]) >= _minMove;
        }
        if (moved) Draw();
        return live || highest >= 0.004f;
    }

    // ------------------------------------------------------------ 색

    private void Paint()
    {
        for (int i = 0; i <= LineSteps; i++)
            _lineStops[i].Color = WithAlpha(ColorAt((float)i / LineSteps), (byte)(i is 0 or LineSteps ? 0 : 150));

        _bars.Paint(ColorAt, _look.Neon ? NeonBarFade : BarFade, _look.Full ? MirrorFade : []);
        _glow.Enabled = _look.Full;
        _glow.Paint(ColorAt, _look.Neon ? NeonGlowStrength : GlowStrength);
    }

    private Color ColorAt(float x)
    {
        var colors = _look.Colors;
        float at = Math.Clamp(x, 0, 1) * (colors.Length - 1);
        int k = Math.Min((int)at, colors.Length - 2);
        return Mix(colors[k], colors[k + 1], at - k);
    }

    private static Color Mix(Color a, Color b, float t)
    {
        byte Lerp(byte p, byte q) => (byte)(p + (q - p) * t);
        return Color.FromArgb(255, Lerp(a.R, b.R), Lerp(a.G, b.G), Lerp(a.B, b.B));
    }

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
}
