using System.Collections.ObjectModel;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Appearance;
using MusicPlayer.Controls;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using MusicPlayer.Settings;
using Windows.System;

namespace MusicPlayer.Views;

/// <summary>재생목록. 두 번 눌러 재생하고, 끌어서 여러 곡을 고르거나 순서를 바꾸고, 고른 곡을 목록에서 뺄 수 있다.</summary>
public sealed partial class PlaylistView : UserControl
{
    private static readonly TimeSpan InfoDelay = TimeSpan.FromSeconds(2);      // 마우스를 이만큼 올려 두면 파일 정보를 보여준다

    private const double SimpleBelow = 340;     // 목록이 이보다 좁으면 간소한 줄로 보여준다

    private Player _player = null!;
    private MusicLibrary _library = null!;
    private AppSettings _settings = null!;
    private readonly ToolTip _info = new() { Placement = PlacementMode.Mouse, MaxWidth = 420, Padding = new Thickness(14, 10, 14, 12) };
    private readonly DispatcherTimer _infoTimer = new() { Interval = InfoDelay };
    private bool _simple;
    private string[] _words = [];               // 찾는 말. 비어 있으면 목록 전체를 보여준다
    private ObservableCollection<Track> _found = [];    // 찾는 말이 있을 때 보여주는 곡
    private bool _refreshing;
    private readonly DispatcherTimer _searchTimer = new() { Interval = TimeSpan.FromSeconds(0.15) };
    private PlaylistDrag? _drag;
    private PlaylistDrop? _drop;
    private PlaylistScroll? _scroll;
    private PlaylistRemoval? _removal;
    private Track? _wanted;                     // 가운데로 데려올 곡. 목록이 감춰져 있으면 다시 보일 때까지 기다린다
    private bool _wantedMoves;                  // 이미 보이는 곡이어도 가운데로 데려올지
    private bool _jump = true;                  // 목록이 처음 채워지거나 감춰져 있던 동안 바뀐 것은 스크롤 없이 바로 보여준다
    private bool _browsing;                     // 마우스가 재생목록 위에 있다. 곡을 고르는 중일 수 있다
    private FrameworkElement? _hovered;         // 파일 정보를 보여줄(보여주고 있는) 줄

