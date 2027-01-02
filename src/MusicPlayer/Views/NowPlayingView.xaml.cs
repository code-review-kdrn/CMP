using System.ComponentModel;
using System.Diagnostics;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Appearance;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using MusicPlayer.Settings;
using Windows.UI.ViewManagement;

namespace MusicPlayer.Views;

/// <summary>앨범아트, 곡 정보, 시각화, 재생 조작.</summary>
public sealed partial class NowPlayingView : UserControl
{
    private const double VolumeStep = 5;
    private const double ControlsWidth = 392;       // 납작한 창에서 앨범아트에 내주지 않는 폭
    private const double LyricsGap = 28;            // 앨범아트와 가사 사이
    private const double MaxLyricsWidth = 560;      // 넓은 창에서는 앨범아트와 가사를 함께 가운데로 모은다
    private const double SmallTitle = 0.85;         // 가사를 열었을 때 앨범아트 밑으로 간 곡 이름의 크기
    private const double SmallTitleGap = 12;        // 그때 앨범아트와 곡 이름 사이
    private const double SwitchTop = 7, SwitchSpace = 42;      // 가사를 열었을 때 앨범아트 위 자동 스크롤 버튼의 자리와, 앨범아트가 비켜 줄 높이
    private const double LyricsSeconds = 0.4;       // 가사를 여닫는 데 걸리는 시간

    private Player _player = null!;
    private AppSettings _settings = null!;
    private bool _syncing = true;       // 코드가 슬라이더 값을 바꾸는 중 (이벤트 무시)
    private (Track? Track, int? Version) _shown;        // 마지막으로 보이게 한 곡과, 그때의 Track.Version
    private Track? _artTrack;           // 지금 앨범아트와 이름이 보이는 곡
    private int? _artVersion;
    private Exception? _error;          // 지금 곡을 재생하지 못한 까닭. 가수 자리에 보여준다
    private (Track Track, LoadedImageSurface? Art)? _peeked;       // 앨범아트를 끄는 동안 옆에 미리 보인 곡. 그림은 Art에 붙어 있는 동안만 쓸 수 있다
    private Track? _grabbed;            // 재생 위치 손잡이를 잡고 있는 동안, 잡았을 때의 곡
    private bool _endWanted;            // 손잡이를 곡의 끝에 대고 있음. 놓을 때 옮긴다

    private Track? _lyricsTrack;        // 가사가 있는지 확인을 마친 곡
    private int? _lyricsVersion;
    private string? _lyrics;
    private bool HasLyrics => _lyrics is not null;
    private bool _compact;
    private double _roomLeft, _roomRight;
    private double _open, _openFrom;    // 가사가 열린 정도. 0이면 앨범아트만, 1이면 다 열림
    private bool _moving;               // 여닫는 중
    private readonly Stopwatch _clock = new();
    private readonly UISettings _system = new();

