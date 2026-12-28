using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using MusicPlayer.Appearance;
using MusicPlayer.Controls;
using MusicPlayer.Localization;
using MusicPlayer.Windowing;
using Windows.System;

namespace MusicPlayer.Settings;

/// <summary>
/// 설정 팝업. 바꾸는 즉시 플레이어에 반영되도록 따로 뜨는 창으로 두고, 플레이어 창보다 늘 위에 있다.
/// 닫으면 숨기기만 하고 다시 열 때 재사용하되, 늘 첫 화면 맨 위에서 시작한다.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private const double WidthDip = 700, HeightDip = 560;

    private readonly AppSettings _settings;
    private readonly Theme _theme;
    private readonly Window _owner;
    private SettingsPage[] _pages = [];
    private EdgeFade? _fade;
    private bool _exiting;

    public SettingsWindow(Window owner, AppSettings settings, Theme theme)
    {
        _owner = owner;
        _settings = settings;
        _theme = theme;
        InitializeComponent();

        GlassWindow.SetUp(this, Root, DragArea);
        GlassWindow.WatchMoving(this, moving => Glass.Moving = moving);
        GlassWindow.SetOwner(this, owner);
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, e) =>
        {
            if (_exiting) return;
            e.Cancel = true;
            Dismiss();
        };

        settings.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppSettings.AlwaysOnTop)) ApplyAlwaysOnTop(); };
        ApplyAlwaysOnTop();
        theme.Changed += ApplyGlass;
        ApplyGlass();
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated) return;
            LinkSetting.Refresh();
            StartupSetting.Refresh();
        };
        LinkSetting.Finished += Open;
        Updates.Found += ShowUpdate;
        Languages.Changed += () => DispatcherQueue.TryEnqueue(ShowLanguage);       // 고르고 있던 언어 목록이 닫힌 다음에 바꾼다
        ShowLanguage();
    }

    // 항목의 글자는 만들 때 정해지므로 화면을 새로 만들고, 보던 자리로 돌아간다
    private void ShowLanguage()
    {
        int page = Math.Max(0, PageList.SelectedIndex);
        double at = PageScroll.VerticalOffset;
        Title = Strings.Settings;
        Root.Language = Languages.Current.Tag;
        Bindings.Update();
        foreach (var old in _pages) old.Close();
        PageList.ItemsSource = _pages = SettingsCatalog.Build(_settings);
        PageList.SelectedIndex = page;
        PageScroll.UpdateLayout();
        PageScroll.ChangeView(null, at, null, true);
    }

    /// <summary>플레이어 창 가운데에 띄운다. 이미 떠 있으면 앞으로 가져온다.</summary>
    public void Open()
    {
        if (!AppWindow.IsVisible)
        {
            GlassWindow.CenterOver(this, _owner, WidthDip, HeightDip);
            GoToStart();
        }
        AppWindow.Show();
        Activate();
    }

    /// <summary>플레이어가 끝날 때 창을 완전히 없앤다.</summary>
    public void Shutdown()
    {
        _exiting = true;
        Close();
    }

    private void GoToStart()
    {
        PageList.SelectedIndex = 0;
        PageScroll.ChangeView(null, 0, null, true);     // 이미 첫 화면이면 SelectionChanged가 오지 않는다
        PageList.Focus(FocusState.Programmatic);        // 아래쪽 항목에 남은 포커스가 화면을 다시 끌어내리지 않게
    }

    private void Dismiss()
    {
        AppWindow.Hide();
        _settings.Save();
        _owner.Activate();
    }

    // 플레이어만 항상 위에 있으면 이 창이 그 뒤로 숨는다
    private void ApplyAlwaysOnTop() => ((OverlappedPresenter)AppWindow.Presenter).IsAlwaysOnTop = _settings.AlwaysOnTop;

    // 색은 플레이어를 따라가되, 글씨가 늘 읽히도록 투명도와 흐림은 따르지 않는다
    private void ApplyGlass() => Glass.Apply(_theme.Glass with { Solid = 0.85, Dim = 0.45, Blur = true });

    // 새 버전을 알려 주는 화면에 점을 찍는다. 그 화면을 보고 있으면 이미 본 것이다
    private void ShowUpdate()
    {
        if (Updates.Newer is not { } version) return;
        if (AppWindow.IsVisible && PageList.SelectedItem is SettingsPage { HasVersion: true }) _settings.UpdateSeenInSettings = version;
        foreach (var page in _pages) page.ShowsUpdate = page.HasVersion && version != _settings.UpdateSeenInSettings;
    }

    // 처음 화면에 나타나야 스크롤 영역의 안쪽이 생긴다
    private void PageScroll_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_fade is null && PageScroll.Find<ScrollContentPresenter>() is { } content) _fade = new EdgeFade(PageScroll, content, FadedPage);
    }

    private void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PageList.SelectedItem is not SettingsPage page) return;
        PageTitle.Text = page.Title;
        ResetButton.Visibility = page.CanReset ? Visibility.Visible : Visibility.Collapsed;
        SectionList.ItemsSource = page.Sections;
        PageScroll.ChangeView(null, 0, null, true);
        ShowUpdate();
    }

    private void Reset_Click(object sender, RoutedEventArgs e) => ((SettingsPage)PageList.SelectedItem).Reset();

    private void Root_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        e.Handled = true;
        Dismiss();
    }
}