    public PlaylistView()
    {
        InitializeComponent();
        _infoTimer.Tick += (_, _) => ShowInfo();
        _searchTimer.Tick += (_, _) => Search();
        SizeChanged += (_, _) => DispatcherQueue.TryEnqueue(ChooseRows);
        Loaded += WatchScale;
        Unloaded += (_, _) => { _browsing = false; HideInfo(); };       // 버튼에 붙여 열었다가 닫으면 마우스가 나갔다는 알림이 오지 않는다
        PointerEntered += (_, _) => _browsing = true;
        PointerExited += (_, _) => _browsing = false;
        PointerCanceled += (_, _) => _browsing = false;
        // ListView가 먼저 처리한 입력도 받는다
        TrackList.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => TakeOver()), true);
        TrackList.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, _) => TakeOver()), true);

        // 직접 넘기거나 누르면 저절로 스크롤되던 것은 멈춘다
        void TakeOver() { HideInfo(); _scroll?.Stop(); }

        // 다른 자리로 옮겨질 때마다 Loaded가 다시 오므로 한 번만 듣는다
        void WatchScale(object sender, RoutedEventArgs e)
        {
            Loaded -= WatchScale;
            XamlRoot.Changed += (_, _) => FitArt();
            FitArt();
        }
    }

    /// <summary>파일을 골라 넣겠다고 버튼을 눌렀다.</summary>
    public event Action? AddRequested;
    /// <summary>재생할 곡을 골랐다.</summary>
    public event Action? Picked;
    /// <summary>잠깐 띄워 알릴 말.</summary>
    public event Action<string>? Noticed;

    public void Attach(Player player, MusicLibrary library, AppSettings settings, Theme theme)
    {
        _player = player;
        _library = library;
        _settings = settings;
        Thumbnails.Shown = settings.ShowListArt;
        Thumbnails.Rows = RowsToLoad;
        settings.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(AppSettings.ShowListArt):
                    Thumbnails.Shown = settings.ShowListArt;
                    BuildRows();
                    break;
                case nameof(AppSettings.OpenReplaces): ShowAddLabel(); break;
                case nameof(AppSettings.SortBy) or nameof(AppSettings.SortDirection): Sort(); break;
            }
        };
        TrackList.ItemsSource = player.Tracks;
        Saved.Attach(player);
        Saved.LoadRequested += LoadSaved;
        Saved.Noticed += text => Noticed?.Invoke(text);
        Saved.Finished += SavedFlyout.Hide;
        SavedFlyout.Closed += (_, _) => SavedButton.Focus(FocusState.Pointer);      // 검색창으로 넘어가면 단축키를 쓸 수 없다
        player.TrackChanged += () =>
        {
            if (_browsing && !_jump) return;        // 고르고 있는 곡이 달아나지 않게 둔다
            if (player.Current is { } track) BringToCenter(track);
        };
        player.TracksAdded += at => BringToCenter(player.Tracks[at], false);     // 보고 있는 자리에 넣었으면 목록이 움직이지 않게
        library.Restored += () => { if (player.Current is { } track) { _jump = true; BringToCenter(track); } };     // 먼저 연 곡의 앞뒤로 지난 목록이 채워졌다
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => { DispatcherQueue.TryEnqueue(ScrollToWanted); Thumbnails.LoadSoon(); });
        player.Tracks.CollectionChanged += (_, _) => { ShowHints(); ShowCount(); RefreshFoundSoon(); };
        ShowHints();
        ShowCount();
        ShowAddLabel();
        player.ReservedChanged += ShowReserved;
        Languages.Changed += ShowLanguage;
        theme.Changed += ShowAccent;
        ShowAccent();

        void ShowAccent()
        {
            var accent = theme.Accent;
            ((SolidColorBrush)Resources["AccentBrush"]).Color = accent;
            // 파란 유리 위의 파란 표시처럼 묻히지 않게 흰색을 섞는다
            static byte Light(byte x) => (byte)(x + (255 - x) * 0.5);
            ((SolidColorBrush)Resources["NextBadgeBrush"]).Color = Windows.UI.Color.FromArgb(255, Light(accent.R), Light(accent.G), Light(accent.B));
        }
    }

    /// <summary>버튼에 붙은 메뉴처럼 열려 있는지. 간소한 줄로 보여주고, 한 번 눌러 재생한다. 닫을 때는 찾던 말과 고른 곡을 지운다.</summary>
    public bool AsMenu
    {
        get;
        set
        {
            field = value;
            ChooseRows();
            if (value) return;
            SearchBox.Text = "";
            Search();
            ClearSelection();
        }
    }

    /// <summary>지금 곡을 스크롤 없이 바로 가운데에 보여준다.</summary>
    public void ShowCurrent()
    {
        if (_player.Current is not { } track) return;
        _jump = true;
        BringToCenter(track);
    }

    /// <summary>지금 곡의 줄로 포커스를 옮긴다.</summary>
    public void FocusCurrent() => (TrackList.ContainerFromItem(_player.Current) as Control ?? TrackList).Focus(FocusState.Programmatic);

    public void ClearSelection() => TrackList.SelectedItems.Clear();

    /// <summary>지금 곡과 예약한 다음 곡은 또렷하게, 파일이 없는 곡은 더 옅게 보여준다.</summary>
    public static double RowOpacity(bool current, bool reserved, bool missing) => (current || reserved ? 1 : 0.65) * (missing ? 0.45 : 1);

    private void ShowHints()
    {
        bool empty = _player.Tracks.Count == 0;
        EmptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        NoMatchHint.Visibility = !empty && Searching && _found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowCount()
    {
        CountText.Text = Strings.TotalSongs(_player.Tracks.Count);
        ClearButton.Visibility = _player.Tracks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowReserved()
    {
        var track = _player.Reserved;
        ReservedArea.Visibility = track is null ? Visibility.Collapsed : Visibility.Visible;
        ReservedTitle.Text = track?.Title ?? "";
        ToolTipService.SetToolTip(ReservedTitle, track is null ? null : $"{track.Title}\n{track.Artist}");     // 길어서 잘린 이름도 볼 수 있게
    }

    /// <summary>목록에서 고른 곡을 재생한다. 고른 곡이 없으면 false.</summary>
    public bool PlaySelected()
    {
        if (Visibility != Visibility.Visible) return false;
        if ((TrackAt(FocusManager.GetFocusedElement(XamlRoot)) ?? TrackList.SelectedItem as Track) is not { } track) return false;
        Play(track);
        return true;
    }

    private void Play(Track track)
    {
        int i = _player.Tracks.IndexOf(track);
        if (i < 0) return;
        _player.Play(i);
        Picked?.Invoke();
    }

    // 예약한 곡이면 취소한다. 메뉴가 열려 있는 사이 목록에서 빠졌을 수 있다
    private void Reserve(Track track)
    {
        if (_player.Tracks.Contains(track)) _player.Reserved = track.IsReserved ? null : track;
    }

    private void CancelReserved_Click(object sender, RoutedEventArgs e) => _player.Reserved = null;

    // ------------------------------------------------------------ 찾기
    // 보이는 목록만 추리고, 재생 순서는 원래 목록을 따른다

    private bool Searching => _words.Length > 0;

    // 목록이 좁으면 검색창은 돋보기를 눌렀을 때만 다른 버튼 자리까지 넓게 나온다. 찾는 말이 남아 있는 동안에는 그대로 보인다
    private void PlaceTools(bool open)
    {
        open |= !_simple || SearchBox.Text.Length > 0;
        SearchBox.Visibility = SearchIcon.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        FindButton.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        Tools.Visibility = _simple && open ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(SearchBox, _simple ? 2 : 1);
    }

    private void Find_Click(object sender, RoutedEventArgs e)
    {
        PlaceTools(true);
        SearchBox.UpdateLayout();
        SearchBox.Focus(FocusState.Programmatic);
    }

    // 오른쪽 버튼 메뉴로 포커스가 넘어간 것이면, 붙여 넣을 수 있게 그대로 둔다
    private void SearchBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (SearchBox.ContextFlyout is not { IsOpen: true }) PlaceTools(false);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchTimer.Stop();
        _searchTimer.Start();
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:      // 찾은 첫 곡을 재생한다
                Search();
                if (!Searching || _found.Count == 0) return;
                Play(_found[0]);
                FocusList();
                break;
            case VirtualKey.Escape:
                SearchBox.Text = "";
                Search();
                FocusList();
                PlaceTools(false);      // 목록이 비어 있으면 포커스가 옮겨지지 않는다
                break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>검색창을 떠나 이어서 단축키를 쓸 수 있게 목록으로 포커스를 옮긴다.</summary>
    public void FocusList()
    {
        TrackList.UpdateLayout();       // 방금 바뀐 줄이 만들어져 있어야 옮겨진다
        TrackList.Focus(FocusState.Programmatic);
    }

    private void Search()
    {
        _searchTimer.Stop();
        string[] words = Track.Searchable(SearchBox.Text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.SequenceEqual(_words)) return;
        HideInfo();
        _scroll?.Stop();
        _words = words;
        ShowTracks();
        ShowHints();
        if (SearchBox.FocusState == FocusState.Unfocused) PlaceTools(false);        // 재생목록을 불러오는 등으로 찾는 말을 지웠다
        if (!Searching && _player.Current is { } track) { _jump = true; BringToCenter(track); }     // 다 찾았으면 지금 곡이 있는 곳으로 돌아간다
    }

    // 목록을 처음부터 다시 보여준다
    private void ShowTracks()
    {
        _found = [.. _player.Tracks.Where(t => t.Matches(_words))];
        TrackList.ItemsSource = Searching ? _found : _player.Tracks;
    }

    // 여러 곡을 넣거나 뺄 때는 한 곡씩 알려 오므로 한 번에 맞춘다
    private void RefreshFoundSoon()
    {
        if (!Searching || _refreshing) return;
        _refreshing = true;
        DispatcherQueue.TryEnqueue(() => { _refreshing = false; RefreshFound(); });
    }

    // 고른 곡과 스크롤 위치가 남아 있게 달라진 줄만 고친다
    private void RefreshFound()
    {
        if (!Searching) return;
        List<Track> now = [.. _player.Tracks.Where(t => t.Matches(_words))];
        var keep = now.ToHashSet();
        for (int i = _found.Count - 1; i >= 0; i--)
            if (!keep.Contains(_found[i])) _found.RemoveAt(i);
        for (int i = 0; i < now.Count; i++)
        {
            if (i < _found.Count && _found[i] == now[i]) continue;
            int at = _found.IndexOf(now[i]);
            if (at < 0) _found.Insert(i, now[i]);
            else _found.Move(at, i);
        }
        ShowHints();
    }

    // ------------------------------------------------------------ 정렬

    private void Sort_Click(object sender, RoutedEventArgs e) => Sort();

    private async void Sort()
    {
        if (_library.BeforeSort is { } reading)
        {
            Noticed?.Invoke(Strings.ReadingAlbums);
            await reading;
        }
        Rebuild(_library.Sort);
    }

    // ------------------------------------------------------------ 곡 추가와 저장된 재생목록

    private void ShowAddLabel() => AddButton.SetLabel(_settings.OpenReplaces ? Strings.OpenAsNewPlaylist : Strings.ChooseFiles);

    private void Add_Click(object sender, RoutedEventArgs e) => AddRequested?.Invoke();

    private void Saved_Click(object sender, RoutedEventArgs e)
    {
        if (Saved.Open()) FlyoutBase.ShowAttachedFlyout(SavedButton);
    }

    private async void LoadSaved(SavedPlaylist playlist)
    {
        Noticed?.Invoke(Strings.LoadingPlaylist);
        await _library.ReplaceAsync(playlist.Files, Refill);
        Noticed?.Invoke(Strings.PlaylistLoaded(playlist.Name));
        await _library.CheckAsync();
    }

    /// <summary>목록을 통째로 바꾸는 일을 한다. 찾던 말은 지운다.</summary>
    public void Refill(Action change)
    {
        SearchBox.Text = "";
        Search();
        Rebuild(change);
    }

    // 여러 곡이 한꺼번에 바뀔 때, 곡마다 줄이 따로 움직이지 않게 목록을 떼어 놓고 바꾼 다음 지금 곡이 있는 곳을 보여준다
    private void Rebuild(Action change)
    {
        HideInfo();
        _scroll?.Stop();
        TrackList.ItemsSource = null;
        change();
        ShowTracks();
        ShowHints();
        if (_player.Current is { } track) { _jump = true; BringToCenter(track); }
    }

    // ------------------------------------------------------------ 줄 모양

    // 폭에 맞는 줄 모양을 고른다. 보던 곡은 그대로 화면 가운데에 둔다
    private void ChooseRows()
    {
        bool simple = AsMenu || ActualWidth < SimpleBelow;
        if (simple == _simple || Visibility != Visibility.Visible) return;
        _simple = simple;
        ReservedBadge.Visibility = simple ? Visibility.Collapsed : Visibility.Visible;
        PlaceTools(SearchBox.FocusState != FocusState.Unfocused);
        BuildRows();
    }

    private void BuildRows()
    {
        HideInfo();
        bool shown = Visibility == Visibility.Visible;
        var middle = shown ? _scroll?.Middle : null;
        TrackList.ItemTemplate = null;      // 같은 모양이어도 새로 만들게 한다
        TrackList.ItemTemplate = (DataTemplate)Resources[_simple ? "SimpleRow" : "FullRow"];
        if (middle is not null) _scroll!.Center(middle, false);
    }

    // 앨범아트를 읽을 차례. 보이는 줄부터, 그다음 화면 바로 밖에 미리 만들어 둔 줄
    private IEnumerable<Track> RowsToLoad()
    {
        if (TrackList.ItemsPanelRoot is not ItemsStackPanel { FirstVisibleIndex: >= 0 } rows) return [];
        var (first, last) = (rows.FirstVisibleIndex, rows.LastVisibleIndex);
        return Enumerable.Range(first, last - first + 1)
            .Concat(Enumerable.Range(last + 1, Math.Max(0, rows.LastCacheIndex - last)))
            .Concat(Enumerable.Range(rows.FirstCacheIndex, Math.Max(0, first - rows.FirstCacheIndex)))
            .Where(i => i >= 0 && i < TrackList.Items.Count).Select(i => (Track)TrackList.Items[i]);
    }

    // 배율이 다른 모니터로 옮기면 앨범아트를 그 배율에 맞는 크기로 다시 읽는다
    private void FitArt()
    {
        if (XamlRoot is not { } root || root.RasterizationScale == Thumbnails.Scale) return;
        Thumbnails.Scale = root.RasterizationScale;
        BuildRows();
    }

    private void ShowLanguage()
    {
        Bindings.Update();
        BuildRows();
        ShowCount();
        ShowAddLabel();
        ShowReserved();
        RefreshFound();     // 아티스트가 없는 곡은 찾아지는 말이 달라진다
    }

    // ------------------------------------------------------------ 스크롤

    // 곡을 넣고 바로 재생하는 것처럼 요청이 잇달아 오면 마지막 곡으로만 간다
    private void BringToCenter(Track track, bool evenIfShown = true)
    {
        (_wanted, _wantedMoves) = (track, evenIfShown);
        DispatcherQueue.TryEnqueue(ScrollToWanted);
    }

    private void ScrollToWanted()
    {
        if (_wanted is not { } track) return;
        TrackList.UpdateLayout();       // 버튼에 붙여 막 열 때는 보이더라도 잠깐 높이가 없다
        if (Visibility != Visibility.Visible || _scroll is null || TrackList.ActualHeight == 0) { _jump = true; return; }
        ChooseRows();       // 줄 높이가 나중에 바뀌면 가운데가 어긋난다
        _wanted = null;
        if (_drag is { Active: true } || _drop is { Active: true }) return;      // 끄는 중에는 잡은 줄이나 놓을 자리가 달아나지 않게 둔다
        if (!_wantedMoves && !_jump && _scroll.Shows(track)) return;
        _scroll.Center(track, _settings.SmoothScroll && !_jump);
        _jump = false;
    }

    // ------------------------------------------------------------ 끌기

    // 목록이 처음 화면에 나타나야 그 안의 스크롤 영역이 생긴다
    private void TrackList_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        Thumbnails.LoadSoon();
        if (e.PreviousSize.Height == 0) DispatcherQueue.TryEnqueue(ScrollToWanted);
        if (_drag is not null || TrackList.Find<ScrollViewer>() is not { } scroller || scroller.Find<ScrollContentPresenter>() is not { } content) return;
        _scroll = new PlaylistScroll(TrackList, scroller);
        _removal = new PlaylistRemoval(TrackList, scroller);
        _ = new EdgeFade(scroller, content, FadedList);
        var rows = new PlaylistRows(TrackList, scroller);
        _drop = new PlaylistDrop(TrackList, scroller, rows, ListArea, DropLine, (TopZone, TopZoneOn), (BottomZone, BottomZoneOn));
        _drag = new PlaylistDrag(TrackList, scroller, rows, DropLine, DragLabel, DragLabelText);
        _drag.MoveRequested += MoveTracks;
        _drag.ScrollingChanged += on => ProtectedCursor = on ? InputSystemCursor.Create(InputSystemCursorShape.SizeNorthSouth) : null;
        ScrollToWanted();
    }

    private void Row_PointerPressed(object sender, PointerRoutedEventArgs e) => _drag?.Press(e);

    // 줄을 누른 것은 ListView가 처리하므로 빈 곳을 눌렀을 때만 온다
    private void TrackList_PointerPressed(object sender, PointerRoutedEventArgs e) => _drag?.Press(e);

    private void MoveTracks(List<Track> tracks, int gap)
    {
        _library.Move(tracks, WholeGap(gap));
        RefreshFound();
        // 옮기면서 풀린 선택을 되살려 이어서 옮기거나 지울 수 있게 한다
        TrackList.SelectedItems.Clear();
        foreach (var track in tracks) TrackList.SelectedItems.Add(track);
        TrackList.UpdateLayout();
        (TrackList.ContainerFromItem(tracks[0]) as Control)?.Focus(FocusState.Pointer);
    }

    // 보이는 목록의 자리를 전체 목록의 자리로 바꾼다. 찾은 곡만 보이는 동안에는 그 자리에 보이는 곡을 기준으로 삼는다
    private int WholeGap(int gap)
    {
        var rows = TrackList.Items;
        return gap < rows.Count ? _player.Tracks.IndexOf((Track)rows[gap]) : _player.Tracks.IndexOf((Track)rows[^1]) + 1;
    }

    /// <summary>창 안에서 파일을 끄는 동안 놓을 자리를 보여준다. 놓으면 어떻게 되는지를 돌려준다.</summary>
    /// <param name="at">받은 요소를 기준으로 한 마우스 위치</param>
    public string DragFiles(Func<UIElement, Windows.Foundation.Point> at)
    {
        if (Visibility != Visibility.Visible || _drop is null || _player.Tracks.Count == 0) return Strings.AddToPlaylist;
        if (!_drop.Active)
        {
            HideInfo();
            _scroll?.Stop();
        }
        _drop.Over(at);
        return _drop.At switch { DropSpot.Top => Strings.InsertTop, DropSpot.Bottom => Strings.InsertBottom, _ => Strings.InsertHere };
    }

    /// <summary>파일을 놓았거나 창 밖으로 나갔다. 놓은 자리의 다음 곡을 돌려준다. 맨 끝이면 null.</summary>
    public Track? EndFileDrag()
    {
        if (_drop is not { Active: true }) return null;
        _drop.End();
        int at = _drop.At switch { DropSpot.Top => 0, DropSpot.Bottom => _player.Tracks.Count, _ => WholeGap(_drop.Gap) };
        return at < _player.Tracks.Count ? _player.Tracks[at] : null;
    }

    // ------------------------------------------------------------ 파일 정보

    private void Row_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (ReferenceEquals(_hovered, sender) || e.Pointer.IsInContact) return;     // 버튼을 누른 채 끌거나 넘기는 동안에는 띄우지 않는다
        HideInfo();
        _hovered = (FrameworkElement)sender;
        _infoTimer.Start();
    }

    private async void ShowInfo()
    {
        _infoTimer.Stop();
        if (_hovered is not { DataContext: Track track } row) return;
        var (info, song) = await Task.Run(() =>
        {
            // 업데이트하고 처음 켰으면 앨범이나 정확한 길이를 아직 읽지 않은 곡일 수 있다
            var song = track.Info.IsPartial ? SongInfo.Read(track.FilePath) ?? track.Info : track.Info;
            return (TrackInfo.Read(track.FilePath, song.Duration), song);
        });
        if (_hovered != row || row.DataContext != track) return;        // 읽는 사이 다른 곳으로 옮김
        _info.Content = InfoContent(song, info);
        ToolTipService.SetToolTip(row, _info);      // 줄에 붙이지 않고 열면 앱이 죽는다
        _info.IsOpen = true;
    }

    private void HideInfo()
    {
        _infoTimer.Stop();
        _info.IsOpen = false;
        if (_hovered is not null) ToolTipService.SetToolTip(_hovered, null);       // 남겨 두면 다음에는 바로 떠 버린다
        _hovered = null;
    }

    private static StackPanel InfoContent(SongInfo song, TrackInfo? info)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock { Text = Path.GetFileName(song.Path), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        if (info is null)
        {
            panel.Children.Add(new TextBlock { Text = Strings.CannotRead });
            return panel;
        }
        string number = song.Number is > 0 and var n ? song.Disc > 1 ? Strings.OnDisc(n, song.Disc) : $"{n}" : Strings.Unknown;
        Add((Strings.SongName, song.Title), (Strings.Singer, song.Artist ?? Strings.Unknown), (Strings.Album, song.Album ?? Strings.Unknown), (Strings.TrackNumber, number));
        panel.Children.Add(new Border { Height = 4 });       // 곡과 파일을 나눠 보이게 띄운다
        Add((Strings.Format, info.Format), (Strings.Length, Track.Format(song.Duration)), (Strings.Quality, info.Quality), (Strings.Bitrate, info.Bitrate), (Strings.Size, info.Size));
        return panel;

        void Add(params (string Name, string Value)[] lines)
        {
            foreach (var (name, value) in lines)
            {
                var line = new Grid { ColumnDefinitions = { new() { Width = new GridLength(88) }, new() } };
                var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(text, 1);
                line.Children.Add(new TextBlock { Text = name, Opacity = 0.7 });
                line.Children.Add(text);
                panel.Children.Add(line);
            }
        }
    }

    // ------------------------------------------------------------ 삭제

    private List<Track> Selected => TrackList.SelectedItems.Cast<Track>().ToList();

    // 이어서 지울 수 있게 빠진 자리의 다음 곡을 고른다
    private void RemoveSelected()
    {
        var tracks = Selected;
        if (tracks.Count == 0 || _removal is null) return;
        int at = tracks.Min(t => TrackList.Items.IndexOf(t));
        _removal.Remove(tracks, gone =>
        {
            Take(gone);
            if (TrackList.SelectedItem is not { } next) return;
            TrackList.ScrollIntoView(next);
            TrackList.UpdateLayout();
            (TrackList.ContainerFromItem(next) as Control)?.Focus(FocusState.Programmatic);
        });
        // 줄이 흐려지는 동안 Del을 또 눌러도 다음 곡이 지워지게 미리 고른다
        var staying = TrackList.Items.Cast<Track>().Select((track, i) => (track, i)).Where(row => !_removal.IsLeaving(row.track)).ToList();
        TrackList.SelectedItem = (staying.Find(row => row.i >= at).track ?? staying.LastOrDefault().track);
    }

    private void RemoveRow_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        if (button.DataContext is not Track track) return;
        _removal?.Remove([track], gone =>
        {
            ShowRemoveButton(button.Parent, false);     // 이 줄은 다른 곡에 다시 쓰인다
            Take(gone);
        });
    }

    private void Take(List<Track> tracks)
    {
        _library.Remove(tracks);
        RefreshFound();
    }

    /// <summary>여러 곡을 한꺼번에 뺀다.</summary>
    public void TakeOut(List<Track> tracks)
    {
        if (tracks.Count > 0) Rebuild(() => _library.Remove(tracks));
    }

    // 찾는 중이어도 보이는 곡만이 아니라 전체를 비운다
    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        ClearFlyout.Hide();
        SearchBox.Text = "";
        Search();
        TakeOut([.. _player.Tracks]);
        SortButton.Focus(FocusState.Pointer);       // 검색창에 남아 있으면 단축키를 쓸 수 없다
    }

    // 지울 때 재생으로 이어지지 않게 막는다
    private void RemoveRow_Tapped(object sender, TappedRoutedEventArgs e) => e.Handled = true;
    private void RemoveRow_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => e.Handled = true;

    private void Row_PointerEntered(object sender, PointerRoutedEventArgs e) => ShowRemoveButton(sender, true);
    private void Row_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        ShowRemoveButton(sender, false);
        HideInfo();
    }

    // 삭제 버튼 위에서는 버튼 설명만 보이게 한다
    private void RemoveRow_PointerEntered(object sender, PointerRoutedEventArgs e) => HideInfo();
    private void RemoveRow_PointerMoved(object sender, PointerRoutedEventArgs e) => e.Handled = true;

    // 시간과 같은 자리를 쓴다. 간소한 줄에는 시간이 없다
    private static void ShowRemoveButton(object row, bool show)
    {
        var parts = ((Grid)row).Children;
        parts.OfType<Button>().First().Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (parts.OfType<TextBlock>().FirstOrDefault() is { } time) time.Opacity = show ? 0 : 1;
    }

    // ------------------------------------------------------------ 입력

    // 메뉴처럼 열었을 때는 한 번 누르면 재생한다. Ctrl이나 Shift를 누르고 있으면 여러 곡을 고르는 중이다
    private void TrackList_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (!AsMenu || Held(VirtualKey.Control) || Held(VirtualKey.Shift)) return;
        if (TrackAt(e.OriginalSource) is { } track) Play(track);

        static bool Held(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    }

    private void TrackList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (TrackAt(e.OriginalSource) is { } track) Play(track);
    }

    // ListView가 Enter를 먼저 가져가므로 그 전에 받는다
    private void TrackList_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        _scroll?.Stop();
        switch (e.Key)
        {
            case VirtualKey.Escape when _drag is { Active: true }: _drag.Cancel(); break;
            case var _ when _drag is { Active: true }: break;       // 끄는 중에는 목록을 바꾸지 않는다
            case VirtualKey.Delete: RemoveSelected(); break;
            case VirtualKey.Enter when TrackAt(e.OriginalSource) is { } track: Play(track); break;
            default: return;
        }
        e.Handled = true;
    }

    private void TrackList_ContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (_drag is { RightScrolled: true } && e.TryGetPosition(TrackList, out _)) { e.Handled = true; return; }     // 목록을 넘기고 놓은 것. 키보드로 열 때는 위치가 없다
        if (TrackAt(e.OriginalSource) is not { } track) return;
        e.Handled = true;
        HideInfo();
        // 고르지 않은 곡에서 열면 그 곡만 고른다
        if (!TrackList.SelectedItems.Contains(track)) TrackList.SelectedItem = track;
        int count = TrackList.SelectedItems.Count;

        var play = new MenuFlyoutItem { Text = Strings.Play, Icon = new FontIcon { Glyph = "\uE768" } };
        play.Click += (_, _) => Play(track);
        // 이미 예약한 곡이 있으면 이 곡으로 바뀐다
        var reserve = new MenuFlyoutItem
        {
            Text = track.IsReserved ? Strings.CancelPlayNext : Strings.PlayNext,
            Icon = new FontIcon { Glyph = track.IsReserved ? "\uE711" : "\uE893" },
        };
        reserve.Click += (_, _) => Reserve(track);
        var remove = new MenuFlyoutItem
        {
            Text = count > 1 ? Strings.RemoveSongs(count) : Strings.RemoveFromList,
            Icon = new FontIcon { Glyph = "\uE74D" },
            KeyboardAcceleratorTextOverride = "Del",
        };
        remove.Click += (_, _) => RemoveSelected();
        var menu = new MenuFlyout { Items = { play, reserve, remove } };
        if (e.TryGetPosition(TrackList, out var at)) menu.ShowAt(TrackList, at);
        else menu.ShowAt((FrameworkElement)e.OriginalSource);
    }

    private Track? TrackAt(object? source) =>
        source is ListViewItem item ? TrackList.ItemFromContainer(item) as Track : (source as FrameworkElement)?.DataContext as Track;
}
