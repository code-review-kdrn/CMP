using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace MusicPlayer.Controls;

/// <summary>
/// 창 위쪽에 띄우는 상자. 창 위 끝에서 내려왔다가 사라질 때는 올라간다. 알림이든 질문이든 창 위에 띄울 것은 모두 이것으로 만든다.
/// 모양은 Styles.xaml에 있고, 안에 넣는 글자는 PopupTitle과 PopupText 스타일을 쓴다.
/// </summary>
public sealed partial class TopPopup : ContentControl
{
    private static readonly TimeSpan Down = TimeSpan.FromSeconds(0.32), Up = TimeSpan.FromSeconds(0.2);
    private readonly TranslateTransform _move = new();
    private Storyboard? _moving;
    private bool _shown;

    public TopPopup()
    {
        Visibility = Visibility.Collapsed;
        RenderTransform = _move;
    }

    /// <summary>내려오게 한다. 이미 떠 있으면 그대로 둔다. 올라가던 중이면 그 자리에서 다시 내려온다.</summary>
    public void Show()
    {
        if (_shown) return;
        _shown = true;
        if (Visibility == Visibility.Collapsed)
        {
            _moving?.Stop();
            Visibility = Visibility.Visible;
            UpdateLayout();     // 높이를 알아야 창 밖에서 시작할 수 있다
            (_move.Y, Opacity) = (-Distance, 0);
        }
        Move(0, 1, Down, EasingMode.EaseOut);
    }

    public void Hide()
    {
        if (!_shown) return;
        _shown = false;
        Move(-Distance, 0, Up, EasingMode.EaseIn).Completed += (_, _) => { if (!_shown) Visibility = Visibility.Collapsed; };
    }

    private double Distance => Margin.Top + ActualHeight;

    // 시작 값을 적지 않아, 움직이던 중이면 지금 있는 자리에서 이어진다
    private Storyboard Move(double y, double opacity, TimeSpan time, EasingMode easing)
    {
        var moving = new Storyboard { Children = { To(_move, "Y", y), To(this, "Opacity", opacity) } };
        moving.Begin();
        return _moving = moving;

        DoubleAnimation To(DependencyObject target, string property, double value)
        {
            var animation = new DoubleAnimation { To = value, Duration = time, EasingFunction = new CubicEase { EasingMode = easing } };
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            return animation;
        }
    }
}
