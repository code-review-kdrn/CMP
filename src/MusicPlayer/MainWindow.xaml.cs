using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using MusicPlayer.Appearance;
using MusicPlayer.Controls;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using MusicPlayer.Settings;
using MusicPlayer.Views;
using MusicPlayer.Windowing;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace MusicPlayer;

/// <summary>플레이어 창. 화면들을 배치하고 창 크기, 끌어다 놓기, 단축키를 맡는다.</summary>
public sealed partial class MainWindow : Window
{
    private const double DefaultWidth = 1312, DefaultHeight = 784;
    private const double MiniWidth = 820, MiniHeight = 206;
    private const double ListGap = 36;          // 재생 화면과 재생목록 사이
    private const double MinPlayWidth = 440, MinListWidth = 200;    // 경계선을 끌어 줄일 수 있는 한계
    private const double CompactBelow = 480;    // 창 높이가 이보다 낮으면 납작한 레이아웃
    private const double MenuHeight = 540, MinMenuHeight = 220, MenuGap = 12;     // 납작하거나 좁은 창에서 버튼에 붙여 여는 재생목록
    private const double ListFitsFrom = 940;    // 창 폭이 이보다 좁으면 재생목록을 옆에 두지 않는다
    private const double CaptionButtons = 144;  // 오른쪽 위 최소화·최대화·닫기 자리
    private const double TitleButtonsWidth = 116;       // 납작한 창에서 그 왼쪽에 놓이는 설정, 창 바꾸기, 재생목록 버튼의 폭
    private const double TitleButtonsBottom = 42;       // 그 버튼들의 아래 끝