    public NowPlayingView()
    {
        InitializeComponent();
        // Slider가 먼저 처리한 입력도 받는다
        SeekSlider.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => _grabbed = _player.Current), true);
        SeekSlider.AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => ReleaseSeek()), true);
        foreach (var icon in new[] { PlayIcon, PauseIcon })
        {
            icon.OpacityTransition = new() { Duration = TimeSpan.FromSeconds(0.2) };
            icon.ScaleTransition = new() { Duration = TimeSpan.FromSeconds(0.25) };
            icon.SizeChanged += (_, e) => icon.CenterPoint = new(e.NewSize.ToVector2() / 2, 0);
        }
    }

    public void Attach(Player player, AppSettings settings, Theme theme)
    {
        _player = player;
        _settings = settings;
        _syncing = false;
        Titles.Attach(Art);
        Titles.LineResized += PlaceArt;

        Wave.Attach(player);
        ShowWave();
        Lamps.Source = player.ReadLevels;
        Art.Peeking += PeekArt;
        Art.Stopped += () => _peeked = null;        // 들어오지 않은 그림은 닫혔다
        Art.Swiped += back => { if (back) player.SkipBack(); else player.Next(); };
        theme.Changed += ShowWave;
        settings.PropertyChanged += OnSettingChanged;
        player.TrackChanged += ShowTrack;
        player.StateChanged += ShowState;
        player.ExclusiveChanged += () => ExclusiveBadge.Visibility = player.IsExclusive ? Visibility.Visible : Visibility.Collapsed;
        player.PositionChanged += ShowPosition;
        player.ModeChanged += ShowMode;
        player.Failed += error =>
        {
            _error = error;
            if (_artTrack == player.Current) ShowTitle();       // 아니면 앨범아트가 넘어갈 때 함께 나온다
        };

        Languages.Changed += ShowLanguage;

        LyricsPanel.Progress = () => HasLyrics && _lyricsTrack is { } track && track == player.Current && track.Duration > TimeSpan.Zero
            ? player.Position / track.Duration : null;
        ShowLyricsSize();
        ShowAutoScroll();
        ShowTimeMode();
        ShowTrack();
        ShowState();
        ShowMode();
        ShowVolume();

        void ShowWave() => Wave.Show(theme.Visualizer, theme.Spectrum);
    }

    /// <summary>잠깐 띄워 알릴 말. 버튼을 누르든 단축키를 누르든 똑같이 알리도록, 알릴 것이 있는 조작은 모두 여기서 한다.</summary>
    public event Action<string>? Noticed;

    /// <summary>창이 닫힐 때 화면 갱신을 멈춘다.</summary>
    public void Stop()
    {
        Wave.Stop();
        Lamps.Stop();
        StopMoving();
    }

    /// <summary>창을 끄는 동안 시각화와 등, 가사를 멈춰 둔다.</summary>
    public bool Paused { set => Wave.Paused = Lamps.Paused = LyricsPanel.Paused = value; }

    // ------------------------------------------------------------ 배치

    /// <summary>납작한 창(compact)이면 왼쪽에 앨범아트, 오른쪽에 곡 이름·진행 막대·버튼을 세로 가운데로 모은다.</summary>
    /// <param name="width">쓸 수 있는 폭 (compact일 때만 사용)</param>
    /// <param name="height">창 높이</param>
    /// <param name="artSize">compact일 때 앨범아트가 차지할 수 있는 높이</param>
    /// <param name="titleTop">compact일 때 곡 이름이 창 버튼과 겹치지 않게 위에 비워 둘 높이</param>
    /// <param name="left">이 화면의 왼쪽 끝에서 창 끝까지</param>
    /// <param name="right">이 화면의 오른쪽 끝에서 재생목록의 경계선이나 창 끝까지</param>
    public void SetLayout(bool compact, double width, double height, double artSize, double titleTop, double left, double right)
    {
        bool c = _compact = compact;
        PlayArea.Padding = c ? new Thickness(0, 0, 6, 0) : new Thickness(28, 0, 28, 0);
        PlayArea.ColumnSpacing = c ? 24 : 0;
        // 넘어가는 앨범아트는 창 끝과 경계선까지 가서 사라진다. 납작한 창에서는 곡 이름을 덮지 않게 한다
        (_roomLeft, _roomRight) = (left + PlayArea.Padding.Left, c ? 12 : right + PlayArea.Padding.Right);

        // 좁은 창에서는 버튼과 음량 막대가 들어갈 폭을 먼저 남긴다
        ArtColumn.Width = new GridLength(c ? Math.Max(0, Math.Min(artSize, Math.Min(width * 0.35, width - ControlsWidth))) : 0);
        Grid.SetColumnSpan(Stage, c ? 1 : 2);
        Grid.SetRowSpan(Stage, c ? 6 : 2);
        TopRow.MinHeight = c ? titleTop : 0;
        BottomRow.Height = c ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        Titles.Align(c ? HorizontalAlignment.Left : HorizontalAlignment.Center);
        Titles.Margin = c ? new Thickness(0) : new Thickness(0, 17, 0, -1);
        // 아래로 내려 진행 막대에 가깝게 둔다. 반사의 흐린 끝만 막대 자리에 걸친다
        Wave.Margin = c ? new Thickness(0, 16, 0, -12) : new Thickness(36, 16, 36, -12);
        Wave.Visibility = !c || height >= 260 ? Visibility.Visible : Visibility.Collapsed;
        WaveRow.Height = new GridLength(Wave.Visibility == Visibility.Collapsed ? 0 : c || height < 620 ? 62 : 98);
        PlayButton.Width = PlayButton.Height = c ? 52 : 68;
        PlayButton.FontSize = c ? 28 : 36;
        LyricsArea.Visibility = c ? Visibility.Collapsed : Visibility.Visible;
        PlaceControls();
        PlaceArt();
    }

    private void Controls_SizeChanged(object sender, SizeChangedEventArgs e) => PlaceControls();

    // 재생 버튼은 가운데에 두지만, 납작한 창에서 음량 막대가 비좁으면 막대가 다 펴질 만큼만 오른쪽으로 민다. 그래도 비좁으면 등을 감춘다
    private void PlaceControls()
    {
        const double besideVolume = 76, gap = 4, cramped = 60;      // 음량 막대 옆의 음소거 버튼·등·여백, 재생 버튼과 오른쪽 버튼 사이에 남길 자리, 막대가 이보다 짧으면 비좁다
        double right = ModeButtons.ActualWidth + ModeButtons.Margin.Right + gap;
        double room = Math.Max(0, Controls.ActualWidth - PlayButtons.ActualWidth - right);
        VolumeSide.MinWidth = _compact ? Math.Min(room, besideVolume + VolumeColumn.MaxWidth) : 0;
        Lamps.Visibility = _compact && room < besideVolume + cramped ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Part_SizeChanged(object sender, SizeChangedEventArgs e) => PlaceArt();

    // 앨범아트와 곡 이름, 가사를 지금 열린 정도에 맞게 놓는다. 납작한 창에는 가사가 없다
    private void PlaceArt()
    {
        double w = Stage.ActualWidth, h = Stage.ActualHeight, open = _compact ? 0 : _open;
        double title = Titles.ActualHeight, above = Titles.Margin.Top, row = above + title + Titles.Margin.Bottom;     // 곡 이름이 차지하는 높이
        LyricsPanel.Visibility = AutoScrollBar.Visibility = open > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (open == 0 || w == 0 || h <= row)
        {
            Art.Margin = new Thickness(0, 0, 0, _compact ? 0 : row);
            Art.SetRoom(_roomLeft, _roomRight);
            PlaceTitle(0, 0, 1, double.PositiveInfinity, 0);
            return;
        }
        double full = Math.Min(w, h - row), below = SmallTitleGap + title * SmallTitle;
        double small = Math.Max(0, Math.Min(w * 0.36, Math.Min(h * 0.7, h - SwitchSpace - below)));
        double text = Math.Clamp(w - small - LyricsGap, 0, MaxLyricsWidth), start = (w - small - LyricsGap - text) / 2;
        double top = Math.Max(SwitchSpace, (h - small - below) / 2);      // 앨범아트와 곡 이름을 한 덩어리로 세로 가운데에 둔다
        double size = double.Lerp(full, small, open), x = double.Lerp((w - full) / 2, start, open), y = double.Lerp((h - row - full) / 2, top, open), rest = w - x - size;
        Art.Margin = new Thickness(x, y, rest, h - y - size);
        Art.SetRoom(_roomLeft + x, double.Lerp(_roomRight + rest, LyricsGap / 2, open));      // 넘어가는 앨범아트가 가사를 덮지 않게 한다
        PlaceTitle(start * open, (top + small + SmallTitleGap - (h - row + above)) * open, double.Lerp(1, SmallTitle, open), double.Lerp(w, small / SmallTitle, open), open);

        // 가사는 처음부터 제자리에서 나타나, 움직이는 동안 줄이 다시 나뉘지 않는다
        LyricsPanel.Margin = new Thickness(start + small + LyricsGap, 0, 0, 0);
        LyricsPanel.Width = text;
        AutoScrollBar.Margin = new Thickness(start, SwitchTop, 0, 0);
        AutoScrollBar.Width = small;
        LyricsPanel.Opacity = AutoScrollBar.Opacity = Math.Clamp((open - 0.5) * 2, 0, 1);
    }

    /// <param name="width">글자가 이보다 길면 줄인다</param>
    /// <param name="left">0이면 원래 정렬대로, 1이면 왼쪽 끝에 붙인다</param>
    private void PlaceTitle(double x, double y, double scale, double width, double left)
    {
        (TitleMove.TranslateX, TitleMove.TranslateY) = (x, y);
        TitleMove.ScaleX = TitleMove.ScaleY = scale;
        Titles.Place(width, left);
    }

    // ------------------------------------------------------------ 상태 표시

    private void ShowTrack()
    {
        var t = _player.Current;
        bool renewed = t is not null && t == _shown.Track && t.Version != _shown.Version;
        if (t != _shown.Track)
        {
            if (_shown.Track is not null) _shown.Track.PropertyChanged -= OnTrackChanged;
            if (t is not null) t.PropertyChanged += OnTrackChanged;
        }
        _shown = (t, t?.Version);
        if (!renewed)       // 파일을 다시 읽었을 뿐이면 재생하지 못한 까닭을 지우지 않는다
        {
            _endWanted = false;
            _error = null;
        }
        TotalText.Text = t?.DurationText ?? "";
        SeekSlider.IsEnabled = Art.IsHitTestVisible = t is not null;
        ShowPosition();
        ShowArt(t);
        ShowInfo(t);
        ShowLyrics(t);
    }

    // 보여주고 있는 곡의 길이를 뒤에서 새로 세었다
    private void OnTrackChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Track.DurationText) || sender != _player.Current) return;
        TotalText.Text = _player.Current!.DurationText;
        ShowPosition();
        ShowInfo(_player.Current);
    }

    // 다 읽을 때까지 앞 곡의 정보를 두어, 같은 형식이 이어지면 깜빡이지 않는다
    private async void ShowInfo(Track? track)
    {
        int? version = track?.Version;
        var info = track is null ? null : await Task.Run(() => TrackInfo.Read(track.FilePath, track.Duration));
        if (track != _player.Current || track?.Version != version) return;       // 기다리는 사이 곡이 바뀌었거나 파일을 다시 읽었으면 버린다
        InfoText.Text = info?.Summary ?? "";
    }

    private async void ShowArt(Track? track)
    {
        bool same = track == _artTrack;
        int? version = track?.Version;
        if (same)       // 끌어서 넘겼는데 같은 곡이 다시 나왔거나, 파일이 바뀌어 다시 읽었다
        {
            Art.Settle();
            ShowTitle();
            if (version == _artVersion) return;
        }
        bool back = _player.MovedBack;
        // 끌면서 이미 보인 그림이면 기다리지 않아, 놓은 자리에서 멈칫하지 않고 이어진다
        var art = track is null ? null : _peeked is { } peeked && peeked.Track == track ? peeked.Art : await track.LoadArtAsync();
        if (!same) _peeked = null;
        // 기다리는 사이 곡이 바뀌었거나 파일을 다시 읽었으면 버린다
        if (track != _player.Current || track?.Version != version || same != (track == _artTrack)) { Art.Discard(art); return; }
        _artVersion = version;
        if (same) { Art.Replace(art); return; }
        if (track is null || _artTrack is null) Art.Show(art);
        else Art.Slide(art, back);
        _artTrack = track;
        ShowTitle();
    }

    // 곡 이름은 앨범아트가 넘어가는 동안 겹쳐 바뀌므로 같은 때에 바꾼다
    private void ShowTitle() => Titles.Set(Art.Front, _artTrack?.Title ?? Strings.NothingToPlay,
        _error is not null ? Strings.CannotPlay(Reasons.Of(_error)) : _artTrack?.Artist ?? Strings.DropIntoWindow);

    // 앨범아트를 끌기 시작하면 그쪽에서 들어올 곡의 그림과 이름을 준비한다
    private async void PeekArt(bool back)
    {
        if (_player.Peek(back) is not { } track) return;
        var from = _player.Current;
        var art = await track.LoadArtAsync();
        if (from != _player.Current || !Art.Prepare(art, back)) { Art.Discard(art); return; }      // 기다리는 사이 곡이 바뀌었거나 놓았다
        Titles.Set(1 - Art.Front, track.Title, track.Artist);
        _peeked = (track, art);
    }

    // ------------------------------------------------------------ 가사

    private async void ShowLyrics(Track? track)
    {
        int? version = track?.Version;
        if (track is not null && track == _lyricsTrack && version == _lyricsVersion) return;
        bool back = _player.MovedBack;
        string? lyrics = track is null ? null : await track.ReadLyricsAsync();
        if (track != _player.Current || track?.Version != version) return;       // 기다리는 사이 곡이 바뀌었거나 파일을 다시 읽었으면 버린다
        bool first = _lyricsTrack is null, same = track is not null && track == _lyricsTrack;
        _lyricsVersion = version;
        if (same && lyrics == _lyrics) return;      // 읽던 자리를 그대로 둔다
        bool open = !same && !_compact && _open > 0 && HasLyrics && _system.AnimationsEnabled;      // 보이던 가사가 있으면 앨범아트처럼 넘긴다
        _lyricsTrack = track;
        _lyrics = lyrics;
        if (lyrics is not null) LyricsPanel.Show(lyrics, open ? back : null);      // 없는 곡이면 닫히는 동안 앞 곡의 가사가 옅어진다
        ShowLyricsState(!first);
    }

    // 가사가 없는 곡에서는 잠시 닫혔다가, 있는 곡이 나오면 다시 열린다
    private void ShowLyricsState(bool smooth)
    {
        bool on = HasLyrics && _settings.ShowLyrics;
        LyricsButton.IsChecked = on;
        LyricsButton.IsEnabled = HasLyrics;
        ShowLyricsLabel();
        LyricsPanel.IsHitTestVisible = AutoScrollBar.IsHitTestVisible = on;

        StopMoving();
        if (_open == (on ? 1 : 0)) return;
        if (!smooth || _compact || !_system.AnimationsEnabled)
        {
            _open = on ? 1 : 0;
            PlaceArt();
            return;
        }
        _openFrom = _open;
        _clock.Restart();
        _moving = true;
        CompositionTarget.Rendering += MoveArt;
    }

    private void ShowLyricsSize() => LyricsPanel.Resize(LyricsSizes.Get(_settings.LyricsSize));

    private void ShowAutoScroll()
    {
        AutoScrollButton.IsChecked = _settings.AutoScrollLyrics;
        LyricsPanel.AutoScroll = _settings.AutoScrollLyrics;
    }

    private void AutoScroll_Click(object sender, RoutedEventArgs e) => _settings.AutoScrollLyrics = AutoScrollButton.IsChecked == true;

    // 꺼진 버튼에는 툴팁이 뜨지 않으므로 버튼을 감싼 자리에 붙인다
    private void ShowLyricsLabel()
    {
        LyricsButton.SetLabel(!HasLyrics ? Strings.NoLyrics : _settings.ShowLyrics ? Strings.HideLyrics : Strings.ShowLyrics);
        ToolTipService.SetToolTip(LyricsArea, HasLyrics ? null : Strings.NoLyrics);
    }

    private void MoveArt(object? sender, object e)
    {
        double t = Math.Min(1, _clock.Elapsed.TotalSeconds / LyricsSeconds);
        _open = double.Lerp(_openFrom, LyricsButton.IsChecked == true ? 1 : 0, 1 - Math.Pow(1 - t, 3));
        if (t == 1) StopMoving();
        PlaceArt();
    }

    private void StopMoving()
    {
        if (!_moving) return;
        _moving = false;
        CompositionTarget.Rendering -= MoveArt;
    }

    private void Lyrics_Click(object sender, RoutedEventArgs e) => ToggleLyrics();

    // 가사가 없는 곡이라 꺼져 있는 버튼을 누른 것도 여기로 온다
    private void LyricsArea_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (!LyricsButton.IsEnabled) ToggleLyrics();
    }

    /// <summary>가사를 여닫는다. 가사가 없는 곡이면 그렇다고 알린다. 납작한 창에서는 아무 일도 하지 않는다.</summary>
    public void ToggleLyrics()
    {
        if (_compact) return;
        if (HasLyrics) _settings.ShowLyrics = !_settings.ShowLyrics;
        else Noticed?.Invoke(Strings.NoLyricsNotice);
    }

    private void PreviousWave_Click(object sender, RoutedEventArgs e) => _settings.Visualizer = Visualizers.Beside(_settings.Visualizer, -1).Id;

    private void NextWave_Click(object sender, RoutedEventArgs e) => _settings.Visualizer = Visualizers.Beside(_settings.Visualizer, 1).Id;

    // ------------------------------------------------------------ 재생 상태

    private void ShowState()
    {
        ShowIcon(PlayIcon, !_player.IsPlaying);
        ShowIcon(PauseIcon, _player.IsPlaying);
        Art.Forward = _player.IsPlaying;
        PlayButton.SetLabel(_player.IsPlaying ? Strings.Pause : Strings.Play);
        if (!_player.IsPlaying) return;
        Wave.Start();
        Lamps.Start();

        static void ShowIcon(UIElement icon, bool on) => (icon.Opacity, icon.Scale) = (on ? 1 : 0, new(on ? 1 : 0.4f));
    }

    private void ShowPosition()
    {
        var position = _endWanted ? _player.Current!.Duration : _player.Position;
        double p = _player.Current?.Duration is { } d && d > TimeSpan.Zero ? position / d : 0;
        _syncing = true;
        SeekSlider.Value = p;
        _syncing = false;
        LyricsPanel.Follow();
        ElapsedButton.Content = _player.Current is not { } track ? "" : _settings.ShowRemaining ? "-" + Track.Format(Seconds(track.Duration) - Seconds(position)) : Track.Format(position);

        // 화면에 보이는 초 단위로 맞춰, 지난 시간과 남은 시간을 더하면 곡 길이가 되게 한다
        static TimeSpan Seconds(TimeSpan t) => TimeSpan.FromSeconds(Math.Floor(t.TotalSeconds));
    }

    private void ShowTimeMode()
    {
        ToolTipService.SetToolTip(ElapsedButton, _settings.ShowRemaining ? Strings.ShowElapsed : Strings.ShowRemaining);
        ShowPosition();
    }

    private void ShowMode()
    {
        ShuffleButton.IsChecked = _player.Shuffle;
        ShuffleButton.SetLabel(ShuffleText);
        RepeatButton.IsChecked = _player.Repeat != RepeatMode.Off;
        RepeatButton.Content = _player.Repeat == RepeatMode.One ? "\uE8ED" : "\uE8EE";
        RepeatButton.SetLabel(RepeatText);
    }

    private string ShuffleText => _player.Shuffle ? Strings.ShuffleOn : Strings.ShuffleOff;
    private string RepeatText => _player.Repeat switch { RepeatMode.All => Strings.RepeatAll, RepeatMode.One => Strings.RepeatOne, _ => Strings.RepeatOff };

    private void ShowLanguage()
    {
        Bindings.Update();
        ShowTitle();
        ShowLyricsLabel();
        ShowState();
        ShowTimeMode();
        ShowMode();
        ShowVolume();
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.Volume)) ShowVolume();
        if (e.PropertyName == nameof(AppSettings.ShowLyrics)) ShowLyricsState(true);
        if (e.PropertyName == nameof(AppSettings.LyricsSize)) ShowLyricsSize();
        if (e.PropertyName == nameof(AppSettings.AutoScrollLyrics)) ShowAutoScroll();
        if (e.PropertyName == nameof(AppSettings.ShowRemaining)) ShowTimeMode();
    }

    private void ShowVolume()
    {
        double volume = _settings.Volume;
        _player.Volume = volume / 100;
        _syncing = true;
        VolumeSlider.Value = volume;
        _syncing = false;
        VolumeButton.Content = volume switch { 0 => "\uE74F", < 34 => "\uE993", < 67 => "\uE994", _ => "\uE995" };
        VolumeButton.SetLabel(volume == 0 ? Strings.Unmute : Strings.Mute);
    }

    // ------------------------------------------------------------ 조작

    private void Play_Click(object sender, RoutedEventArgs e) => _player.Toggle();
    private void Next_Click(object sender, RoutedEventArgs e) => _player.Next();
    private void Previous_Click(object sender, RoutedEventArgs e) => _player.Previous();
    private void Shuffle_Click(object sender, RoutedEventArgs e) => SetShuffle(ShuffleButton.IsChecked == true);
    private void Repeat_Click(object sender, RoutedEventArgs e) => ChangeRepeat();

    public void SetShuffle(bool on)
    {
        _player.Shuffle = on;
        Noticed?.Invoke(ShuffleText);
    }

    /// <summary>반복을 끔, 전체, 한 곡 순서로 바꾼다.</summary>
    public void ChangeRepeat()
    {
        _player.Repeat = (RepeatMode)(((int)_player.Repeat + 1) % 3);
        Noticed?.Invoke(RepeatText);
    }

    private void Elapsed_Click(object sender, RoutedEventArgs e) => _settings.ShowRemaining = !_settings.ShowRemaining;

    private void Seek_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_syncing || _player.Current is not { } track) return;
        // 잡고 있는 사이 곡이 바뀌었으면 새 곡은 건드리지 않는다
        if (_grabbed is not null && _grabbed != track) { ShowPosition(); return; }
        // 끌다가 끝에 닿자마자 다음 곡으로 넘어가지 않게, 끝으로 옮기는 것은 놓을 때 한다
        _endWanted = _grabbed is not null && e.NewValue >= SeekSlider.Maximum;
        if (_endWanted) ShowPosition();
        else _player.Seek(track.Duration * e.NewValue);
    }

    private void ReleaseSeek()
    {
        _grabbed = null;
        if (!_endWanted) return;
        _endWanted = false;
        _player.Seek(_player.Current!.Duration);
    }

    private void Volume_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_syncing) _settings.Volume = e.NewValue;
    }

    // 볼륨바 위에서 휠을 굴리면 음량이 바뀐다
    private void Volume_WheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var wheel = e.GetCurrentPoint(VolumeSlider).Properties;
        if (wheel.IsHorizontalMouseWheel) return;
        e.Handled = true;
        StepVolume(wheel.MouseWheelDelta / 120.0);
    }

    /// <summary>음량을 steps칸만큼 올린다. 음수면 내린다.</summary>
    public void StepVolume(double steps) => _settings.Volume = Math.Clamp(_settings.Volume + steps * VolumeStep, 0, 100);

    private void Mute_Click(object sender, RoutedEventArgs e) => ToggleMute();

    public void ToggleMute()
    {
        if (_settings.Volume > 0) _settings.UnmutedVolume = _settings.Volume;
        _settings.Volume = _settings.Volume > 0 ? 0 : _settings.UnmutedVolume;
    }
}
