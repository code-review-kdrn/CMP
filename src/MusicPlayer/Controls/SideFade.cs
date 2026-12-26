using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace MusicPlayer.Controls;

/// <summary>
/// 옆으로 넘어가는 것이 양옆 끝에서 서서히 투명해지게 한다. 넘어가는 동안 원래 요소를 감추고 투명도를 입힌 그림을 대신 그린다 (EdgeFade와 같은 방식).
/// 멈춰 있을 때는 원래 요소를 그대로 보여주어 더 드는 비용이 없다.
/// </summary>
internal sealed class SideFade
{
    private const float FadeLength = 48;    // 양옆 끝에서 흐려지는 길이

    private readonly FrameworkElement _area;
    private readonly Visual _source;
    private readonly InsetClip _clip;
    private readonly CompositionVisualSurface _surface;
    private readonly SpriteVisual _faded;   // 넘어가는 동안 원래 요소 대신 보이는 것

    /// <param name="area">넘어가는 것이 담긴 요소. 이 밖은 SetRoom만큼만 보인다</param>
    /// <param name="canvas">area와 같은 자리에 겹친 빈 요소. 여기에 대신 그린다</param>
    /// <param name="above">위아래로 더 보일 자리</param>
    /// <param name="motion">제자리에서 멀어진 거리를 Away에 담은 것. 이만큼까지만 끝이 흐려져, 멈출 때는 흐린 곳이 남지 않는다</param>
    public SideFade(FrameworkElement area, UIElement canvas, float above, CompositionPropertySet motion)
    {
        _area = area;
        _source = ElementCompositionPreview.GetElementVisual(area);
        var compositor = _source.Compositor;
        _source.Clip = _clip = compositor.CreateInsetClip();
        _clip.TopInset = _clip.BottomInset = -above;

        _surface = compositor.CreateVisualSurface();
        _surface.SourceVisual = _source;
        _faded = compositor.CreateSpriteVisual();
        _faded.IsVisible = false;
        ElementCompositionPreview.SetElementChildVisual(canvas, _faded);

        const string Length = "Min(Length, motion.Away) / Max(1, area.Size.X)";
        var mask = compositor.CreateLinearGradientBrush();
        (mask.StartPoint, mask.EndPoint) = (Vector2.Zero, Vector2.UnitX);
        mask.ColorStops.Add(compositor.CreateColorGradientStop(0, Colors.Transparent));
        mask.ColorStops.Add(Moving(Length));
        mask.ColorStops.Add(Moving($"1 - {Length}"));
        mask.ColorStops.Add(compositor.CreateColorGradientStop(1, Colors.Transparent));
        var brush = compositor.CreateMaskBrush();
        brush.Source = compositor.CreateSurfaceBrush(_surface);
        brush.Mask = mask;
        _faded.Brush = brush;

        area.SizeChanged += (_, _) => Place();

        CompositionColorGradientStop Moving(string offset)
        {
            var stop = compositor.CreateColorGradientStop(0, Colors.White);
            var expression = compositor.CreateExpressionAnimation(offset);
            expression.SetScalarParameter("Length", FadeLength);
            expression.SetReferenceParameter("motion", motion);
            expression.SetReferenceParameter("area", _faded);
            stop.StartAnimation("Offset", expression);
            return stop;
        }
    }

    public bool On { set => (_source.Opacity, _faded.IsVisible) = (value ? 0 : 1, value); }

    /// <summary>넘어가는 것이 영역의 양옆 밖으로 얼마나 더 보일지 정한다.</summary>
    public void SetRoom(double left, double right)
    {
        (_clip.LeftInset, _clip.RightInset) = ((float)-left, (float)-right);
        Place();
    }

    // 잘리는 영역과 똑같은 자리에 그린다
    private void Place()
    {
        var corner = new Vector2(_clip.LeftInset, _clip.TopInset);
        _surface.SourceOffset = corner;
        _faded.Offset = new(corner, 0);
        _surface.SourceSize = _faded.Size = Vector2.Max(Vector2.Zero, _area.ActualSize - corner - new Vector2(_clip.RightInset, _clip.BottomInset));
    }
}