    private readonly AppSettings _settings;
    private readonly Player _player;
    private readonly Theme _theme;
    private readonly MusicLibrary _library;
    private readonly Command[] _commands;
    private readonly DispatcherTimer _noticeTimer = new();
    private readonly List<string> _opening = [];        // 탐색기에서 열었고 아직 목록에 넣지 않은 파일
    private readonly TaskCompletionSource _restored = new();        // 지난 목록을 다 불러왔다
    private static readonly TimeSpan Gather = TimeSpan.FromSeconds(0.25);      // 함께 연 파일이 더 들어오는지 기다리는 시간
    private readonly DispatcherTimer _openTimer = new() { Interval = Gather };
    private readonly DispatcherTimer _restTimer = new() { Interval = TimeSpan.FromSeconds(0.5) };
    private SettingsWindow? _settingsWindow;
    private readonly HashSet<int> _sharedReasons = [];      // 독점 모드 대신 공유 모드로 재생한다고 이미 알린 이유
    private bool _compact;
    private bool _listFits;                     // 재생목록을 옆에 보여줄 만큼 넓고 높은 창이다
    private bool _listOpen;                     // 그렇지 않은 창에서 재생목록을 버튼에 붙여 열어 두었다
    private bool _choosing;                     // 파일 선택 창이 떠 있다
    private bool _tabbing;                      // Tab으로 버튼 사이를 옮겨 다니는 중
    private WindowBounds? _full, _mini;         // 큰 창과 납작한 창을 서로 바꾸기 전의 자리. 바꾼 적이 없으면 null
    private WindowBounds _bounds = new(0, 0, 0, 0);     // 최대화·최소화하지 않았을 때의 크기와 위치
    private bool _maximized;
    private readonly DispatcherTimer _saveTimer = new();
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1), SlowRetry = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SavePatience = TimeSpan.FromSeconds(5);        // 저장하지 못하는 것이 이만큼 이어지면 알린다
    private Stopwatch? _saveFailing;            // 저장하지 못하기 시작한 뒤로 흐른 시간. 잘 저장되고 있으면 null
    private bool _saveFailureShown;

    public MainWindow(AppSettings settings, Player player, Theme theme, MusicLibrary library)
    {
        (_settings, _player, _theme, _library) = (settings, player, theme, library);
        InitializeComponent();
        SetUpWindow();

        player.Shuffle = settings.Shuffle;
        player.Repeat = settings.Repeat;
        player.Fade = settings.Fade;
        ApplyOutput();
        ListButton.IsChecked = settings.ShowList;

        _commands = BuildCommands(settings, player);
        Root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(Root_PointerPressed), true);
        ListHost.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(Root_PointerPressed), true);     // 버튼에 붙여 연 재생목록의 입력은 Root로 오지 않는다
        var mediaKeys = new MediaKeys(WinRT.Interop.WindowNative.GetWindowHandle(this), player);

        NowPlaying.Attach(player, settings, theme);
        Playlist.Attach(player, library, settings, theme);
        Missing.Attach(library, Playlist);
        NowPlaying.Noticed += ShowNotice;
        Playlist.Noticed += ShowNotice;
        player.Shared += ShowSharedReason;
        library.Renewed += () => ShowNotice(Strings.MetadataRenewed);
        player.StateChanged += async () => await library.CheckCurrentAsync();
        Playlist.AddRequested += ChooseFiles;
        Playlist.Picked += ListMenu.Hide;
        _noticeTimer.Tick += (_, _) => { _noticeTimer.Stop(); Notice.Hide(); };

        // 짧은 일이 잇달아 끝나고 시작될 때 깜빡이지 않게, 조금 더 돌다가 멈춘다
        _restTimer.Tick += (_, _) => { _restTimer.Stop(); WorkRing.IsActive = false; };
        BackgroundWork.Changed += () =>
        {
            _restTimer.Stop();
            if (BackgroundWork.Running) WorkRing.IsActive = true;
            else _restTimer.Start();
        };

        _openTimer.Tick += async (_, _) =>
        {
            _openTimer.Stop();
            await PlayOpenedAsync();
        };

        theme.Changed += ApplyGlass;
        ApplyGlass();
        settings.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppSettings.AlwaysOnTop)) ApplyAlwaysOnTop(); };
        ApplyAlwaysOnTop();
        settings.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppSettings.Fade)) player.Fade = settings.Fade; };
        settings.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(AppSettings.OutputDevice) or nameof(AppSettings.ExclusiveMode)) ApplyOutput(); };

        Languages.Changed += ShowLanguage;
        ShowLanguage();

        player.TrackChanged += ShowWindowTitle;
        settings.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppSettings.ShowSongOnTaskbar)) ShowWindowTitle(); };
        ShowWindowTitle();

        Updates.Found += ShowUpdate;

        // 컴퓨터를 끄거나 강제로 끝나도 남아 있게, 바뀌고 나서 잠시 뒤에 저장한다
        _saveTimer.Tick += (_, _) => SaveState();
        settings.SaveFinished += OnSaveFinished;
        settings.PropertyChanged += (_, _) => SaveSoon();
        player.ModeChanged += SaveSoon;
        player.TrackChanged += SaveSoon;
        player.StateChanged += SaveSoon;
        player.StateChanged += () => { if (player.IsPlaying) settings.PlayedFile = player.Current!.FilePath; };

        Closed += (_, _) =>
        {
            settings.SaveFinished -= OnSaveFinished;        // 닫히는 창에는 알릴 수 없다
            bool saved = SaveState();
            _settingsWindow?.Shutdown();
            NowPlaying.Stop();
            mediaKeys.Close();
            player.Close();
            // 다른 프로그램이 잠깐 잡고 있는 것이면 기다려 주되, 종료를 오래 붙잡지는 않는다
            for (int tries = 0; !saved && tries < 10; tries++)
            {
                Thread.Sleep(100);
                saved = settings.Save();
            }
            AppSettings.FinishCopy(1000);
            // 여기서 바로 끝낸다. 뒤에서 하던 일(새 버전 확인, 파일 확인 등)이 이 뒤에 끝나면 이미 없어진 화면을 고치려다 오류가 난다.
            // Environment.Exit는 쓰지 않는다. DLL까지 정리하고 끝나는데, 창을 닫는 중에는 WinUI의 메시지 큐가 아직 살아 있어 Windows 10에서 매번 오류가 난다
            TerminateProcess(-1, 0);        // -1은 지금 프로세스
        };

        var opened = OpenFirstAsync();
        Root.Loaded += async (_, _) =>
        {
            GlassWindow.BringToFront(this);
            await opened;
            if (!library.Ready) await library.RestoreAsync();
            _restored.TrySetResult();
            await library.CheckAsync();
            await Updates.CheckAsync();
        };
    }

    private OverlappedPresenter Presenter => (OverlappedPresenter)AppWindow.Presenter;

    private void SetUpWindow()
    {
        GlassWindow.SetUp(this, Root, DragArea);
        GlassWindow.WatchMoving(this, moving => Glass.Moving = NowPlaying.Paused = moving);
        if (FileDrop.Needed)
        {
            Root.AllowDrop = false;
            FileDrop.Accept(this, DragElevated, AddDropped);
        }

        double scale = GlassWindow.Scale(this);
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        int w = Math.Min((int)(DefaultWidth * scale), area.Width), h = Math.Min((int)(DefaultHeight * scale), area.Height);
        if (_settings.Window is { } last) RestorePlacement(last);
        else AppWindow.MoveAndResize(new(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
        RememberPlacement();
        Presenter.PreferredMinimumWidth = (int)(560 * scale);
        Presenter.PreferredMinimumHeight = (int)(MiniHeight * scale);
        AppWindow.Changed += (_, e) =>
        {
            if (e.DidPresenterChange || e.DidSizeChange) Glass.FillsScreen = Presenter.State == OverlappedPresenterState.Maximized;
            if (e.DidPresenterChange || e.DidSizeChange || e.DidPositionChange) { ListMenu.Hide(); RememberPlacement(); }
        };
        if (_settings.Window is { Maximized: true }) Presenter.Maximize();
    }

    private void RestorePlacement(WindowPlacement last)
    {
        (_full, _mini) = (last.Full, last.Mini);
        Place(new(last.X, last.Y, last.Width, last.Height));
    }

    // 기억해 둔 자리에 그대로 놓는다
    private void Place(WindowBounds to)
    {
        // 모니터가 빠지는 등으로 제목 표시줄이 보이지 않게 됐으면 화면 안으로 들인다
        bool visible = DisplayArea.GetFromPoint(new(to.X + to.Width / 2, to.Y + 20), DisplayAreaFallback.None) is not null;
        Windows.Graphics.RectInt32 at = visible ? new(to.X, to.Y, to.Width, to.Height) : GlassWindow.KeepOnScreen(AppWindow, to.X, to.Y, to.Width, to.Height);
        AppWindow.MoveAndResize(at);
        if (AppWindow.Size.Width != at.Width || AppWindow.Size.Height != at.Height) AppWindow.MoveAndResize(at);     // 배율이 다른 화면으로 가면 그 배율만큼 크기가 달라진다
    }

    private void RememberPlacement()
    {
        var state = Presenter.State;
        if (state == OverlappedPresenterState.Minimized) return;
        _maximized = state == OverlappedPresenterState.Maximized;
        if (!_maximized) _bounds = new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
        SaveSoon();
    }

    // ------------------------------------------------------------ 상태 저장

    private void SaveSoon() => SaveAfter(SaveDelay);

    private void SaveAfter(TimeSpan delay)
    {
        _saveTimer.Stop();
        _saveTimer.Interval = delay;
        _saveTimer.Start();
    }

    // 저장하지 못했으면 될 때까지 다시 해 본다. 백신이나 백업 프로그램이 파일을 잡고 있는 것은 대개 잠깐이므로 한동안은 조용히 하고,
    // 그래도 안 되면 까닭을 알린다. 다시 저장되기 전까지는 한 번만 알린다
    private void OnSaveFinished(Exception? error)
    {
        if (error is null)
        {
            (_saveFailing, _saveFailureShown) = (null, false);
            return;
        }
        _saveFailing ??= Stopwatch.StartNew();
        bool lasting = _saveFailing.Elapsed >= SavePatience;
        if (lasting && !_saveFailureShown && Presenter.State != OverlappedPresenterState.Minimized)     // 최소화했으면 창을 다시 열었을 때 알린다
        {
            _saveFailureShown = true;
            ShowNotice(Strings.CannotSaveState(Reasons.Of(error)), 6);
        }
        SaveAfter(lasting ? SlowRetry : SaveDelay);
    }

    // 다음 실행 때 그대로 이어지도록 지금 상태를 모두 적는다. 저장하지 못했으면 false
    private bool SaveState()
    {
        _settings.Shuffle = _player.Shuffle;
        _settings.Repeat = _player.Repeat;
        _settings.Window = new(_bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, _maximized, _full, _mini);
        _library.RememberCurrent();
        _saveTimer.Stop();      // 위에서 설정을 바꾸며 다시 켜진 것을 끈다. 저장하지 못하면 OnSaveFinished가 다시 켠다
        return _settings.Save();
    }

    // ------------------------------------------------------------ 설정 반영

    private void ApplyGlass() => Glass.Apply(_theme.Glass);

    private void ApplyOutput()
    {
        _sharedReasons.Clear();
        _player.Output = new(_settings.OutputDevice?.Id, _settings.ExclusiveMode);
    }

    // 장치가 받지 않는 형식의 곡이 이어질 때 곡마다 알리지 않게, 같은 이유는 설정을 바꾸기 전까지 한 번만 알린다
    private void ShowSharedReason(Exception error)
    {
        if (_sharedReasons.Add(error.HResult)) ShowNotice(Strings.SharedInstead(Reasons.Of(error)));
    }

    private void ApplyAlwaysOnTop() => Presenter.IsAlwaysOnTop = _settings.AlwaysOnTop;

    // 이 창에 바로 놓인 글자를 다시 쓴다. 안에 든 화면들은 저마다 한다
    private void ShowLanguage()
    {
        Root.Language = Languages.Current.Tag;      // 한자를 그 나라 모양으로 그린다
        Bindings.Update();
        UpdateLayoutMode();
    }

    // 작업 표시줄과 Alt+Tab에 보이는 이름
    private void ShowWindowTitle() => Title = _settings.ShowSongOnTaskbar && _player.Current is { } track ? $"CMP - {track.Title}" : "CMP";

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (Updates.Newer is { } version) _settings.UpdateSeenInPlayer = version;
        ShowUpdate();
        (_settingsWindow ??= new SettingsWindow(this, _settings, _theme)).Open();
    }

    private void ShowUpdate() =>
        UpdateDot.Visibility = Updates.Newer is { } version && version != _settings.UpdateSeenInPlayer ? Visibility.Visible : Visibility.Collapsed;

    // ------------------------------------------------------------ 배치

    private void Root_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateLayoutMode();

    private void List_Click(object sender, RoutedEventArgs e)
    {
        if (_listOpen || !_listFits) OpenListMenu();
        else _settings.ShowList = ListButton.IsChecked == true;
        UpdateLayoutMode();
    }

    // 납작하거나 좁은 창에서는 재생목록을 버튼에 붙은 메뉴처럼 연다. 창 밖으로도 나오고, 다른 곳을 누르거나 곡을 고르면 닫힌다
    private void OpenListMenu()
    {
        if (_listOpen) { ListMenu.Hide(); return; }
        _listOpen = true;
        Body.Children.Remove(Playlist);
        ListHost.Child = Playlist;
        Playlist.Visibility = Visibility.Visible;
        Playlist.AsMenu = true;
        Playlist.ShowCurrent();

        // 화면에서 자리가 넉넉한 쪽으로 연다. 둘 다 모자라면 그만큼 줄인다
        double scale = Root.XamlRoot.RasterizationScale;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        double top = (AppWindow.Position.Y - area.Y) / scale, screen = area.Height / scale;
        double above = top + TitleButtonsBottom - ListButton.ActualHeight - MenuGap, below = screen - top - TitleButtonsBottom - MenuGap;
        bool up = below < MenuHeight && above > below;
        ListHost.Height = Math.Clamp(up ? above : below, MinMenuHeight, MenuHeight);
        // 버튼은 납작한 창에서는 오른쪽 끝에, 아니면 왼쪽 끝에 있다. 창 안쪽으로 열리게 한다
        ListMenu.Placement = (up, _compact) switch
        {
            (true, true) => FlyoutPlacementMode.TopEdgeAlignedRight,
            (true, false) => FlyoutPlacementMode.TopEdgeAlignedLeft,
            (false, true) => FlyoutPlacementMode.BottomEdgeAlignedRight,
            (false, false) => FlyoutPlacementMode.BottomEdgeAlignedLeft,
        };
        ListMenu.ShowAt(ListButton);
    }

    // 그대로 두면 맨 앞의 버튼이 포커스를 받는다
    private void ListMenu_Opened(object? sender, object e) => Playlist.FocusCurrent();

    private void ListMenu_Closed(object? sender, object e)
    {
        _listOpen = false;
        Playlist.AsMenu = false;
        ListHost.Child = null;
        Body.Children.Insert(Body.Children.IndexOf(ListEdge), Playlist);
        Playlist.ShowCurrent();      // 옆에 보이는 창으로 바꾸면 지금 곡부터 보이게
        UpdateLayoutMode();
    }

    private void UpdateLayoutMode()
    {
        double w = Root.ActualWidth, h = Root.ActualHeight;
        if (w == 0 || h == 0) return;
        bool c = _compact = h < CompactBelow;

        const double pad = 18;
        Grid.SetRow(Body, c ? 0 : 1);
        Grid.SetRowSpan(Body, c ? 2 : 1);
        Body.Padding = c ? new Thickness(pad) : new Thickness(28, 4, 28, 28);

        // 창 버튼이 앨범아트를 가리지 않게 납작한 창에서는 최소화·최대화·닫기 옆으로 옮긴다
        TitleButtons.HorizontalAlignment = c ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        TitleButtons.Margin = c ? new Thickness(0, 4, CaptionButtons, 0) : new Thickness(14, 4, 0, 0);
        WorkRing.Margin = new Thickness(0, 4, CaptionButtons + (c ? TitleButtonsWidth + 12 : 32), 0);
        DragArea.Margin = c ? new Thickness(0, 0, CaptionButtons + TitleButtonsWidth + 4, 0) : new Thickness(136, 0, 0, 0);
        Signature.Visibility = c ? Visibility.Collapsed : Visibility.Visible;      // 납작한 창에서는 곡 이름과 겹친다
        MiniButton.Content = GlassWindow.IsWindows11 ? (c ? "\uEE47" : "\uEE49") : (c ? "\uE2B4" : "\uE2B3");      // Windows 10 글꼴에는 앞의 둘이 없다
        MiniButton.SetLabel(c ? Strings.ToFullWindow : Strings.ToMiniWindow);

        // 재생목록은 충분히 넓고 높은 창에서만 옆에 보인다. 그렇지 않은 창에서는 버튼을 누르면 열린다 (OpenListMenu)
        _listFits = !c && w >= ListFitsFrom;
        bool show = _settings.ShowList && _listFits;
        ListButton.IsChecked = _listFits ? _settings.ShowList : _listOpen;
        ListEdge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!_listOpen) Playlist.Visibility = ListEdge.Visibility;
        double shared = w - Body.Padding.Left - Body.Padding.Right - ListGap;
        ListColumn.Width = new GridLength(show ? Math.Clamp(shared * _settings.ListShare / 100, MinListWidth, shared - MinPlayWidth) : 0);
        Body.ColumnSpacing = show ? ListGap : 0;

        const double rim = 4;       // 창 테두리는 가리지 않는다
        NowPlaying.SetLayout(c, w, h, artSize: h - pad * 2, titleTop: TitleButtonsBottom - pad,
            left: Body.Padding.Left - rim, right: show ? ListGap : Body.Padding.Right - rim);
    }

    private void ListEdge_Moved(double x)
    {
        double shared = Body.ActualWidth - Body.Padding.Left - Body.Padding.Right - ListGap;
        double list = Math.Clamp(Body.ActualWidth - Body.Padding.Right - x, MinListWidth, shared - MinPlayWidth);
        _settings.ListShare = list / shared * 100;
        UpdateLayoutMode();
    }

    private void Mini_Click(object sender, RoutedEventArgs e)
    {
        if (Presenter.State == OverlappedPresenterState.Maximized) Presenter.Restore();
        double scale = Root.XamlRoot.RasterizationScale;
        var from = _bounds;
        if (_compact || from.Height < CompactBelow * scale) _mini = from;       // 납작한 창을 최대화했다가 되돌린 것일 수도 있다
        else _full = from;
        var to = _compact ? _full : _mini;
        if (to is not null) { Place(to); return; }

        // 처음 바꿀 때는 왼쪽 위 위치를 유지
        var (width, height) = _compact ? (DefaultWidth, DefaultHeight) : (MiniWidth, MiniHeight);
        AppWindow.MoveAndResize(GlassWindow.KeepOnScreen(AppWindow, from.X, from.Y, (int)(width * scale), (int)(height * scale)));
    }

    // ------------------------------------------------------------ 입력

    // 줄이나 버튼이 먼저 처리한 입력도 온다
    private void Root_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _tabbing = false;
        if (!IsBlank(e.OriginalSource as DependencyObject)) return;
        if (Typing)     // 빈 곳을 눌러도 글자 칸에 남아 있으면 단축키를 쓸 수 없다
        {
            if (_listOpen) Playlist.FocusList();
            else ListButton.Focus(FocusState.Pointer);
        }
        // Ctrl을 누르고 빈 곳에서 끌면 고른 곡에 더한다
        if (!e.KeyModifiers.HasFlag(VirtualKeyModifiers.Control)) Playlist.ClearSelection();
    }

    // 누를 수 있는 것이 없는 자리인지
    private static bool IsBlank(DependencyObject? at)
    {
        for (; at is not null; at = VisualTreeHelper.GetParent(at))
            if (at is SelectorItem or ButtonBase or RangeBase or Splitter or TextBox) return false;
        return true;
    }

    private void Root_DragOver(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = Playlist.DragFiles(e.GetPosition);
    }

    private void Root_DragLeave(object sender, DragEventArgs e) => Playlist.EndFileDrag();

    private async void Root_Drop(object sender, DragEventArgs e)
    {
        var before = Playlist.EndFileDrag();
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            await AddDroppedAsync(items.Select(i => i.Path), before);
        }
        catch (Exception ex)    // 압축 파일 안의 항목처럼 읽을 수 없는 것을 놓은 경우
        {
            ShowNotice(Strings.CannotAdd(Reasons.Of(ex)));
        }
    }

    // 관리자 권한으로 켰을 때는 Root_DragOver, Root_DragLeave, Root_Drop 대신 아래 둘로 온다. 자리는 창 안의 화면 픽셀이다.
    // Windows가 보여주던 아이콘과 설명도 나오지 않으므로 직접 그린다
    private void DragElevated(Windows.Foundation.Point? pixel)
    {
        if (pixel is not { } at)
        {
            Playlist.EndFileDrag();
            DropLabel.Visibility = Visibility.Collapsed;
            return;
        }
        DropLabelText.Text = Playlist.DragFiles(to => FromPixel(at, to));
        DropLabel.Visibility = Visibility.Visible;
        DropLabel.UpdateLayout();
        // 마우스 바로 위에, 창 밖으로 잘리지 않게 놓는다
        var mouse = FromPixel(at, Root);
        double x = Math.Clamp(mouse.X - DropLabel.ActualWidth / 2, 0, Math.Max(0, Root.ActualWidth - DropLabel.ActualWidth));
        DropLabel.Translation = new((float)x, (float)Math.Max(0, mouse.Y - DropLabel.ActualHeight - 2), 0);
    }

    private async void AddDropped(string[] files, Windows.Foundation.Point at)
    {
        Track? before;
        if (DropLabel.Visibility == Visibility.Visible)
        {
            DragElevated(at);       // 마지막으로 본 뒤에 조금 더 움직였을 수 있다
            before = Playlist.EndFileDrag();
            DragElevated(null);
        }
        else before = TrackAfter(at);       // 표시가 나오기도 전에 놓았다
        try { await AddDroppedAsync(files, before); }
        catch (Exception ex) { ShowNotice(Strings.CannotAdd(Reasons.Of(ex))); }
    }

    private Windows.Foundation.Point FromPixel(Windows.Foundation.Point pixel, UIElement to)
    {
        double scale = Root.XamlRoot.RasterizationScale;
        return Root.TransformToVisual(to).TransformPoint(new(pixel.X / scale, pixel.Y / scale));
    }

    // 놓은 자리의 다음 곡. 맨 끝이면 null
    private Track? TrackAfter(Windows.Foundation.Point pixel)
    {
        if (!_listFits || Playlist.Visibility != Visibility.Visible) return null;
        if (Playlist.Find<ListView>() is not { Items.Count: > 0 } list || list.Find<ScrollViewer>() is not { } scroller) return null;
        if (PlaylistDrop.GapAt(list, scroller, FromPixel(pixel, list)) is not { } gap) return null;
        if (gap < list.Items.Count) return (Track)list.Items[gap];
        // 찾은 곡만 보이는 동안에는 마지막으로 보이는 곡의 바로 뒤에 넣는다
        int after = _player.Tracks.IndexOf((Track)list.Items[^1]) + 1;
        return after < _player.Tracks.Count ? _player.Tracks[after] : null;
    }

    // 설정에 따라 고른 파일을 목록에 더하거나, 고른 파일로 목록을 새로 만든다. 파일 선택 창을 최근에 재생한 곡이 있는 폴더에서 연다. 그런 곳이 없으면 음악 폴더에서 연다
    private async void ChooseFiles()
    {
        if (_choosing) return;
        _choosing = true;
        bool replace = _settings.OpenReplaces;
        try
        {
            var picker = new FileOpenPicker(AppWindow.Id)
            {
                Title = replace ? Strings.OpenAsNewPlaylist : Strings.AddToPlaylist,
                CommitButtonText = replace ? Strings.Open : Strings.Add,
                SuggestedStartLocation = PickerLocationId.MusicLibrary,
            };
            picker.FileTypeChoices.Add(Strings.MusicFiles, [.. Track.Formats]);
            if (await _library.RecentFolderAsync() is { } folder) picker.SuggestedFolder = folder;
            var files = await picker.PickMultipleFilesAsync();
            if (files.Count == 0) return;
            if (!replace) { await AddAsync(files.Select(f => f.Path)); return; }
            ShowNotice(Strings.Opening);
            int count = await _library.OpenAsync(files.Select(f => f.Path), false, Playlist.Refill);
            ShowNotice(count > 0 ? Strings.PlaylistMade(count) : Strings.NothingAdded);
        }
        catch (Exception ex)
        {
            ShowNotice(Strings.CannotAdd(Reasons.Of(ex)));
        }
        finally { _choosing = false; }
    }

    private Task AddAsync(IEnumerable<string> paths) => AddAsync(() => _library.AddAsync(paths, false, true));

    // 끌어다 놓은 곡은 정렬 기준과 상관없이 놓은 자리에 넣는다
    private Task AddDroppedAsync(IEnumerable<string> paths, Track? before) => AddAsync(() => _library.AddAsync(paths, false, false, before));

    /// <param name="playsOne">한 곡을 열어 재생하는 것이면 true. 이미 있던 곡이면 재생되는 것이 보이므로 알리지 않는다.</param>
    private async Task AddAsync(Func<Task<(int Added, int Known)>> add, bool playsOne = false)
    {
        if (!playsOne) ShowNotice(Strings.Adding);
        var (added, known) = await add();
        if (playsOne && added == 0 && known > 0) return;
        ShowNotice(added > 0 ? (known > 0 ? Strings.AddedExceptKnown(added) : Strings.Added(added)) : known > 0 ? Strings.AlreadyInPlaylist : Strings.NothingAdded);
    }

    // 파일을 열어 켜진 것이면, 소리가 빨리 나게 지난 목록을 불러오거나 화면이 나오기를 기다리지 않고 먼저 재생한다.
    // 함께 연 파일을 모으는 시간은 켜질 때부터 세므로 대개 창을 만드는 동안 지나간다
    private async Task OpenFirstAsync()
    {
        foreach (var request in SingleInstance.Listen(request => DispatcherQueue.TryEnqueue(() => Receive(request))))
        {
            if (request.Add) AddRequested(request.Files);
            else _opening.AddRange(request.Files);
        }
        // 곡 정보가 저장되어 있으면 창이 나오기 전에 목록을 다 채운다. 없으면 음악 파일을 읽어야 하므로 창과 연 곡이 먼저다
        if (_library.Ready) await _library.RestoreAsync(_opening.Count > 0);
        while (_opening.Count > 0 && Gather - SingleInstance.Quiet is var left && left > TimeSpan.Zero) await Task.Delay(left);
        await PlayOpenedAsync();
        _library.ChooseLast();
    }

    private async Task PlayOpenedAsync()
    {
        if (_opening.Count == 0) return;
        string[] files = [.. _opening];
        _opening.Clear();
        try
        {
            if (_settings.OpenReplaces) await _library.OpenAsync(files, true, Playlist.Refill);
            else await AddAsync(() => _library.AddAsync(files, true, true), files.Length == 1);
        }
        catch (Exception ex) { ShowNotice(Strings.CannotAdd(Reasons.Of(ex))); }
    }

    // 여러 곡을 골라 열면 한 곡씩 따로 들어오므로, 잠깐 모았다가 한꺼번에 넣고 재생한다
    private void Receive(SingleInstance.Request request)
    {
        if (request.Add) { AddRequested(request.Files); return; }
        GlassWindow.BringToFront(this);
        if (request.Files.Length == 0) return;
        _opening.AddRange(request.Files);
        _openTimer.Stop();
        _openTimer.Start();
    }

    // 우클릭 메뉴의 'CMP 재생목록에 추가'. 듣던 곡도, 앞에 있는 창도 그대로 둔다. 켜지는 중이면 지난 목록 뒤에 넣는다
    private async void AddRequested(string[] files)
    {
        await _restored.Task;
        try { await AddAsync(files); }
        catch (Exception ex) { ShowNotice(Strings.CannotAdd(Reasons.Of(ex))); }
    }

    private void ShowNotice(string text) => ShowNotice(text, 2.5);

    private void ShowNotice(string text, double seconds)
    {
        NoticeText.ShowWords(text);
        Notice.Show();
        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromSeconds(seconds);
        _noticeTimer.Start();
    }

    // ------------------------------------------------------------ 단축키

    /// <param name="Repeats">키를 누르고 있으면 계속 실행한다.</param>
    private sealed record Command(Func<Shortcut> Key, Action Run, bool Repeats = false);

    // 새 단축키는 AppSettings에 속성을, SettingsCatalog에 이름을, 여기에 할 일을 추가한다
    private Command[] BuildCommands(AppSettings s, Player player) =>
    [
        new(() => s.KeyPlayPause, player.Toggle),
        new(() => s.KeyPlaySelected, () => { if (!Playlist.PlaySelected() && !player.IsPlaying) player.Toggle(); }),
        new(() => s.KeyNext, player.Next),
        new(() => s.KeyPrevious, player.Previous),
        new(() => s.KeyForward, () => player.SeekBy(5), true),
        new(() => s.KeyBack, () => player.SeekBy(-5), true),
        new(() => s.KeyVolumeUp, () => NowPlaying.StepVolume(1), true),
        new(() => s.KeyVolumeDown, () => NowPlaying.StepVolume(-1), true),
        new(() => s.KeyMute, NowPlaying.ToggleMute),
        new(() => s.KeyOrderNormal, () => NowPlaying.SetShuffle(false)),
        new(() => s.KeyOrderShuffle, () => NowPlaying.SetShuffle(true)),
        new(() => s.KeyRepeat, NowPlaying.ChangeRepeat),
        new(() => s.KeyLyrics, NowPlaying.ToggleLyrics),
    ];

    // 목록이나 버튼에 포커스가 있어도 단축키가 먼저다
    private void Root_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Tab) _tabbing = true;
        if (Typing) return;
        if (ShortcutKeys.Read(e) is not { } pressed || NeededByFocused(pressed)) return;
        if (_commands.FirstOrDefault(c => c.Key() == pressed) is not { } command) return;
        e.Handled = true;
        if (command.Repeats || !e.KeyStatus.WasKeyDown) command.Run();
    }

    // 글자를 치는 동안에는 단축키를 쓰지 않는다
    private bool Typing => FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox;

    // Tab으로 고른 버튼과 슬라이더는 키보드로 쓸 수 있어야 한다
    private bool NeededByFocused(Shortcut pressed) => _tabbing && pressed.Modifiers == VirtualKeyModifiers.None
        && FocusManager.GetFocusedElement(Root.XamlRoot) switch
        {
            ButtonBase => pressed.Key is VirtualKey.Space or VirtualKey.Enter,
            Slider => pressed.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down,
            _ => false,
        };

    [DllImport("kernel32.dll")] private static extern bool TerminateProcess(nint process, uint exitCode);
}
