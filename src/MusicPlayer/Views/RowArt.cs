using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Library;
using Windows.UI.ViewManagement;
using Color = Windows.UI.Color;

namespace MusicPlayer.Views;

/// <summary>재생목록 한 줄의 앨범아트. 그림이 없는 동안에는 음표를 보여주고, 다 읽은 그림은 서서히 나타난다.</summary>
public sealed partial class RowArt : UserControl
{
    private static readonly TimeSpan FadeTime = TimeSpan.FromSeconds(0.35);
    private static readonly UISettings s_system = new();

    private readonly ImageBrush _image = new() { Stretch = Stretch.UniformToFill };
    private readonly Border _note, _art;

    public RowArt()
    {
        IsTabStop = false;
        _note = new()
        {
            CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.FromArgb(0x28, 255, 255, 255)),
            Child = new FontIcon { Glyph = "\uE8D6", FontSize = 22, Opacity = 0.5 },
        };
        _art = new() { CornerRadius = new CornerRadius(8), Background = _image };
        Content = new Grid { Children = { _note, _art } };
    }

    public Thumbnail? Thumbnail
    {
        get;
        set
        {
            if (value is not null && value == field) return;
            field = value;
            bool fade = value is { Seen: false } && s_system.AnimationsEnabled;
            if (value is not null) value.Seen = true;
            _image.ImageSource = value?.Image;
            // 옅은 줄에서는 그림 뒤가 비치므로, 그림이 있으면 음표를 감춘다
            _note.Visibility = value is null || fade ? Visibility.Visible : Visibility.Collapsed;
            Fade(_art, fade, 0, 1);
            Fade(_note, fade, 1, 0);
        }
    }

    // 컴포지터가 움직이므로 UI 스레드가 바빠도 끊기지 않는다. 움직이지 않을 때는 줄을 다시 쓸 수 있게 되돌려 놓는다
    private static void Fade(UIElement element, bool on, float from, float to)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation(nameof(Visual.Opacity));
        visual.Opacity = 1;
        if (!on) return;
        var ease = visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.3f, 0), new Vector2(0.4f, 1));
        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0, from);
        animation.InsertKeyFrame(1, to, ease);
        animation.Duration = FadeTime;
        visual.StartAnimation(nameof(Visual.Opacity), animation);
    }
}
