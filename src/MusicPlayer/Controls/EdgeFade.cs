using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary>
/// 스크롤되는 내용의 위아래 끝을 서서히 투명하게 한다. 뒤가 비치는 창이라 바탕색으로 덮을 수 없어서,
/// 원래 그림을 감추고 투명도를 입힌 그림을 canvas에 대신 그린다. 입력은 원래 자리에서 그대로 받는다.
/// </summary>
public sealed class EdgeFade
{
    private const double Length = 48;

    private readonly ScrollViewer _scroller;
    private readonly FrameworkElement _content;
    private readonly CompositionVisualSurface _surface;
    private readonly CompositionLinearGradientBrush _mask;
    private readonly CompositionColorGradientStop _top, _topEnd, _bottomStart, _bottom;
    private readonly SpriteVisual _drawn;

    /// <param name="content">scroller 안에서 내용이 보이는 영역. 스크롤바는 흐려지지 않게 빼 둔다.</param>
    /// <param name="canvas">content와 같은 자리에 겹쳐 둔 빈 요소</param>
    public EdgeFade(ScrollViewer scroller, FrameworkElement content, UIElement canvas)
    {
        (_scroller, _content) = (scroller, content);
        var source = ElementCompositionPreview.GetElementVisual(content);
        var c = source.Compositor;

        _surface = c.CreateVisualSurface();
        _surface.SourceVisual = source;
        source.Opacity = 0;

        _mask = c.CreateLinearGradientBrush();
        _mask.MappingMode = CompositionMappingMode.Absolute;
        _mask.StartPoint = Vector2.Zero;
        _top = c.CreateColorGradientStop(0, Colors.White);
        _topEnd = c.CreateColorGradientStop(0, Colors.White);
        _bottomStart = c.CreateColorGradientStop(1, Colors.White);
        _bottom = c.CreateColorGradientStop(1, Colors.White);
        foreach (var stop in new[] { _top, _topEnd, _bottomStart, _bottom }) _mask.ColorStops.Add(stop);

        var brush = c.CreateMaskBrush();
        brush.Source = c.CreateSurfaceBrush(_surface);
        brush.Mask = _mask;
        _drawn = c.CreateSpriteVisual();
        _drawn.Brush = brush;
        ElementCompositionPreview.SetElementChildVisual(canvas, _drawn);

        content.SizeChanged += (_, _) => Update();
        scroller.ViewChanged += (_, _) => Update();
        scroller.RegisterPropertyChangedCallback(ScrollViewer.ScrollableHeightProperty, (_, _) => Update());
        Update();
    }

    private void Update()
    {
        var size = _content.ActualSize;
        if (size.Y <= 0) return;
        _surface.SourceSize = _drawn.Size = size;
        _mask.EndPoint = new(0, size.Y);
        _topEnd.Offset = (float)Math.Min(0.5, Length / size.Y);
        _bottomStart.Offset = 1 - _topEnd.Offset;
        // 더 넘길 내용이 남은 쪽만 흐리게 한다
        _top.Color = Shade(_scroller.VerticalOffset);
        _bottom.Color = Shade(_scroller.ScrollableHeight - _scroller.VerticalOffset);
    }

    private static Color Shade(double hidden) => Color.FromArgb((byte)(255 * (1 - Math.Clamp(hidden / Length, 0, 1))), 255, 255, 255);
}
