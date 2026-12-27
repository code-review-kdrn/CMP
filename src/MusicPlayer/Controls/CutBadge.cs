using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MusicPlayer.Controls;

/// <summary>
/// 글자 자리가 뚫려 뒤가 비치는 작은 표시. 글자를 보이지 않게 그려 모양을 얻고, 그만큼 뺀 판을 대신 보여준다.
/// 모양이나 색이 바뀔 때만 다시 만든다.
/// </summary>
public sealed partial class CutBadge : UserControl
{
    private readonly TextBlock _text = new() { Foreground = new SolidColorBrush(Colors.White), FontWeight = FontWeights.Bold };
    private readonly Grid _letters = new() { Background = new SolidColorBrush(Colors.Transparent) };
    private readonly Border _hidden = new();            // 글자를 감춘다. 그리는 요소 자체가 투명하면 모양도 얻지 못한다
    private readonly ImageBrush _plate = new() { Stretch = Stretch.Fill };
    private byte[] _shape = [];                         // 글자가 있는 정도. 픽셀마다 0~255
    private int _width, _height;
    private int _turn;
    private double _scale;
    private long _watch;
    private XamlRoot? _root;

    public CutBadge()
    {
        IsTabStop = false;
        VerticalAlignment = VerticalAlignment.Center;
        _letters.Children.Add(_text);
        _hidden.Child = _letters;
        _hidden.Opacity = 0;
        Content = new Grid { Children = { new Border { CornerRadius = new CornerRadius(4), Background = _plate }, _hidden } };
        _letters.SizeChanged += (_, _) => Cut();
        Loaded += (_, _) => Watch();
        Unloaded += (_, _) => Unwatch();
    }

    public string Text
    {
        get => _text.Text;
        set
        {
            if (_text.Text == value) return;
            _text.Text = value;
            DispatcherQueue.TryEnqueue(Cut);            // 폭이 같은 글로 바뀌면 SizeChanged가 오지 않는다
        }
    }

    /// <summary>글자 둘레의 여백.</summary>
    public Thickness Inset { get => _text.Margin; set => _text.Margin = value; }

    /// <summary>판의 색. 브러시의 색이 바뀌면 따라 바뀐다.</summary>
    public SolidColorBrush Fill { get; set; } = new(Colors.White);

    // 줄은 버려지고 새로 만들어지지만 브러시와 창은 남으므로, 화면에 있는 동안에만 듣는다
    private void Watch()
    {
        Unwatch();
        _watch = Fill.RegisterPropertyChangedCallback(SolidColorBrush.ColorProperty, (_, _) => Paint());
        _root = XamlRoot;
        _root.Changed += Root_Changed;
        if (_scale != _root.RasterizationScale) Cut();
        else Paint();
    }

    private void Unwatch()
    {
        if (_root is null) return;
        _root.Changed -= Root_Changed;
        _root = null;
        Fill.UnregisterPropertyChangedCallback(SolidColorBrush.ColorProperty, _watch);
    }

    private void Root_Changed(XamlRoot root, XamlRootChangedEventArgs e)
    {
        if (_scale != root.RasterizationScale) Cut();
    }

    // 글자를 화면 배율에 맞게 그려 모양을 얻는다
    private async void Cut()
    {
        if (XamlRoot is not { } root || _letters.ActualWidth == 0) return;
        int turn = ++_turn;
        double scale = root.RasterizationScale;
        try
        {
            var drawn = new RenderTargetBitmap();
            await drawn.RenderAsync(_letters);
            byte[] pixels = (await drawn.GetPixelsAsync()).ToArray();
            if (turn != _turn || pixels.Length == 0) return;
            (_width, _height, _scale) = (drawn.PixelWidth, drawn.PixelHeight, scale);
            _shape = new byte[_width * _height];
            for (int i = 0; i < _shape.Length; i++) _shape[i] = pixels[i * 4 + 3];
            Paint();
            _hidden.Opacity = 0;
        }
        catch (Exception)
        {
            if (turn == _turn && _shape.Length == 0) _hidden.Opacity = 1;       // 그리지 못하면 판 없이 글자라도 보여준다
        }
    }

    private void Paint()
    {
        if (_shape.Length == 0) return;
        var color = Fill.Color;
        var pixels = new byte[_shape.Length * 4];
        for (int i = 0; i < _shape.Length; i++)
        {
            int left = 255 - _shape[i];
            pixels[i * 4] = (byte)(color.B * left / 255);
            pixels[i * 4 + 1] = (byte)(color.G * left / 255);
            pixels[i * 4 + 2] = (byte)(color.R * left / 255);
            pixels[i * 4 + 3] = (byte)left;
        }
        var plate = new WriteableBitmap(_width, _height);
        pixels.CopyTo(plate.PixelBuffer);
        _plate.ImageSource = plate;
    }
}
