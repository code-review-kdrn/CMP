using MusicPlayer.Playback;
using MusicPlayer.Settings;

namespace MusicPlayer.Library;

/// <summary>재생목록을 편집하고, 다음 실행을 위해 목록을 기억한다.</summary>
public sealed class MusicLibrary(Player player, AppSettings settings)
{
    private static readonly EnumerationOptions WholeFolder = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };
    private readonly SemaphoreSlim _turn = new(1, 1);       // 지난 목록을 불러오는 중에 끌어다 놓아도 차례대로 처리한다
    private bool _restored;

    /// <summary>지난번 재생목록과 듣던 곡을 불러온다. 재생을 시작하지는 않는다. 지금 없는 파일(빠진 외장 디스크 등)이 있어도 저장된 목록은 건드리지 않는다.</summary>
    public async Task RestoreAsync()
    {
        using var work = BackgroundWork.Begin();
        await _turn.WaitAsync();
        try
        {
            var tracks = await ReadAsync(settings.Files);
            if (tracks.Count == 0) return;
            player.Insert(player.Tracks.Count, tracks);
            int at = IndexOf(settings.CurrentFile);
            if (at < 0) return;
            player.Select(at);
        }
        finally
        {
            _restored = true;
            _turn.Release();
        }
    }

    /// <summary>목록에 넣고, 새로 들어간 곡 수를 돌려준다.</summary>
    /// <param name="paths">음악 파일이나 폴더(하위 폴더 포함). 이미 목록에 있는 곡은 건너뛴다.</param>
    /// <param name="play">true면 첫 번째 곡을 바로 재생한다.</param>
    /// <param name="before">이 곡 바로 앞에 넣는다. null이거나 그사이 목록에서 빠졌으면 맨 끝.</param>
    public async Task<int> AddAsync(IEnumerable<string> paths, bool play, Track? before = null)
    {
        using var work = BackgroundWork.Begin();
        var wanted = paths.Order(NaturalOrder.Instance).ToList();
        await _turn.WaitAsync();
        try
        {
            var tracks = await ReadAsync(wanted);
            int at = -1;
            if (tracks.Count > 0)
            {
                at = before is null ? -1 : player.Tracks.IndexOf(before);
                if (at < 0) at = player.Tracks.Count;
                player.Insert(at, tracks);
                Save();
            }
            if (play && wanted.Count > 0)
            {
                // 첫 곡이 이미 목록에 있던 곡이면 그 자리에서 재생
                if (IndexOf(wanted[0]) is >= 0 and var known) at = known;
                if (at >= 0) player.Play(at);
            }
            return tracks.Count;
        }
        finally { _turn.Release(); }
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

    private int IndexOf(string? path)
    {
        for (int i = 0; i < player.Tracks.Count; i++)
            if (string.Equals(player.Tracks[i].FilePath, path, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    // 태그 읽기는 느릴 수 있어 화면을 막지 않게 뒤에서 한다
    private Task<List<Track>> ReadAsync(IReadOnlyList<string> paths)
    {
        var known = player.Tracks.Select(t => t.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Task.Run(() => paths
            .SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*", WholeFolder).Order(NaturalOrder.Instance) : File.Exists(p) ? new[] { p } : Enumerable.Empty<string>())
            .Where(p => Track.IsMusic(p) && known.Add(p))
            .Select(Track.FromFile).OfType<Track>().ToList());
    }

    /// <summary>지금 재생목록을 순서대로 저장한다.</summary>
    public void Save()
    {
        settings.Files = player.Tracks.Select(t => t.FilePath).ToList();
        settings.Save();
    }
}
