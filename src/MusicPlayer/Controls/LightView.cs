using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Appearance;
using MusicPlayer.Playback;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary><see cref="LightPainter"/>가 그린 그림을 화면에 내보낸다. 그림 한 장과 뒤에 깔리는 빛 두 장을 매 프레임 GPU에 올린다.</summary>
public sealed partial class LightView : UserControl
{
    private readonly Grid _root = new(), _stage = new();
    private readonly Canvas _words = new();
    private readonly SpriteVisual _sprite;
    private readonly PixelSurface _picture;
    private readonly LightCanvas _canvas = new();
    private readonly LightGlow _glow;
    private readonly FrameLoop _loop;
    private SpectrumLook _look = new(SpectrumPalettes.All[0].Colors, false);
    private LightInk _ink;
    private LightPainter? _painter;
    private bool _resized;
    private float _scale;

    public ISoundSource? Source { get; set; }

    /// <summary>그릴 시각화. null이면 쓰던 메모리를 돌려준다.</summary>
    public LightPainter? Painter
    {
        get => _painter;
        set
        {
            _painter = value;
            if (value is not null) { Build(); return; }
            _loop.Stop();
            _words.Children.Clear();
            _canvas.Use([], 0, 0, 1);
            _picture.Resize(0, 0);
            _picture.Release();
            _glow.Release();
        }
    }

    /// <summary>왼쪽에서 오른쪽으로 이어지는 색과 그리는 방식.</summary>
    public SpectrumLook Look
    {
        get => _look;
        set
        {
            if (value == _look with { Colors = value.Colors } && value.Colors.SequenceEqual(_look.Colors)) return;
            bool rebuild = value.Full != _look.Full;
            _look = value;
            _ink = new LightInk(value);
            _loop.Sparse = !value.Full;
            if (rebuild) { Build(); return; }
            Write();
            Draw();
        }
    }

    public LightView()
    {
        _ink = new LightInk(_look);
        _root.Children.Add(_stage);
        _root.Children.Add(_words);
        Content = _root;
        IsHitTestVisible = false;
        var compositor = ElementCompositionPreview.GetElementVisual(_stage).Compositor;
        _picture = new PixelSurface(compositor, CompositionBitmapInterpolationMode.Linear);
        _picture.Brush.Stretch = CompositionStretch.Fill;
        _sprite = compositor.CreateSpriteVisual();
        _sprite.Brush = _picture.Brush;
        _glow = new LightGlow(compositor);
        var layer = compositor.CreateContainerVisual();
        layer.Children.InsertAtTop(_glow.Visual);
        layer.Children.InsertAtTop(_sprite);
        ElementCompositionPreview.SetElementChildVisual(_stage, layer);

        // 크기가 이어서 바뀌면 배치가 다 끝난 다음 한 번만 만든다 (SpectrumView와 같다)
        SizeChanged += (_, _) => _resized = true;
        LayoutUpdated += (_, _) =>
        {
            if (!_resized) return;
            _resized = false;
            Build();
        };
        Loaded += (_, _) => XamlRoot.Changed += (root, _) => { if ((float)root.RasterizationScale != _scale) Build(); };
        _loop = new FrameLoop(this, Step);
    }

    /// <summary>재생이 시작되면 호출한다. 멈추면 가라앉은 뒤 스스로 쉰다.</summary>
    public void Start() { if (_painter is not null) _loop.Start(); }

    public void Stop() => _loop.Stop();

    /// <inheritdoc cref="FrameLoop.Paused" />
    public bool Paused { set => _loop.Paused = value; }

    private void Build()
    {
        float w = (float)ActualWidth, h = (float)ActualHeight;
        if (_painter is null || XamlRoot is null || w < 40 || h < 8) return;
        _scale = (float)XamlRoot.RasterizationScale;
        float scale = _look.Full ? Math.Clamp(_scale, 1, _painter.MaxScale) : 1;
        int columns = (int)MathF.Ceiling(w * scale), rows = (int)MathF.Ceiling(h * scale);
        _picture.Resize(columns, rows);
        _canvas.Use(_picture.Pixels, columns, rows, scale);
        _sprite.Size = new Vector2(columns, rows) / scale;
        _glow.Visual.IsVisible = _look.Full;
        if (_look.Full) _glow.Resize(_canvas);
        else _glow.Release();
        _painter.Resize(w, h, _look.Full);
        Write();
        Draw();
    }

    private bool Step(double dt)
    {
        if (_painter is null) return false;
        bool moving = _painter.Step(Source, (float)dt);
        Draw();
        return moving;
    }

    private void Draw()
    {
        if (_painter is null || _canvas.Columns == 0) return;
        _canvas.Clear();
        _painter.Draw(_canvas, _ink);
        _picture.Upload();
        if (!_look.Full) return;
        _glow.Read(_picture.Pixels, _canvas);
        _painter.Shine(_glow, _canvas, _ink);
        var (near, far) = _painter.Glow;
        _glow.Upload(near * _ink.Strength, far * _ink.Strength);
    }

    // 눈금의 숫자처럼 움직이지 않는 글자
    private void Write()
    {
        _words.Children.Clear();
        if (_painter is null || _canvas.Columns == 0) return;
        foreach (var label in _painter.Labels)
        {
            uint color = _ink.PaleAt(label.Hue);
            var text = new TextBlock
            {
                Text = label.Text, FontSize = label.Size, FontWeight = FontWeights.SemiBold, Opacity = label.Opacity,
                Foreground = new SolidColorBrush(Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color)),
            };
            AutomationProperties.SetAccessibilityView(text, AccessibilityView.Raw);
            text.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(text, label.X - text.DesiredSize.Width / 2);
            Canvas.SetTop(text, label.Y - text.DesiredSize.Height / 2);
            _words.Children.Add(text);
        }
    }
}
