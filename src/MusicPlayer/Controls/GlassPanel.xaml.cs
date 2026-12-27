using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Appearance;
using MusicPlayer.Windowing;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary>창 전체에 까는 유리 바탕과 테두리.</summary>
public sealed partial class GlassPanel : UserControl
{
    private static readonly Color Plain = Color.FromArgb(255, 88, 92, 100);     // 흐림을 껐을 때, 색 농도가 0인 유리 색

    // Windows 11이 자르는 모서리(8)보다 살짝 작게 해서 테두리 밖에 틈이 남지 않게 한다.
    // Windows 10은 창을 자르지 않고 네모난 테두리 선도 없앨 수 없어, 둥글게 그리면 모서리에 그 선이 드러난다
    private static readonly double Corner = GlassWindow.IsWindows11 ? 6 : 0;

    private readonly BrushTransition _fade = new() { Duration = TimeSpan.FromSeconds(0.6) };
    private BlurBackdrop? _blur;
    private GlassLook? _look;
    private bool _moving;

    public GlassPanel()
    {
        InitializeComponent();
        FillsScreen = false;
        OuterRim.CornerRadius = new CornerRadius(Corner);
        InnerRim.CornerRadius = new CornerRadius(Math.Max(0, Corner - 1));
    }

    /// <summary>최대화한 창처럼 화면에 꽉 찰 때 둥근 모서리와 테두리를 없앤다.</summary>
    public bool FillsScreen
    {
        set
        {
            BlurLayer.CornerRadius = TintLayer.CornerRadius = DimLayer.CornerRadius = new CornerRadius(value ? 0 : Corner);
            Rim.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>창이 움직이는 동안에는 흐림 대신 비슷한 색으로 가린다. 창이 옮겨질 때마다 뒤 화면을 새로 흐리게 해야 해서, 느린 GPU에서는 창이 끊기며 따라온다.</summary>
    public bool Moving
    {
        set
        {
            if (value == _moving) return;
            _moving = value;
            if (_look is { Blur: true } look) Show(look);
        }
    }

    public void Apply(GlassLook look)
    {
        if (look == _look) return;
        _look = look;
        Show(look);
    }

    private void Show(GlassLook look)
    {
        if (look.Blur && !_moving)
        {
            BlurLayer.SystemBackdrop ??= _blur = new BlurBackdrop();     // 한 번 만들면 떼지 않고 숨기기만 한다
            _blur!.Set(look.Tone, look.Tint, look.Solid);
            BlurLayer.Visibility = Visibility.Visible;
            TintLayer.Opacity = 0;
        }
        else
        {
            BlurLayer.Visibility = Visibility.Collapsed;
            // 보이던 색만 서서히 바꾼다. 감춰져 있던 것을 드러낼 때도 그러면, 감춰지기 전의 색에서 바뀌는 모습이 보인다
            TintLayer.BackgroundTransition = TintLayer.Opacity > 0 ? _fade : null;
            // 흐림은 농도가 옅을수록 유리 색과 같은 밝기의 회색에 가까워진다. 흐림 대신일 때 다른 색을 섞으면 창을 옮길 때 색이 튄다
            TintLayer.Background = new SolidColorBrush(Mix(look.Blur ? Gray(look.Tone) : Plain, look.Tone, look.Tint));
            // 흐림을 잠시 끈 것이면 뒤의 글자가 갑자기 또렷해지지 않게 덜 비치게 한다. 다 가리면 밝은 화면 위에서 색이 확 어두워진다
            TintLayer.Opacity = look.Blur ? 1 - (1 - look.Solid) * 0.4 : look.Solid;
        }
        DimLayer.Opacity = look.Dim;
        Rim.Opacity = look.Rim;
    }

    private static Color Gray(Color c)
    {
        var y = (byte)(0.3 * c.R + 0.59 * c.G + 0.11 * c.B);
        return Color.FromArgb(255, y, y, y);
    }

    private static Color Mix(Color a, Color b, double t)
    {
        byte Lerp(byte x, byte y) => (byte)(x + (y - x) * t);
        return Color.FromArgb(255, Lerp(a.R, b.R), Lerp(a.G, b.G), Lerp(a.B, b.B));
    }
}
