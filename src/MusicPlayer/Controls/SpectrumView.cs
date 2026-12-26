using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using MusicPlayer.Appearance;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary>
/// 재생 중 계속 움직이는 스펙트럼. 막대는 바닥선에서 위로 뻗고, 아래에는 물에 비친 듯 짧고 흐린 반사가 생긴다.
/// 매 프레임 막대 높이만 바꾸고 그리기는 GPU(Composition)가 한다.
/// </summary>
public sealed partial class SpectrumView : UserControl
{
    private const float Pitch = 3, BarWidth = 1.5f, Rest = 0.02f;
    private const float FloorAt = 0.66f;        // 바닥선의 높이 비율. 그 아래가 반사 자리
    private const float FloorGap = 2;           // 막대와 반사 사이 틈
    private const float GlowWidth = 26, GlowRest = 0.1f;
    private const int BarsPerGlow = 2;          // 넓은 빛이 막대마다 겹치면 GPU를 많이 써서, 이웃한 막대끼리 하나를 나눠 쓴다. 셋부터는 사이가 어두워 보인다
    private const float MinMove = 0.25f;        // 막대 끝이 이보다 적게(픽셀) 움직이면 그대로 둔다
    private const double RiseSeconds = 0.025, FallSeconds = 0.13;

    private const int LineSteps = 12;

    // 그라데이션 한 점. White는 흰색을 섞는 비율
    private readonly record struct FadeStop(float At, byte Alpha, float White = 0);

    // 위에서 아래로. 네온과 위치가 같아야 색만 바꿔 칠할 수 있다
    private static readonly FadeStop[] BarFade = [new(0, 130), new(0.35f, 240), new(1, 255)];
    private static readonly FadeStop[] NeonBarFade = [new(0, 180, 0.35f), new(0.35f, 240, 0.22f), new(1, 255)];
    private static readonly FadeStop[] MirrorFade = [new(0, 92), new(0.5f, 42), new(1, 0)];
    // 타원의 가운데에서 가장자리로
    private static readonly FadeStop[] GlowFade = [new(0, 70), new(0.45f, 29), new(1, 0)];
    private static readonly FadeStop[] NeonGlowFade = [new(0, 103), new(0.45f, 44), new(1, 0)];

    private readonly Grid _root = new();
    private readonly Compositor _compositor;
    private readonly ContainerVisual _layer;
    private readonly SpriteVisual _line;
    private readonly CompositionColorGradientStop[] _lineStops = new CompositionColorGradientStop[LineSteps + 1];
    // 부수고 새로 만드는 일이 느려서, 창이 줄어 남는 것은 감춰 두었다가 다시 쓴다. 보이는 막대 수는 _level의 길이다
    private readonly List<SpriteVisual> _bars = [], _mirrors = [], _glows = [];
    private float[] _target = [], _level = [], _shown = [];      // 목표 높이, 지금 높이, 화면에 그려 둔 높이
    private float _minMove;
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
            if (value.Neon == _look.Neon && value.Colors.SequenceEqual(_look.Colors)) return;
            _look = value;
            Paint();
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
        ElementCompositionPreview.SetElementChildVisual(_root, _layer);

