using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using MusicPlayer.Library;

namespace MusicPlayer.Playback;

public enum RepeatMode { Off, All, One }

/// <summary>순서를 통째로 바꿀 수 있는 곡 목록.</summary>
internal sealed partial class TrackList : ObservableCollection<Track>
{
    /// <param name="order">지금 목록과 같은 곡들</param>
    public void Reorder(IReadOnlyList<Track> order)
    {
        if (Items.SequenceEqual(order)) return;
        CheckReentrancy();
        for (int i = 0; i < order.Count; i++) Items[i] = order[i];
        OnPropertyChanged(new("Item[]"));
        OnCollectionChanged(new(NotifyCollectionChangedAction.Reset));
    }
}

/// <summary>재생목록과 재생 상태. 목록이 비어 있을 수 있다.</summary>
public sealed class Player : ISoundSource
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly OutputDevices _devices = new();
    private readonly TrackList _tracks = [];
    private AudioEngine? _engine;                       // 지금 곡의 소리. 아직 틀지 않았거나 여는 중이면 null
    private Task<AudioEngine>? _opening;                // 뒤에서 지금 곡을 여는 중. 다 열리면 그사이 바뀐 상태(재생, 위치, 음량)를 그대로 입힌다
    private CancellationTokenSource _cancel = new();    // _opening을 그만두게 한다
    private TimeSpan _start;                            // 열리면 시작할 위치
    private bool _fadeIn;                               // 열리면 소리를 서서히 키운다
    private Task _leaving = Task.CompletedTask;         // 앞서 재생하던 곡들이 모두 장치를 놓는 때
    private double _volume = 1;
    private readonly HashSet<Track> _shuffled = [];     // 셔플로 이번 차례에 이미 재생한 곡
    // 셔플에서 이전 곡으로 되짚어 갈 길. 끝에 있는 곡이 가장 가깝다. 프로그램을 끄면 잊는다
    private readonly List<Track> _heard = [];           // 지금 곡 전에 들은 곡
    private readonly List<Track> _ahead = [];           // 되짚어 오며 지나온 곡. 다음 곡을 누르면 이 순서로 돌아간다
    private Track? _pick;                               // 셔플이 미리 골라 둔 다음 곡

    public Player()
    {
        _timer.Tick += (_, _) => PositionChanged?.Invoke();
        _devices.Changed += () => { if (_engine is not null) _engine.FollowDevice(); else if (CancelOpening()) Load(); };
    }

    public ObservableCollection<Track> Tracks => _tracks;
    /// <summary>지금 곡의 순서. 목록이 비어 있으면 -1.</summary>
    public int Index => Current is null ? -1 : Tracks.IndexOf(Current);
    /// <summary>지금 곡. 목록이 비어 있으면 null.</summary>
    public Track? Current { get; private set; }
    /// <summary>지금 곡으로 올 때 목록을 거슬러 왔는지. 이전 곡으로 가거나 더 앞에 있는 곡을 고른 경우.</summary>
    public bool MovedBack { get; private set; }
    public bool IsPlaying { get; private set; }

    /// <summary>셔플이나 반복과 상관없이 바로 다음에 재생할 곡. 한 곡만 예약되며, 그 곡이 나오면 비워진다. 없으면 null.</summary>
    public Track? Reserved
    {
        get;
        set
        {
            if (field == value) return;
            if (field is not null) field.IsReserved = false;
            field = value;
            if (field is not null) field.IsReserved = true;
            ReservedChanged?.Invoke();
        }
    }

    /// <summary>모든 곡을 한 번씩 섞어서 재생한다.</summary>
    public bool Shuffle
    {
        get;
        set
        {
            field = value;
            _shuffled.Clear();
            _pick = null;
            if (Current is not null) _shuffled.Add(Current);
            ModeChanged?.Invoke();
        }
    }

    public RepeatMode Repeat { get; set { field = value; ModeChanged?.Invoke(); } }

    public double Volume
    {
        get => _volume;
        set { _volume = value; if (_engine is not null) _engine.Volume = value; }
    }

    /// <summary>재생하거나 멈출 때, 이전·다음 곡으로 넘길 때 소리를 서서히 키우고 줄인다.</summary>
    public bool Fade { get; set; } = true;

    /// <summary>소리를 낼 장치와 방식. 재생 중에 바꾸면 듣던 곳부터 이어 간다.</summary>
    public OutputChoice Output
    {
        get;
        set
        {
            if (field == value) return;
            bool opening = CancelOpening();
            field = value;
            if (_engine is not null) _engine.Use(value);
            else if (opening) Load();
        }
    }

    /// <summary>지금 곡을 독점 모드로 내고 있는지. 다음 곡의 장치를 여는 동안에는 앞 곡의 값을 그대로 두어 깜빡이지 않는다.</summary>
    public bool IsExclusive
    {
        get;
        private set
        {
            if (field == value) return;
            field = value;
            ExclusiveChanged?.Invoke();
        }
    }

    public TimeSpan Position
    {
        get
        {
            if (Current is null) return TimeSpan.Zero;
            var p = _engine?.Position ?? _start;
            return p < Current.Duration ? p : Current.Duration;
        }
    }

    public event Action? TrackChanged;
    public event Action? StateChanged;
    public event Action? PositionChanged;
    /// <summary>셔플이나 반복이 바뀜.</summary>
    public event Action? ModeChanged;
    /// <summary>예약한 곡이 바뀌거나 비워짐.</summary>
    public event Action? ReservedChanged;
    public event Action<Exception>? Failed;
    /// <summary>독점 모드로 열 수 없어 공유 모드로 재생함. 오류는 그 이유.</summary>
    public event Action<Exception>? Shared;
    /// <summary><see cref="IsExclusive"/>가 바뀜.</summary>
    public event Action? ExclusiveChanged;
    /// <summary>파일이 없다고 표시해 둔 곡이 재생됨.</summary>
    public event Action? Returned;
    /// <summary>곡이 목록에 들어옴 (화면에 보여줄 곡의 순서).</summary>
    public event Action<int>? TracksAdded;

    // ------------------------------------------------------------ 목록

    /// <summary>목록의 at 자리에 차례로 넣는다. 목록 길이와 같으면 맨 끝. 재생 중인 곡에는 영향이 없다.</summary>
    /// <param name="choose">아직 고른 곡이 없을 때, 넣은 곡 가운데 몇 번째를 고를지. 음수면 고르지 않고 둔다.</param>
    public void Insert(int at, IReadOnlyList<Track> tracks, int choose = 0)
    {
        for (int i = 0; i < tracks.Count; i++) Tracks.Insert(at + i, tracks[i]);
        if (Current is null && choose >= 0) SetCurrent(at + choose, false);
        TracksAdded?.Invoke(at);
    }

    /// <summary>목록에 있는 곡의 바로 앞과 뒤에 차례로 넣는다. 재생에는 영향이 없다.</summary>
    public void Surround(Track track, IReadOnlyList<Track> before, IReadOnlyList<Track> after)
    {
        int at = Tracks.IndexOf(track);
        for (int i = 0; i < after.Count; i++) Tracks.Insert(at + 1 + i, after[i]);
        for (int i = 0; i < before.Count; i++) Tracks.Insert(at + i, before[i]);
        TracksAdded?.Invoke(at + before.Count);
    }

    /// <summary>새 곡을 순서에 맞는 자리마다 넣는다. 재생에는 영향이 없다.</summary>
    /// <param name="order">지금 목록의 곡과 새 곡을 모두 늘어놓은 것</param>
    public void Merge(IReadOnlyList<Track> order)
    {
        var here = Tracks.ToHashSet();
        int first = -1;
        for (int i = 0; i < order.Count; i++)
        {
            if (here.Contains(order[i])) continue;
            Tracks.Insert(i, order[i]);
            if (first < 0) first = i;
        }
        Reorder(order);     // 새 곡 때문에 앨범이 묶이는 모양이 달라져 있던 곡의 순서까지 바뀔 때만 할 일이 있다
        if (first >= 0) TracksAdded?.Invoke(first);
    }

    /// <summary>목록에서 뺀다. 재생 중인 곡을 빼면 예약한 곡이나 그다음 곡으로 넘어가고, 다음 곡이 없으면 멈춘다.</summary>
    public void Remove(IEnumerable<Track> tracks)
    {
        var gone = tracks.ToHashSet();
        _shuffled.ExceptWith(gone);
        _heard.RemoveAll(gone.Contains);
        _ahead.RemoveAll(gone.Contains);
        if (Reserved is not null && gone.Contains(Reserved)) Reserved = null;
        bool lost = Current is not null && gone.Contains(Current);
        int at = Tracks.Take(Index).Count(t => !gone.Contains(t));      // 지금 곡까지 빠지면 그다음 곡이 올 자리
        for (int i = Tracks.Count - 1; i >= 0; i--)
            if (gone.Contains(Tracks[i])) Tracks.RemoveAt(i);

        if (!lost) return;
        if (Reserved is not null) at = Tracks.IndexOf(Reserved);
        bool end = at == Tracks.Count;
        if (end) at = Tracks.Count > 0 ? 0 : -1;
        if (IsPlaying && at >= 0 && (!end || Repeat == RepeatMode.All)) Play(Usable(at, 1));
        else Select(at);
    }

    /// <summary>목록을 통째로 바꾼다. 지금 곡이 새 목록에도 있으면 그대로 이어지고, 없으면 새 목록의 첫 곡으로 넘어간다.</summary>
    /// <param name="play">true면 듣던 곡과 상관없이 첫 곡을 처음부터 재생한다.</param>
    public void Replace(IReadOnlyList<Track> tracks, bool play = false)
    {
        var staying = tracks.ToHashSet();
        _shuffled.IntersectWith(staying);
        _heard.RemoveAll(t => !staying.Contains(t));
        _ahead.RemoveAll(t => !staying.Contains(t));
        if (_pick is not null && !staying.Contains(_pick)) _pick = null;
        if (Reserved is not null && !staying.Contains(Reserved)) Reserved = null;
        Tracks.Clear();
        foreach (var track in tracks) Tracks.Add(track);

        if (play && tracks.Count > 0) { Play(0); return; }
        if (Current is not null && staying.Contains(Current)) return;
        if (IsPlaying && tracks.Count > 0) Play(Usable(0, 1));
        else Select(tracks.Count > 0 ? 0 : -1);
    }

    /// <summary>곡들을 서로의 순서는 그대로 둔 채 한데 모아 옮긴다. 재생에는 영향이 없다.</summary>
    /// <param name="gap">들어갈 자리. 지금 목록에서 이 순서의 곡 바로 앞이며, 목록 길이와 같으면 맨 끝.</param>
    public void Move(IEnumerable<Track> tracks, int gap)
    {
        var at = tracks.Select(Tracks.IndexOf).Order().ToList();
        int end = gap;
        foreach (int i in at.Where(i => i < gap).Reverse()) MoveOne(i, --end);
        foreach (int i in at.Where(i => i >= gap)) MoveOne(i, gap++);

        void MoveOne(int from, int to) { if (from != to) Tracks.Move(from, to); }
    }

    /// <summary>목록을 이 순서로 다시 늘어놓는다. 재생에는 영향이 없다. 곡이 많아도 빠르게 한 번에 바꾸고 한 번만 알린다.</summary>
    /// <param name="order">지금 목록과 같은 곡들</param>
    public void Reorder(IReadOnlyList<Track> order) => _tracks.Reorder(order);

    /// <summary>지금 곡의 파일을 다시 읽었으니 화면에 다시 보이게 한다.</summary>
    public void Refresh() => TrackChanged?.Invoke();

    // ------------------------------------------------------------ 재생

    /// <summary>재생을 시작하지 않고 곡만 고른다.</summary>
    public void Select(int index)
    {
        SetPlaying(false);
        SetCurrent(index, index < Index);
    }

    public void Play(int index)
    {
        SetCurrent(index, index < Index, true);
        SetPlaying(true);
    }

    // 재생 중이었으면 이어서 재생하고, 멈춰 있었으면 멈춘 채로 곡만 바꾼다
    /// <param name="fade">true면 듣던 곡이 작아지는 동안 새 곡이 커진다.</param>
    private void Skip(int index, bool back, bool fade, bool remember = true)
    {
        if (fade) FadeAway();
        SetCurrent(index, back, remember);
        SetPlaying(IsPlaying, fade);
    }

    // 듣던 소리는 혼자 작아지다 사라지게 두고, 바로 다음 소리를 낼 수 있게 한다.
    // 독점 모드에서는 두 곡이 장치를 함께 쓸 수 없으므로, 빨리 줄이고 다음 곡은 그 뒤에 나온다
    private void FadeAway()
    {
        if (_engine is not null) _leaving = Task.WhenAll(_leaving, _engine.FadeAway(Output.Exclusive));
        _engine = null;
        Unload();
    }

    public void Toggle() => SetPlaying(!IsPlaying, Fade);

    /// <summary>멈춰 있으면 이어서 재생한다. 재생 중이면 그대로 둔다.</summary>
    public void Resume() { if (!IsPlaying) Toggle(); }

    /// <summary>멈추고 곡의 처음으로 돌아간다.</summary>
    public void Stop()
    {
        if (Fade) FadeAway();
        Select(Index);
    }

    public void Seek(TimeSpan position)
    {
        if (Current is null) return;
        position = position < TimeSpan.Zero ? TimeSpan.Zero : position > Current.Duration ? Current.Duration : position;
        if (_engine is not null) _engine.Seek(position);
        else
        {
            _start = position;
            if (_opening is null) Load();
        }
        PositionChanged?.Invoke();
    }

    public void SeekBy(double seconds) => Seek(Position + TimeSpan.FromSeconds(seconds));

    /// <summary>다음 곡으로 간다. 멈춰 있었으면 재생을 시작하지 않는다.</summary>
    public void Next() => Next(Fade);

    private void Next(bool fade)
    {
        if (Reserved is not null && !Exists(Reserved)) Reserved = null;
        if (Reserved is not null) { Skip(Tracks.IndexOf(Reserved), false, fade); return; }
        if (Tracks.Count == 0 || Shuffle && Retrace(_ahead, _heard, false, fade)) return;
        Skip(NextIndex(), false, fade);       // 셔플이나 맨 끝에서 처음으로 갈 때도 다음 곡이다
    }

    /// <summary>이전 곡으로 간다. 곡이 조금 지났으면 그 곡의 처음으로 간다. 멈춰 있었으면 재생을 시작하지 않는다.</summary>
    public void Previous()
    {
        if (Position <= TimeSpan.FromSeconds(3)) SkipBack();
        else if (IsPlaying && Fade)
        {
            FadeAway();
            SetPlaying(true, true);     // 새로 열어 처음부터 튼다
        }
        else Seek(TimeSpan.Zero);
    }

    /// <summary>곡이 얼마나 지났든 이전 곡으로 간다. 셔플이면 들은 순서를 거슬러 가고, 더 들은 곡이 없으면 지금 곡의 처음으로 간다.</summary>
    public void SkipBack()
    {
        if (Tracks.Count == 0) return;
        if (!Shuffle) Skip(Usable(Index - 1, -1), true, Fade);
        else if (!Retrace(_heard, _ahead, true, Fade)) Skip(Index, true, Fade);
    }

    /// <summary>다음 곡이나 이전 곡으로 넘기면 나올 곡. 넘길 곡이 없으면 null.</summary>
    public Track? Peek(bool back)
    {
        if (Tracks.Count < 2) return null;
        if (!back && Reserved is not null && Exists(Reserved)) return Reserved == Current ? null : Reserved;
        if (!Shuffle) return Tracks[back ? Usable(Index - 1, -1) : NextIndex()];
        var known = (back ? _heard : _ahead).LastOrDefault(t => t != Current && Exists(t));
        return known ?? (back ? null : Tracks[NextIndex()]);
    }

    // from의 끝에 있는 곡으로 가고, 지금 곡은 되돌아올 수 있게 to에 둔다
    private bool Retrace(List<Track> from, List<Track> to, bool back, bool fade)
    {
        while (from.Count > 0 && (from[^1] == Current || !Exists(from[^1]))) from.RemoveAt(from.Count - 1);    // 사이의 곡이 목록에서 빠지면 같은 곡이 이어질 수 있다
        if (from.Count == 0) return false;
        var track = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(Current!);
        Skip(Tracks.IndexOf(track), back, fade, false);
        return true;
    }

    /// <summary>지금 들리는 소리의 스펙트럼. 소리가 나고 있지 않으면 false.</summary>
    public bool ReadSpectrum(float[] bars)
    {
        if (!IsPlaying) return false;
        if (_engine is null) Array.Clear(bars);     // 여는 중. 곧 소리가 난다
        else _engine.ReadSpectrum(bars);
        return true;
    }

    public bool ReadWave(float[] left, float[] right)
    {
        if (!IsPlaying) return false;
        if (_engine is not null) _engine.ReadWave(left, right);
        else { Array.Clear(left); Array.Clear(right); }
        return true;
    }

    public (SoundLevel Left, SoundLevel Right)? ReadMeter() => !IsPlaying ? null : _engine?.ReadMeter() ?? default;

    /// <summary>지금 들리는 소리의 왼쪽과 오른쪽 채널 밝기(0~1). 음소거했으면 0, 재생 중이 아니면 null.</summary>
    public (double Left, double Right)? ReadLevels() => !IsPlaying ? null : _volume == 0 || _engine is null ? (0, 0) : _engine.ReadLevels();

    public void Close()
    {
        _timer.Stop();
        _cancel.Cancel();
        _engine?.Dispose();     // 바로 끝나므로 뒤로 미루지 않는다
        _devices.Dispose();
    }

    private int NextIndex()
    {
        if (!Shuffle || Tracks.Count < 2) return Usable(Index + 1, 1);
        if (_pick is not null && Tracks.IndexOf(_pick) is >= 0 and var picked && Exists(_pick)) return picked;
        while (true)
        {
            if (Tracks.All(t => t.IsMissing || _shuffled.Contains(t))) { _shuffled.Clear(); _shuffled.Add(Current!); }     // 한 바퀴 돌았으면 새로 섞는다
            var left = Enumerable.Range(0, Tracks.Count).Where(i => !Tracks[i].IsMissing && !_shuffled.Contains(Tracks[i])).ToList();
            if (left.Count == 0) return Index;      // 지금 곡 말고는 파일이 모두 없다
            int index = left[Random.Shared.Next(left.Count)];
            _pick = Tracks[index];
            if (Exists(_pick)) return index;        // 없으면 표시가 남아 다음번에는 고르지 않는다
        }
    }

    // 저절로 넘어갈 곡의 파일이 있는지. 켜진 직후에는 파일 확인(MusicLibrary.CheckAsync)이 아직 끝나지 않았을 수 있고
    // 그 뒤에 지워졌을 수도 있으므로, 고를 때마다 직접 보고 없으면 표시해 둔다
    private bool Exists(Track track)
    {
        if (track.IsMissing || File.Exists(track.FilePath)) return !track.IsMissing;
        track.IsMissing = true;
        // 드라이브나 네트워크 폴더가 통째로 없으면, 곡마다 응답을 기다리느라 화면이 멈추지 않게 그곳의 곡을 모두 표시한다
        if (Path.GetPathRoot(track.FilePath) is { Length: > 0 } root && !Directory.Exists(root))
            foreach (var other in Tracks)
                if (other.FilePath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) other.IsMissing = true;
        return false;
    }

    // from부터 step 방향으로 한 바퀴 돌며 파일이 있는 첫 곡의 순서를 찾는다. 모두 없으면 from
    private int Usable(int from, int step)
    {
        for (int i = 0; i < Tracks.Count; i++)
            if (Exists(Tracks[Wrap(from + i * step)])) return Wrap(from + i * step);
        return Wrap(from);

        int Wrap(int at) => (at % Tracks.Count + Tracks.Count) % Tracks.Count;
    }

    // 곡이 끝나 저절로 이어질 때는 다음 곡의 첫 소리가 묻히지 않게 페이드하지 않는다
    private void OnEnded()
    {
        if (Reserved is not null && Exists(Reserved)) Next(false);
        else if (Repeat == RepeatMode.One) Skip(Index, false, false);       // 소리가 작아지며 멈추는 동안 끝난 것이면 다시 틀지 않는다
        else if (Repeat == RepeatMode.All || Shuffle || Tracks.Skip(Index + 1).Any(Exists)) Next(false);
        else Select(Index);
    }

    /// <param name="remember">true면 지금 곡을 들은 곡으로 남긴다. 켜면서 지난 곡을 고르거나 되짚어 갈 때는 남기지 않는다.</param>
    private void SetCurrent(int index, bool back, bool remember = false)
    {
        MovedBack = back;
        _pick = null;
        Unload();
        var next = index >= 0 ? Tracks[index] : null;
        if (next == Reserved && (remember || next != Current)) Reserved = null;     // 지금 곡을 한 번 더 예약해 두고 정지한 것이면 남겨 둔다
        if (remember && next != Current)
        {
            if (Index >= 0) _heard.Add(Current!);       // 목록에서 빠진 곡이면 남기지 않는다
            _ahead.Clear();
        }
        if (Current is not null) Current.IsCurrent = false;
        Current = next;
        if (Current is not null) { Current.IsCurrent = true; _shuffled.Add(Current); }
        TrackChanged?.Invoke();
    }

    /// <param name="fade">true면 소리를 서서히 키우거나 줄인다.</param>
    private void SetPlaying(bool playing, bool fade = false)
    {
        if (Current is null) playing = false;
        IsPlaying = playing;
        if (playing) _timer.Start();
        else _timer.Stop();
        if (_engine is not null) Drive(_engine, fade);
        else
        {
            _fadeIn = fade;
            if (playing && _opening is null) Load();
        }
        if (!playing) IsExclusive = false;
        StateChanged?.Invoke();
    }

    // 지금 상태대로 틀거나 멈춘다
    private void Drive(AudioEngine engine, bool fade)
    {
        if (IsPlaying) engine.Play(fade);
        else engine.Pause(fade);
        // 멈추는 중에 다시 튼 것이면 장치를 그대로 쥐고 있어 새로 열었다는 알림이 오지 않을 수 있다
        if (!IsPlaying || !engine.WantsExclusive) IsExclusive = false;
        else if (engine.IsExclusive) IsExclusive = true;
    }

    // 지금 곡을 뒤에서 열고, 다 열리면 지금 상태대로 튼다. 그사이 다른 곡으로 넘어갔으면 버린다
    private async void Load()
    {
        var track = Current!;
        _cancel = new();
        var opening = _opening = AudioEngine.OpenAsync(track.FilePath, Output, _leaving, _cancel.Token);
        AudioEngine engine;
        try { engine = await opening; }
        catch (Exception e) when (opening != _opening || e is System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException
                                    or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            if (opening != _opening) return;
            _opening = null;
            _start = TimeSpan.Zero;
            Exists(track);          // 켜자마자 없는 곡을 튼 것이면 확인이 끝나기 전에도 바로 옅어진다
            if (IsPlaying) SetPlaying(false);
            PositionChanged?.Invoke();
            Failed?.Invoke(e);
            return;
        }
        if (opening != _opening) return;
        _opening = null;
        _engine = engine;
        engine.Volume = _volume;
        var length = engine.CountedDuration ?? track.Duration;
        if (track.Duration > TimeSpan.Zero) _start *= length / track.Duration;      // 틀린 길이로 그린 막대에서 고른 자리다
        engine.Ended += () => { if (engine == _engine) OnEnded(); };
        engine.Failed += e => { if (engine == _engine) { Select(Index); Failed?.Invoke(e); } };
        engine.Shared += e => { if (engine == _engine) Shared?.Invoke(e); };
        engine.ExclusiveChanged += on => { if (engine == _engine) IsExclusive = on && IsPlaying; };
        if (_start > TimeSpan.Zero) engine.Seek(_start);
        track.SetDuration(length);      // 화면이 막대를 다시 그리므로 자리를 옮긴 다음에 한다
        Drive(engine, _fadeIn);
        if (track.IsMissing) { track.IsMissing = false; Returned?.Invoke(); }
    }

    // 지금 곡을 여는 중이면 그만두고 true. 이미 열린 것은 버린다
    private bool CancelOpening()
    {
        if (_opening is null) return false;
        _cancel.Cancel();
        var unused = DiscardAsync(_opening);
        if (!Output.Exclusive) _leaving = Task.WhenAll(_leaving, unused);       // 독점 모드는 소리를 낼 때 장치를 열므로 기다릴 것이 없다
        _opening = null;
        return true;

        static async Task DiscardAsync(Task<AudioEngine> opening)
        {
            try { await (await opening).Release(); }
            catch (Exception) { }       // 그만뒀거나 열 수 없는 곡이었다. 이미 다른 곡으로 넘어갔으니 알리지 않는다
        }
    }

    // 지금 곡의 소리를 버린다
    private void Unload()
    {
        CancelOpening();
        if (_engine is not null) _leaving = Task.WhenAll(_leaving, _engine.Release());
        _engine = null;
        _start = TimeSpan.Zero;
    }
}
