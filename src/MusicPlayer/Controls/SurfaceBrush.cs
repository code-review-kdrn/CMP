using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Media;

namespace MusicPlayer.Controls;

/// <summary>
/// 큰 그림을 칠하는 붓. 비율을 지키며 꽉 채우고 넘치는 곳은 자른다.
/// ImageBrush에 쓰는 BitmapImage는 직접 닫을 수 없고, 다 쓴 뒤에도 그래픽 메모리가 잘 풀리지 않아 곡을 넘길수록 쌓인다. 그래서 닫을 수 있는 LoadedImageSurface를 쓴다.
/// </summary>
public sealed partial class SurfaceBrush : XamlCompositionBrushBase
{
    public LoadedImageSurface? Surface
    {
        get;
        set
        {
            field = value;
            if (CompositionBrush is CompositionSurfaceBrush brush) brush.Surface = value;
        }
    }

    protected override void OnConnected()
    {
        if (CompositionBrush is not null) return;
        var brush = CompositionTarget.GetCompositorForCurrentThread().CreateSurfaceBrush(Surface);
        brush.Stretch = CompositionStretch.UniformToFill;
        CompositionBrush = brush;
    }

    protected override void OnDisconnected()
    {
        CompositionBrush?.Dispose();
        CompositionBrush = null;
    }
}
