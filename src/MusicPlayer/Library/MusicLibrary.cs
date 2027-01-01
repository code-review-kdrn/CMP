using MusicPlayer.Playback;
using MusicPlayer.Settings;

namespace MusicPlayer.Library;

/// <summary>재생목록을 편집하고, 다음 실행을 위해 목록을 기억한다.</summary>
/// <param name="songs">지난번에 저장해 둔 곡 정보 (<see cref="SongCache.Load"/>)</param>
public sealed class MusicLibrary(Player player, AppSettings settings, Dictionary<string, SongInfo> songs)
{
    private static readonly EnumerationOptions WholeFolder = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };
    private readonly SemaphoreSlim _turn = new(1, 1);       // 지난 목록을 불러오는 중에 끌어다 놓아도 차례대로 처리한다
    private bool _restored;
    private Task _checking = Task.CompletedTask;
    private Track? _looking;        // CheckCurrentAsync가 보고 있는 곡

    /// <summary>지난번 재생목록을 다 불러왔다.</summary>
    public event Action? Restored;

    /// <summary>목록에 있는 파일들을 확인했다. 파일이 없어, 목록에서 지울지 물어볼 곡을 준다. 없으면 비어 있다.</summary>
    public event Action<List<Track>>? MissingFound;

    /// <summary>재생하는 곡의 파일이 바뀌어 있어 새 정보로 고쳤다.</summary>
    public event Action? Renewed;

    /// <summary>지난 목록의 곡 정보가 모두 저장되어 있는지. 그러면 <see cref="RestoreAsync"/>가 기다리지 않고 바로 끝난다.</summary>
    public bool Ready { get; } = settings.Files.All(songs.ContainsKey);

    /// <summary>
    /// 지난번 재생목록과 듣던 곡을 불러온다. 재생을 시작하지는 않는다. 먼저 연 곡이 있으면 그 곡을 그대로 두고 목록만 채운다.
    /// 저장해 둔 정보를 믿고 그대로 보여주므로, 파일이 그대로 있는지는 이어서 <see cref="CheckAsync"/>로 확인한다.
    /// </summary>
    /// <param name="opening">true면 곧 다른 곡을 틀 것이므로 듣던 곡을 고르지 않는다. 틀 곡이 없었으면 <see cref="ChooseLast"/>로 고른다.</param>
    public async Task RestoreAsync(bool opening = false)
    {
        using var work = BackgroundWork.Begin();
        await _turn.WaitAsync();
        try
        {
            if (_restored) return;      // 켜자마자 연 파일로 목록을 새로 만들었다 (OpenAsync)
            Track[] early = [.. player.Tracks];
            var known = early.Select(t => t.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string[] files = [.. settings.Files.Where(known.Add)];
            var tracks = Ready ? Read() : await Task.Run(Read);
            if (tracks.Count > 0) player.Insert(0, tracks, opening ? -1 : Math.Max(0, tracks.FindIndex(t => IsSame(t.FilePath, settings.CurrentFile))));
            _restored = true;
            if (early.Length > 0) PlaceEarly(early);
            if (!Ready) SaveSongs();
            Restored?.Invoke();

            // 저장된 정보가 없는 곡만 파일에서 읽는다. 읽지 못해도 이름만 넣어 두어 목록에서 말없이 사라지지 않게 한다
            List<Track> Read() => [.. files.Select(f => new Track(songs.GetValueOrDefault(f) ?? SongInfo.Read(f) ?? SongInfo.Unread(f)))];
        }
        finally
        {
            _restored = true;
            _turn.Release();
        }
    }

    /// <summary>고른 곡이 없으면 지난번에 듣던 곡을 고른다.</summary>
    public void ChooseLast()
    {
        if (player.Current is null && player.Tracks.Count > 0) player.Select(Math.Max(0, IndexOf(settings.CurrentFile)));
    }

    /// <summary>목록의 파일들이 그대로 있는지 뒤에서 확인한다. 바뀐 파일은 정보를 새로 읽고, 없는 파일은 표시해 두고 <see cref="MissingFound"/>로 알린다.</summary>
    public Task CheckAsync() => _checking = CheckFilesAsync();

    private async Task CheckFilesAsync()
    {
        using var work = BackgroundWork.Begin();
        player.Returned -= CheckAgain;
        player.Returned += CheckAgain;
        Track[] tracks = [.. player.Tracks];
        var (missing, changed) = await Task.Run(() =>
        {
            var gone = MissingFiles.Find(tracks);
            var renewed = tracks.Except(gone).Where(t => t.Info.IsStale).Select(t => (Track: t, Info: SongInfo.Read(t.FilePath)));
            return (gone.ToHashSet(), renewed.Where(r => r.Info is not null).ToList());
        });
        foreach (var track in tracks) track.IsMissing = missing.Contains(track);
        bool refresh = false, notify = false;
        foreach (var (track, info) in changed)
        {
            bool same = track.Info.IsSameFile(info!), read = track.Info.IsRead;     // 덜 읽었던 것을 채웠을 뿐이면 길이 말고는 화면에 보이는 것이 그대로다
            track.Renew(info!);
            if (same) continue;
            track.RenewThumbnail();
            if (track != player.Current) continue;
            refresh = true;
            notify = read && player.IsPlaying;
        }
        if (changed.Count > 0) SaveSongs();
        if (refresh) player.Refresh();
        if (notify) Renewed?.Invoke();

        // 그대로 두기로 했던 파일이 돌아왔으면, 다시 없어졌을 때 또 묻는다
        var kept = settings.KeptMissing.Where(f => missing.Any(t => IsSame(t.FilePath, f))).ToList();
        if (kept.Count < settings.KeptMissing.Count) settings.KeptMissing = kept;
        MissingFound?.Invoke([.. player.Tracks.Where(t => missing.Contains(t) && !kept.Exists(f => IsSame(t.FilePath, f)))]);
    }

    /// <summary>
    /// 지금 곡의 파일이 읽은 뒤로 바뀌었는지 뒤에서 보고, 바뀌었으면 새로 읽어 <see cref="Renewed"/>로 알린다. 곡을 재생할 때마다 부른다.
    /// 다른 프로그램이 파일을 쓰고 있으면 끝나기를 기다렸다가 읽는다. 그동안 앨범아트와 가사도 읽지 못했을 것이므로 바뀌지 않았어도 다시 읽게 한다.
    /// </summary>
    public async Task CheckCurrentAsync()
    {
        const int Tries = 30;       // 1초마다. 동기화 프로그램이 큰 파일을 올리는 동안은 기다려 준다
        if (player.Current is not { } track || track == _looking) return;
        _looking = track;
        try
        {
            bool waited = false;
            for (int i = 0; i < Tries; i++)
            {
                var (info, busy) = await Task.Run(() =>
                {
                    var read = waited || track.Info.IsStale ? SongInfo.Read(track.FilePath) : null;
                    return (read, read is null && SongInfo.IsBusy(track.FilePath));
                });
                if (track != player.Current) return;
                if (busy)
                {
                    waited = true;
                    await Task.Delay(1000);
                    if (track != player.Current) return;
                    continue;
                }
                if (info is null) return;
                bool changed = !track.Info.IsSameFile(info), read = track.Info.IsRead;
                if (!changed && !waited) return;        // 그사이 CheckAsync가 먼저 고쳤다
                track.Renew(info, waited);
                track.RenewThumbnail();
                if (changed && _restored) SaveSongs();
                player.Refresh();
                if (changed && read) Renewed?.Invoke();
                return;
            }
        }
        finally { if (_looking == track) _looking = null; }
    }

    // 없던 파일이 재생됐다. 뽑혀 있던 드라이브를 꽂은 것이면 다른 곡들도 돌아왔을 테니 모두 다시 본다
    private async void CheckAgain() => await CheckAsync();

    /// <summary>파일이 없는 이 곡들을 목록에 그대로 두고 다시 묻지 않는다.</summary>
    public void KeepMissing(List<Track> tracks) =>
        settings.KeptMissing = [.. settings.KeptMissing.Union(tracks.Select(t => t.FilePath), StringComparer.OrdinalIgnoreCase)];

    /// <summary>묻는 사이에 돌아온 파일이 있을 수 있으므로, 지우기 전에 아직도 없는 곡만 추린다.</summary>
    public static async Task<List<Track>> StillMissingAsync(List<Track> tracks)
    {
        var missing = await Task.Run(() => MissingFiles.Find(tracks));
        foreach (var track in tracks.Except(missing)) track.IsMissing = false;
        return missing;
    }

    // 먼저 연 곡이 지난 목록에도 있으면 제자리로 옮긴다. 없던 곡은 맨 끝에 남는다
    private void PlaceEarly(Track[] early)
    {
        var place = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in settings.Files) place.TryAdd(file, place.Count);
        player.Reorder(player.Tracks.OrderBy(t => place.GetValueOrDefault(t.FilePath, int.MaxValue)).ToList());
        RememberCurrent();
        // 불러오는 동안 미뤄 둔 저장. 지난 목록에 있던 곡을 연 것뿐이면 저장할 것이 없다
        if (early.Any(t => !place.ContainsKey(t.FilePath) || !player.Tracks.Contains(t))) Save();
    }

    /// <summary>목록에 넣고, 새로 들어간 곡 수와 이미 목록에 있어 건너뛴 곡 수를 돌려준다. 한 곡이면 설정에 따라 번호가 이어지는 곡도 넣는다.</summary>
    /// <param name="paths">음악 파일이나 폴더(하위 폴더 포함). 이미 목록에 있는 곡은 건너뛴다.</param>
    /// <param name="play">true면 첫 번째 곡을 바로 재생한다. 여러 곡이고 듣던 곡도 그 가운데 있으면 끊지 않고 이어서 재생한다.</param>
    /// <param name="inOrder">true면 목록이 정렬 기준대로 놓여 있을 때 새 곡도 순서에 맞는 자리에 넣는다. 순서를 직접 바꾼 목록이면 맨 끝에 넣는다.</param>
    /// <param name="before">inOrder가 false일 때, 이 곡 바로 앞에 넣는다. null이거나 그사이 목록에서 빠졌으면 맨 끝.</param>
    public async Task<(int Added, int Known)> AddAsync(IEnumerable<string> paths, bool play, bool inOrder, Track? before = null)
    {
        var wanted = paths.Order(NaturalOrder.Instance).ToList();
        var (added, known) = await AddWantedAsync(wanted, play, inOrder, before);
        if (wanted is not [var one]) return (added, known);
        var (more, moreKnown) = await AddNumberedAsync(one, inOrder);
        return (added + more, known + moreKnown);
    }

    private async Task<(int Added, int Known)> AddWantedAsync(List<string> wanted, bool play, bool inOrder, Track? before)
    {
        // 목록에 있는 한 곡을 연 것이면 읽을 것이 없으므로 바로 재생한다
        if (play && wanted is [var only] && IndexOf(only) is >= 0 and var there) { player.Play(there); return (0, 1); }
        using var work = BackgroundWork.Begin();
        await _turn.WaitAsync();
        try
        {
            var (files, tracks) = await ReadAsync(wanted);
            int known = files.Count(Paths().Contains);
            bool listening = files.Count > 1 && player.Current is { } now && files.Exists(f => IsSame(f, now.FilePath));
            // 첫 곡이 이미 목록에 있던 곡이면 그 자리에서 재생
            var first = IndexOf(files.FirstOrDefault()) is >= 0 and var old ? player.Tracks[old] : null;
            if (tracks.Count > 0)
            {
                // 앨범을 넣으면 실린 순서대로 들어가게 한다. 이미 있던 곡들의 순서는 그대로 둔다
                if (settings.SortBy == PlaylistOrder.ByAlbum) tracks = PlaylistOrder.Sort(tracks, settings.SortBy, settings.SortDirection);
                if (inOrder && IsInOrder) player.Merge(PlaylistOrder.Sort(player.Tracks.Concat(tracks), settings.SortBy, settings.SortDirection));
                else
                {
                    int at = before is null ? -1 : player.Tracks.IndexOf(before);
                    player.Insert(at < 0 ? player.Tracks.Count : at, tracks);
                }
                Save();
                if (_restored) SaveSongs();
            }
            if (!play) return (tracks.Count, known);
            // 첫 곡이 읽을 수 없는 파일이면 넣은 곡이나 이미 있던 곡 가운데 첫 곡
            first ??= tracks.FirstOrDefault() ?? files.Select(IndexOf).Where(i => i >= 0).Select(i => player.Tracks[i]).FirstOrDefault();
            if (listening) player.Resume();
            else if (first is not null) player.Play(player.Tracks.IndexOf(first));
            return (tracks.Count, known);
        }
        finally { _turn.Release(); }
    }

    // 설정을 켰으면, 방금 넣은 곡의 앞뒤에 번호가 이어지는 곡을 넣는다.
    // 많으면 읽는 데 오래 걸리므로 고른 곡을 먼저 넣고 재생한 다음에 하고, 읽는 동안 다른 곡을 넣거나 열 수 있게 차례를 비워 둔다
    private async Task<(int Added, int Known)> AddNumberedAsync(string file, bool inOrder)
    {
        if (!settings.AddNumbered || IndexOf(file) < 0) return (0, 0);      // 넣지 못한 곡이거나 폴더다
        using var work = BackgroundWork.Begin();
        var known = Paths();
        var (before, after) = await Task.Run(() =>
        {
            var (front, back) = NumberedFiles.Around(file);
            return (Read(front), Read(back));

            List<(string Path, SongInfo? Info)> Read(string[] files) => [.. files.Select(f => (f, known.Contains(f) ? null : SongInfo.ReadNew(f)))];
        });
        await _turn.WaitAsync();
        try
        {
            if (IndexOf(file) is not (>= 0 and var at)) return (0, 0);      // 그사이 목록에서 빠졌다
            known = Paths();
            List<Track> front = New(before), back = New(after);
            if (front.Count + back.Count > 0)
            {
                if (inOrder && IsInOrder) player.Merge(PlaylistOrder.Sort(player.Tracks.Concat(front).Concat(back), settings.SortBy, settings.SortDirection));
                else player.Surround(player.Tracks[at], front, back);
                Save();
                if (_restored) SaveSongs();
            }
            return (front.Count + back.Count, before.Concat(after).Count(f => known.Contains(f.Path)));

            List<Track> New(List<(string Path, SongInfo? Info)> files) => [.. files.Where(f => !known.Contains(f.Path)).Select(f => f.Info).OfType<SongInfo>().Select(s => new Track(s))];
        }
        finally { _turn.Release(); }
    }

    /// <summary>목록을 비우고 이 파일들로 새로 채운 다음 곡 수를 돌려준다. 재생할 수 있는 곡이 없으면 지금 목록을 그대로 두고 0.</summary>
    /// <param name="paths">음악 파일이나 폴더(하위 폴더 포함). 한 곡이면 설정에 따라 번호가 이어지는 곡도 넣는다.</param>
    /// <param name="play">true면 첫 번째 곡을 바로 재생한다. 여러 곡이고 듣던 곡도 그 가운데 있으면 끊지 않고 이어서 재생한다. false면 <see cref="Player.Replace"/>를 따른다.</param>
    /// <param name="change"><see cref="ReplaceAsync"/>와 같다.</param>
    public async Task<int> OpenAsync(IEnumerable<string> paths, bool play, Action<Action> change)
    {
        var wanted = paths.Order(NaturalOrder.Instance).ToList();
        int count = await OpenWantedAsync(wanted, play, change);
        return count > 0 && wanted is [var one] ? count + (await AddNumberedAsync(one, false)).Added : count;
    }

    private async Task<int> OpenWantedAsync(List<string> wanted, bool play, Action<Action> change)
    {
        using var work = BackgroundWork.Begin();
        await _turn.WaitAsync();
        try
        {
            var here = player.Tracks.ToDictionary(t => t.FilePath, StringComparer.OrdinalIgnoreCase);
            var read = await Task.Run(() => FindMusic(wanted).Select(f => (Here: here.GetValueOrDefault(f), Info: here.ContainsKey(f) ? null : SongInfo.ReadNew(f))).ToList());
            List<Track> tracks = [.. read.Select(r => r.Here ?? (r.Info is { } info ? new Track(info) : null)).OfType<Track>()];
            if (tracks.Count == 0) return 0;
            if (settings.SortBy == PlaylistOrder.ByAlbum) tracks = PlaylistOrder.Sort(tracks, settings.SortBy, settings.SortDirection);
            RememberSongs();
            _restored = true;       // 지난 목록은 이제 쓰지 않으므로, 아직 불러오지 않았으면 불러오지 않는다
            bool listening = tracks.Count > 1 && player.Current is { } now && tracks.Contains(now);
            change(() => player.Replace(tracks, play && !listening));
            if (play && listening) player.Resume();
            Save();
            SaveSongs();
            return tracks.Count;
        }
        finally { _turn.Release(); }
    }

    /// <summary>목록을 이 파일들로 통째로 바꾼다. 이미 있던 곡은 그대로 써서, 듣던 곡이 새 목록에도 있으면 끊기지 않는다.</summary>
    /// <param name="files">파일이 없어도 넣는다. 있는지는 이어서 <see cref="CheckAsync"/>로 확인한다.</param>
    /// <param name="change">준비가 끝나면 불린다. 받은 것을 실행하면 목록이 바뀐다.</param>
    public async Task ReplaceAsync(List<string> files, Action<Action> change)
    {
        using var work = BackgroundWork.Begin();
        await _turn.WaitAsync();
        try
        {
            RememberSongs();
            var here = player.Tracks.ToDictionary(t => t.FilePath, StringComparer.OrdinalIgnoreCase);
            List<Track> tracks = [.. files.Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(f => here.GetValueOrDefault(f) ?? new Track(songs.GetValueOrDefault(f) ?? SongInfo.Unread(f)))];
            var unread = tracks.Where(t => !here.ContainsKey(t.FilePath) && !songs.ContainsKey(t.FilePath)).ToList();
            await Task.Run(() =>
            {
                foreach (var track in unread.Except(MissingFiles.Find(unread)))
                    if (SongInfo.Read(track.FilePath) is { } info) track.Renew(info);
            });
            change(() => player.Replace(tracks));
            Save();
            SaveSongs();
        }
        finally { _turn.Release(); }
    }

    /// <summary>최근에 재생한 곡이 있는 폴더. 재생한 적이 없으면 지금 곡의 폴더. 폴더가 없어졌으면 null.</summary>
    public Task<string?> RecentFolderAsync()
    {
        string? file = settings.PlayedFile ?? player.Current?.FilePath;
        return Task.Run(() => Path.GetDirectoryName(file) is { } folder && Directory.Exists(folder) ? folder : null);
    }

    /// <summary>목록에서만 뺀다. 파일은 지우지 않는다.</summary>
    public void Remove(List<Track> tracks)
    {
        if (tracks.Count == 0) return;
        player.Remove(tracks);
        Save();
    }

    /// <summary>곡들을 gap 자리로 옮긴다. <see cref="Player.Move"/> 참고.</summary>
    public void Move(List<Track> tracks, int gap)
    {
        player.Move(tracks, gap);
        Save();
    }

    /// <summary>
    /// 정렬하기 전에 기다려야 할 일. 없으면 null.
    /// 앨범을 읽지 않던 버전에서 업데이트하고 처음 켰으면, 뒤에서 앨범 정보를 다 읽을 때까지 앨범 순서로 정렬할 수 없다.
    /// </summary>
    public Task? BeforeSort => settings.SortBy == PlaylistOrder.ByAlbum && !_checking.IsCompleted
        && player.Tracks.Any(t => t.Info.Number is null && !t.IsMissing) ? _checking : null;

    /// <summary>목록 전체를 설정에서 고른 순서로 정렬한다.</summary>
    public void Sort()
    {
        if (player.Tracks.Count == 0) return;       // 아직 불러오는 중이면 저장된 목록을 지우지 않는다
        player.Reorder(PlaylistOrder.Sort(player.Tracks, settings.SortBy, settings.SortDirection));
        Save();
    }

    /// <summary>다음 실행 때 같은 곡이 골라져 있게 지금 곡을 설정에 적는다.</summary>
    public void RememberCurrent()
    {
        if (!_restored) return;     // 아직 불러오는 중이면 지난번 기록을 지우지 않는다
        settings.CurrentFile = player.Current?.FilePath;
    }

    // 목록이 정렬 기준대로 놓여 있는지. 한 곡뿐이면 정렬한 목록인지 알 수 없으므로 아니라고 본다
    private bool IsInOrder => player.Tracks.Count > 1 && player.Tracks.SequenceEqual(PlaylistOrder.Sort(player.Tracks, settings.SortBy, settings.SortDirection));

    private int IndexOf(string? path)
    {
        for (int i = 0; i < player.Tracks.Count; i++)
            if (IsSame(player.Tracks[i].FilePath, path)) return i;
        return -1;
    }

    private static bool IsSame(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // 태그 읽기는 느릴 수 있어 화면을 막지 않게 뒤에서 한다. Files는 찾은 음악 파일 모두, Added는 그 가운데 목록에 없고 재생할 수 있는 곡이다
    private Task<(List<string> Files, List<Track> Added)> ReadAsync(IReadOnlyList<string> paths)
    {
        var known = Paths();
        return Task.Run(() =>
        {
            var files = FindMusic(paths);
            return (files, files.Where(p => !known.Contains(p)).Select(SongInfo.ReadNew).OfType<SongInfo>().Select(s => new Track(s)).ToList());
        });
    }

    private HashSet<string> Paths() => player.Tracks.Select(t => t.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

    // 폴더는 그 안의 음악 파일로 풀어 놓는다. 없는 파일은 뺀다
    private static List<string> FindMusic(IEnumerable<string> paths) => [.. paths
        .SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*", WholeFolder).Order(NaturalOrder.Instance) : File.Exists(p) ? new[] { p } : Enumerable.Empty<string>())
        .Where(Track.IsMusic).Distinct(StringComparer.OrdinalIgnoreCase)];

    private void RememberSongs()
    {
        foreach (var track in player.Tracks) songs[track.FilePath] = track.Info;
    }

    // 저장된 재생목록의 곡 정보도 함께 남겨, 불러올 때마다 음악 파일을 다시 읽지 않게 한다
    private void SaveSongs()
    {
        RememberSongs();
        var wanted = Paths();
        try { wanted.UnionWith(SavedPlaylists.Load().SelectMany(p => p.Files)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        SongCache.Save([.. songs.Values.Where(s => wanted.Contains(s.Path))]);
    }

    /// <summary>지금 재생목록을 순서대로 저장한다.</summary>
    public void Save()
    {
        if (!_restored) return;     // 아직 불러오는 중이면 지난 목록을 지우지 않는다. 다 불러온 다음 저장한다
        settings.Files = player.Tracks.Select(t => t.FilePath).ToList();
        settings.Save();
    }
}
