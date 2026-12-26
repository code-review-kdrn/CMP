using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MusicPlayer.Controls;

/// <summary>좌우로 끌어 양옆의 너비를 나누는 세로 경계선. 옮기는 일은 <see cref="Moved"/>를 듣는 쪽이 한다.</summary>
public sealed partial class Splitter : UserControl
{
    private bool _over;
    private double? _grab;      // 끄는 동안, 잡은 곳이 선에서 떨어진 거리

    public Splitter()
    {
        InitializeComponent();
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
    }

    /// <summary>선을 이 위치로 끌었음. 부모 요소의 왼쪽 끝에서부터 잰 거리.</summary>
    public event Action<double>? Moved;

    protected override void OnPointerEntered(PointerRoutedEventArgs e) { _over = true; ShowLine(); }

    protected override void OnPointerExited(PointerRoutedEventArgs e) { _over = false; ShowLine(); }

    protected override void OnPointerPressed(PointerRoutedEventArgs e)
    {
        var at = e.GetCurrentPoint(this);
        if (!at.Properties.IsLeftButtonPressed || !CapturePointer(e.Pointer)) return;
        _grab = at.Position.X - ActualWidth / 2;
        ShowLine();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerRoutedEventArgs e)
    {
        if (_grab is { } grab) Moved?.Invoke(e.GetCurrentPoint((UIElement)Parent).Position.X - grab);
    }

    protected override void OnPointerReleased(PointerRoutedEventArgs e) => ReleasePointerCapture(e.Pointer);

    protected override void OnPointerCaptureLost(PointerRoutedEventArgs e) { _grab = null; ShowLine(); }

    // 잡을 수 있을 때와 끄는 동안 밝게
    private void ShowLine() => Line.Opacity = _over || _grab is not null ? 1 : 0.4;
}