        // 최대화하면 재생목록 폭이 뒤따라 정해지며 크기가 두 번 바뀐다. 배치가 다 끝난 다음 한 번만 만든다
        SizeChanged += (_, _) => _resized = true;
        LayoutUpdated += (_, _) =>
        {
            if (!_resized) return;
            _resized = false;
            Build();
        };
        _loop = new FrameLoop(this, Step);
        Paint();
    }

    /// <summary>재생이 시작되면 호출한다. 멈추면 막대가 가라앉은 뒤 스스로 쉰다.</summary>
    public void Start() => _loop.Start();

    public void Stop() => _loop.Stop();

    /// <inheritdoc cref="FrameLoop.Paused" />
    public bool Paused { set => _loop.Paused = value; }

    private static int Glows(int bars) => (bars + BarsPerGlow - 1) / BarsPerGlow;

    private void Build()
    {
        float w = (float)ActualWidth, h = (float)ActualHeight;
        if (w < Pitch || h < 8) return;
        float floor = MathF.Round(h * FloorAt);
        _layer.Size = new Vector2(w, h);
        _line.Size = new Vector2(w, 1);
        _line.Offset = new Vector3(0, floor, 0);

        int n = (int)(w / Pitch);
        int before = _level.Length;
        if (n != before)
        {
            _target = new float[n];
            _level = new float[n];
            _shown = new float[n];
            while (_bars.Count < n)
            {
                _bars.Add(AddBar(BarFade));
                _mirrors.Add(AddBar(MirrorFade));
            }
            while (_glows.Count < Glows(n)) _glows.Add(AddGlow());
            for (int i = Math.Min(n, before); i < Math.Max(n, before); i++) _bars[i].IsVisible = _mirrors[i].IsVisible = i < n;
            for (int i = 0; i < _glows.Count; i++) _glows[i].IsVisible = i < Glows(n);
            Paint();
        }
        _minMove = MinMove / floor;
        float left = MathF.Floor((w - n * Pitch) / 2);
        for (int i = 0; i < n; i++)
        {
            float x = left + i * Pitch;
            _bars[i].Size = new Vector2(BarWidth, floor);
            _bars[i].Offset = new Vector3(x, 0, 0);
            _bars[i].CenterPoint = new Vector3(0, floor, 0);        // 바닥선을 기준으로 위로 자란다
            _mirrors[i].Size = new Vector2(BarWidth, h - floor - FloorGap);
            _mirrors[i].Offset = new Vector3(x, floor + FloorGap, 0);
            SetBar(i);
        }
        for (int i = 0; i < Glows(n); i++)
        {
            // 막대 전체를 감싸는 타원. 바닥선 아래로 조금 내려와 반사도 함께 비춘다
            float middle = left + (i * BarsPerGlow + (BarsPerGlow - 1) / 2f) * Pitch + BarWidth / 2;
            _glows[i].Size = new Vector2(GlowWidth, floor * 1.45f);
            _glows[i].Offset = new Vector3(middle - GlowWidth / 2, -floor * 0.15f, 0);
            _glows[i].CenterPoint = new Vector3(0, floor * 1.15f, 0);
            SetGlow(i);
        }
    }

    private void SetBar(int i)
    {
        _shown[i] = _level[i];
        _bars[i].Scale = _mirrors[i].Scale = new Vector3(1, Math.Max(_level[i], Rest), 1);
    }

    private void SetGlow(int i)
    {
        var bars = _shown.AsSpan(i * BarsPerGlow, Math.Min(BarsPerGlow, _shown.Length - i * BarsPerGlow));
        float level = 0;
        foreach (float bar in bars) level += bar / bars.Length;
        // 낮은 막대는 빛도 옅게. 그러지 않으면 바닥에 굵은 띠가 생긴다
        _glows[i].Scale = new Vector3(1, Math.Max(level, GlowRest), 1);
        _glows[i].Opacity = Math.Min(1, 0.22f + level * 1.6f);
    }

    private bool Step(double dt)
    {
        bool live = Source?.Invoke(_target) == true;
        if (!live) Array.Clear(_target);
        float rise = (float)(1 - Math.Exp(-dt / RiseSeconds)), fall = (float)(1 - Math.Exp(-dt / FallSeconds));
        float highest = 0;
        int moved = -1;         // 막대가 움직여 다시 맞춰야 하는 빛
        for (int i = 0; i < _level.Length; i++)
        {
            float gap = _target[i] - _level[i];
            _level[i] += gap * (gap > 0 ? rise : fall);
            highest = Math.Max(highest, _level[i]);
            if (Math.Abs(_level[i] - _shown[i]) >= _minMove)
            {
                SetBar(i);
                moved = i / BarsPerGlow;
            }
            if (moved == i / BarsPerGlow && (i % BarsPerGlow == BarsPerGlow - 1 || i == _level.Length - 1)) SetGlow(moved);
        }
        return live || highest >= 0.004f;
    }

    // ------------------------------------------------------------ 색

    private void Paint()
    {
        for (int i = 0; i <= LineSteps; i++)
            _lineStops[i].Color = WithAlpha(ColorAt((float)i / LineSteps), (byte)(i is 0 or LineSteps ? 0 : 150));

        for (int i = 0; i < _level.Length; i++)
        {
            var color = ColorAt((i + 0.5f) / _level.Length);
            Tint(_bars[i], color, _look.Neon ? NeonBarFade : BarFade);
            Tint(_mirrors[i], color, MirrorFade);
        }
        for (int i = 0; i < Glows(_level.Length); i++)
            Tint(_glows[i], ColorAt((i + 0.5f) * BarsPerGlow / _level.Length), _look.Neon ? NeonGlowFade : GlowFade);
    }

    private SpriteVisual AddBar(FadeStop[] fade)
    {
        var brush = _compositor.CreateLinearGradientBrush();
        brush.EndPoint = new Vector2(0, 1);
        foreach (var stop in fade) brush.ColorStops.Add(_compositor.CreateColorGradientStop(stop.At, default));
        var bar = _compositor.CreateSpriteVisual();
        bar.Brush = brush;
        _layer.Children.InsertAtTop(bar);
        return bar;
    }

    // DropShadow를 쓴 LayerVisual은 색을 바꿀 때 통째로 안 그려지는 일이 있어서, 빛을 직접 그린다
    private SpriteVisual AddGlow()
    {
        var brush = _compositor.CreateRadialGradientBrush();
        foreach (var stop in GlowFade) brush.ColorStops.Add(_compositor.CreateColorGradientStop(stop.At, default));
        var glow = _compositor.CreateSpriteVisual();
        glow.Brush = brush;
        _layer.Children.InsertAtBottom(glow);
        return glow;
    }

    private static void Tint(SpriteVisual bar, Color color, FadeStop[] fade)
    {
        var stops = ((CompositionGradientBrush)bar.Brush).ColorStops;
        for (int i = 0; i < fade.Length; i++) stops[i].Color = WithAlpha(Mix(color, White, fade[i].White), fade[i].Alpha);
    }

    private Color ColorAt(float x)
    {
        var colors = _look.Colors;
        float at = Math.Clamp(x, 0, 1) * (colors.Length - 1);
        int k = Math.Min((int)at, colors.Length - 2);
        return Mix(colors[k], colors[k + 1], at - k);
    }

    private static Color White => Color.FromArgb(255, 255, 255, 255);

    private static Color Mix(Color a, Color b, float t)
    {
        byte Lerp(byte p, byte q) => (byte)(p + (q - p) * t);
        return Color.FromArgb(255, Lerp(a.R, b.R), Lerp(a.G, b.G), Lerp(a.B, b.B));
    }

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
}
