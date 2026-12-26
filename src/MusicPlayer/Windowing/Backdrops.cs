using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Color = Windows.UI.Color;

namespace MusicPlayer.Windowing;

/// <summary>창 배경을 완전히 비워 뒤 화면이 그대로 보이게 한다. 유리 모양은 XAML에서 그린다.</summary>
public sealed partial class ClearBackdrop : SystemBackdrop
{
    private static Windows.UI.Composition.Compositor? s_compositor;
    private static readonly List<ICompositionSupportsSystemBackdrop> s_targets = [];    // BlurBackdrop의 설명 참고

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(target, xamlRoot);
        s_targets.Add(target);
        DispatcherQueue.GetForCurrentThread().EnsureSystemDispatcherQueue();
        s_compositor ??= new();
        target.SystemBackdrop = s_compositor.CreateColorBrush(Color.FromArgb(0, 0, 0, 0));
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        base.OnTargetDisconnected(target);
        target.SystemBackdrop = null;
    }
}

/// <summary>색과 농도를 조절할 수 있는 흐림(Acrylic) 배경.</summary>
public sealed partial class BlurBackdrop : SystemBackdrop
{
    // 연결 대상은 UI 스레드에서만 해제할 수 있다. 참조를 놓으면 GC가 다른 스레드에서 해제하다 앱이 죽으므로 계속 쥐고 있는다.
    private static readonly List<ICompositionSupportsSystemBackdrop> s_targets = [];
    private DesktopAcrylicController _acrylic = Create();
    private ICompositionSupportsSystemBackdrop? _target;
    private Link? _link;

    public void Set(Color tone, double tintOpacity, double luminosityOpacity)
    {
        // TintOpacity는 창에 연결할 때의 값으로 굳어, 나중에 바꾸면 화면에 나오지 않는다. 바뀌면 새로 만들어 갈아 끼운다
        var old = _acrylic;
        bool replace = _target is not null && old.TintOpacity != (float)tintOpacity;
        if (replace) _acrylic = Create();
        _acrylic.TintColor = tone;
        _acrylic.FallbackColor = tone;
        _acrylic.TintOpacity = (float)tintOpacity;
        _acrylic.LuminosityOpacity = (float)luminosityOpacity;
        if (!replace) return;

        // 새것을 먼저 얹고 옛것을 치운다. 순서를 바꾸면 그 사이 흐림이 사라져 화면이 번쩍인다
        _link!.Closed = true;
        Connect();
        old.Dispose();
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(target, xamlRoot);
        s_targets.Add(target);
        _target = target;
        Connect();
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        base.OnTargetDisconnected(target);
        _acrylic.RemoveSystemBackdropTarget(_link);
        _target = null;
    }

    private void Connect() => _acrylic.AddSystemBackdropTarget(_link = new Link(_target!));

    private static DesktopAcrylicController Create()
    {
        var acrylic = new DesktopAcrylicController();
        // 다른 창을 쓰는 동안에도 흐림이 유지되도록 항상 활성으로 둔다
        acrylic.SetSystemBackdropConfiguration(new SystemBackdropConfiguration
        {
            IsInputActive = true,
            Theme = SystemBackdropTheme.Dark,
        });
        return acrylic;
    }

    /// <summary>창과 흐림 사이의 연결. 치우는 옛 흐림이 새로 얹은 흐림을 지우지 못하게 막는다.</summary>
    private sealed partial class Link(ICompositionSupportsSystemBackdrop target) : ICompositionSupportsSystemBackdrop
    {
        public bool Closed;

        public Windows.UI.Composition.CompositionBrush SystemBackdrop
        {
            get => target.SystemBackdrop;
            set { if (!Closed) target.SystemBackdrop = value; }
        }
    }
}
