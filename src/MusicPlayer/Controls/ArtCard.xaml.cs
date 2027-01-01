using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace MusicPlayer.Controls;

/// <summary>유리 테두리와 그림자를 두른 앨범아트 한 장. 그림이 없으면 음표를 보여준다.</summary>
public sealed partial class ArtCard : UserControl
{
    private const float Radius = 20;        // ArtCard.xaml의 CornerRadius와 같아야 한다
    private const float Reach = 40;         // 그림자가 카드 밖으로 퍼지는 자리

    public ArtCard()
    {
        InitializeComponent();
        AddShadow();
    }

    public LoadedImageSurface? Art
    {
        get => ArtBrush.Surface;
        set
        {
            ArtBrush.Surface = value;
            Empty.Visibility = value is null ? Visibility.Visible : Visibility.Collapsed;       // 그림이 옅어질 때 비치지 않게
        }
    }

    // 둥근 사각형을 따로 그려 그림자의 모양으로 쓴다. 크기만 바꾸면 되므로 가사를 여닫으며 계속 커지고 작아져도 가볍다
    private void AddShadow()
    {
        var compositor = ElementCompositionPreview.GetElementVisual(ShadowLayer).Compositor;
        var outline = compositor.CreateRoundedRectangleGeometry();
        outline.CornerRadius = new Vector2(Radius);
        var fill = compositor.CreateSpriteShape(outline);
        fill.FillBrush = compositor.CreateColorBrush(Colors.Black);
        var shape = compositor.CreateShapeVisual();
        shape.Shapes.Add(fill);
        var surface = compositor.CreateVisualSurface();
        surface.SourceVisual = shape;

        var shadow = compositor.CreateDropShadow();
        shadow.Mask = compositor.CreateSurfaceBrush(surface);
        shadow.Color = Colors.Black;
        shadow.Opacity = 0.3f;
        shadow.BlurRadius = 26;
        shadow.Offset = new Vector3(0, 7, 0);
        var caster = compositor.CreateSpriteVisual();
        caster.Shadow = shadow;

        // 그림이 없을 때의 반투명한 판에 그림자가 비치지 않게, 카드 바깥을 두른 굵은 테두리 모양만큼만 남긴다
        var around = compositor.CreateRoundedRectangleGeometry();
        around.CornerRadius = new Vector2(Radius + Reach / 2);
        around.Offset = new Vector2(Reach / 2);
        var stroke = compositor.CreateSpriteShape(around);
        stroke.StrokeBrush = compositor.CreateColorBrush(Colors.White);
        stroke.StrokeThickness = Reach;
        var ring = compositor.CreateShapeVisual();
        ring.Shapes.Add(stroke);
        var whole = compositor.CreateVisualSurface();
        whole.SourceVisual = caster;
        whole.SourceOffset = new Vector2(-Reach);
        var outside = compositor.CreateVisualSurface();
        outside.SourceVisual = ring;
        var brush = compositor.CreateMaskBrush();
        brush.Source = compositor.CreateSurfaceBrush(whole);
        brush.Mask = compositor.CreateSurfaceBrush(outside);
        var visible = compositor.CreateSpriteVisual();
        visible.Brush = brush;
        visible.Offset = new Vector3(-Reach, -Reach, 0);
        ElementCompositionPreview.SetElementChildVisual(ShadowLayer, visible);

        SizeChanged += (_, e) =>
        {
            var size = e.NewSize.ToVector2();
            outline.Size = shape.Size = surface.SourceSize = caster.Size = size;
            around.Size = size + new Vector2(Reach);
            ring.Size = whole.SourceSize = outside.SourceSize = visible.Size = size + new Vector2(Reach * 2);
        };
    }
}
