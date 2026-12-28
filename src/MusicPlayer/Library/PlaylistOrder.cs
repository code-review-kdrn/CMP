namespace MusicPlayer.Library;

/// <summary>재생목록을 정렬하는 순서. Id는 설정 파일에 저장되므로 바꾸거나 다시 쓰지 않는다.</summary>
public static class PlaylistOrder
{
    // 기준
    public const int ByArtist = 0, ByTitle = 1, ByAlbum = 2, ByFileName = 3;
    // 방향
    public const int Ascending = 0, Descending = 1;

    /// <summary>
    /// 정렬한 새 목록을 돌려준다. 가수명이 없는 곡은 방향과 상관없이 맨 뒤에 모은다. 같은 가수의 곡은 늘 곡명 오름차순이고, 그래도 같으면 있던 순서를 지킨다.
    /// 파일명 기준은 폴더와 상관없이 탐색기의 이름순으로 놓고, 이름이 같으면 폴더 순서로 놓는다.
    /// 앨범 기준은 가수마다 앨범을 이름 오름차순으로 모으고, 앨범 안은 늘 실린 순서로 놓는다.
    /// </summary>
    public static List<Track> Sort(IEnumerable<Track> tracks, int by, int direction)
    {
        bool down = direction == Descending;
        return by switch
        {
            ByTitle => [.. Order(tracks, t => t.Title, down).ThenBy(t => t.TaggedArtist, NaturalOrder.Instance)],
            ByAlbum => InAlbums(tracks, down),
            ByFileName => [.. Order(tracks, t => Path.GetFileName(t.FilePath), down).ThenBy(Folder, NaturalOrder.Instance)],
            _ => [.. Order(tracks.Where(t => t.TaggedArtist is not null), t => t.TaggedArtist, down).ThenBy(t => t.Title, NaturalOrder.Instance),
                  .. tracks.Where(t => t.TaggedArtist is null).OrderBy(t => t.Title, NaturalOrder.Instance)],
        };
    }

    // 앨범이 없는 곡은 그 가수의 앨범들 뒤에, 여러 가수의 곡을 모은 앨범과 가수를 모르는 곡은 맨 뒤에 놓는다
    private static List<Track> InAlbums(IEnumerable<Track> tracks, bool down)
    {
        var artists = tracks.Select(t => t.TaggedArtist).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<(string? Artist, string? Album, IEnumerable<Track> Songs)> all =
        [
            .. tracks.Where(t => t.Info.Album is not null).GroupBy(t => t.Info.Album!, StringComparer.OrdinalIgnoreCase)
                .SelectMany(SameName).Select(a => (ArtistOf(a, artists), a[0].Info.Album, InAlbum(a))),
            .. tracks.Where(t => t.Info.Album is null).GroupBy(t => t.TaggedArtist, StringComparer.OrdinalIgnoreCase)
                .Select(g => (g.Key, (string?)null, (IEnumerable<Track>)g.OrderBy(t => t.Title, NaturalOrder.Instance))),
        ];
        return [.. new[] { Order(all.Where(a => a.Artist is not null), a => a.Artist, down), all.Where(a => a.Artist is null).OrderBy(a => a.Album is null) }
            .SelectMany(part => part.ThenBy(a => a.Album is null).ThenBy(a => a.Album, NaturalOrder.Instance))
            .SelectMany(a => a.Songs)];
    }

    // 누구의 앨범인지. 여러 가수의 곡을 모은 앨범이면 null.
    // 앨범 아티스트는 곡의 가수와 다르게 적혀 있곤 하므로(IU, 아이유), 목록에 있는 가수일 때만 먼저 쓰고 아니면 곡이 절반을 넘는 가수로 본다
    private static string? ArtistOf(List<Track> album, HashSet<string> artists)
    {
        var written = Count(t => t.Info.AlbumArtist).Where(g => !IsVarious(g.Key)).Select(g => g.Key).ToList();
        return written.Find(artists.Contains)
            ?? Count(t => t.TaggedArtist).FirstOrDefault(g => g.Count() * 2 > album.Count && !IsVarious(g.Key))?.Key
            ?? written.FirstOrDefault();

        IEnumerable<IGrouping<string, Track>> Count(Func<Track, string?> name) => album.Where(t => name(t) is not null)
            .GroupBy(t => name(t)!, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, NaturalOrder.Instance);
    }

    // 이름이 같은 곡들을 앨범마다 나눈다. 앨범 아티스트는 한 앨범에서도 일부 곡에만 있거나 다르게 적혀 있곤 하므로, 앨범 아티스트나 곡의 가수가
    // 하나라도 이어지면 같은 앨범으로 본다. 앨범 아티스트를 알 수 없는 나머지는 여러 가수의 곡을 모은 앨범일 수 있어 폴더가 같으면 묶는다
    private static IEnumerable<List<Track>> SameName(IEnumerable<Track> tracks)
    {
        Track[] all = [.. tracks];
        int[] places = [.. Enumerable.Range(0, all.Length)], links = [.. places];
        Link(places, t => t.Info.AlbumArtist);
        Link(places, t => t.TaggedArtist);
        var known = places.Where(i => all[i].Info.AlbumArtist is { } artist && !IsVarious(artist)).Select(First).ToHashSet();
        Link([.. places.Where(i => !known.Contains(First(i)))], Folder);
        return places.GroupBy(First, i => all[i]).Select(g => g.ToList());

        void Link(int[] some, Func<Track, string?> key)
        {
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (int i in some)
                if (key(all[i]) is { } same && !seen.TryAdd(same, i)) links[First(i)] = First(seen[same]);
        }

        // 이어진 곡들을 대표하는 곡
        int First(int i)
        {
            while (links[i] != i) i = links[i] = links[links[i]];
            return i;
        }
    }

    // 한 앨범을 실린 순서로 놓는다. 디스크 번호가 없으면 첫 번째 디스크로 보고, 곡 번호가 없는 곡은 번호가 있는 곡들 뒤에 파일 이름 순서로 놓는다.
    // 다른 폴더에 같은 번호가 또 있으면 디스크 번호를 적지 않은 여러 장짜리이거나 같은 앨범을 두 벌 넣은 것이므로, 섞이지 않게 폴더부터 나눈다
    private static IEnumerable<Track> InAlbum(List<Track> album)
    {
        bool apart = album.Where(t => t.Info.Number > 0).GroupBy(t => (Disc(t), t.Info.Number)).Any(g => g.Select(Folder).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any());
        return album.OrderBy(t => apart ? Folder(t) : null, NaturalOrder.Instance)
            .ThenBy(Disc)
            .ThenBy(t => t.Info.Number is > 0 and var number ? number : uint.MaxValue)
            .ThenBy(t => Path.GetFileName(t.FilePath), NaturalOrder.Instance);

        static uint Disc(Track track) => Math.Max(1, track.Info.Disc);
    }

    private static string? Folder(Track track) => Path.GetDirectoryName(track.FilePath);
    private static bool IsVarious(string artist) => artist.ToUpperInvariant() is "VARIOUS ARTISTS" or "VARIOUS" or "V.A." or "VA";

    private static IOrderedEnumerable<T> Order<T>(IEnumerable<T> items, Func<T, string?> key, bool down) =>
        down ? items.OrderByDescending(key, NaturalOrder.Instance) : items.OrderBy(key, NaturalOrder.Instance);
}
