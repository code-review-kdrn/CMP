namespace MusicPlayer.Library;

/// <summary>재생목록을 정렬하는 순서. Id는 설정 파일에 저장되므로 바꾸거나 다시 쓰지 않는다.</summary>
public static class PlaylistOrder
{
    // 기준
    public const int ByArtist = 0, ByTitle = 1;
    // 방향
    public const int Ascending = 0, Descending = 1;

    /// <summary>정렬한 새 목록을 돌려준다. 가수명이 없는 곡은 방향과 상관없이 맨 뒤에 모은다. 같은 가수의 곡은 늘 곡명 오름차순이고, 그래도 같으면 있던 순서를 지킨다.</summary>
    public static List<Track> Sort(IEnumerable<Track> tracks, int by, int direction)
    {
        bool down = direction == Descending;
        return by == ByTitle
            ? [.. Order(tracks, t => t.Title, down).ThenBy(t => t.TaggedArtist, NaturalOrder.Instance)]
            : [.. Order(tracks.Where(t => t.TaggedArtist is not null), t => t.TaggedArtist, down).ThenBy(t => t.Title, NaturalOrder.Instance),
               .. tracks.Where(t => t.TaggedArtist is null).OrderBy(t => t.Title, NaturalOrder.Instance)];
    }

    private static IOrderedEnumerable<Track> Order(IEnumerable<Track> tracks, Func<Track, string?> key, bool down) =>
        down ? tracks.OrderByDescending(key, NaturalOrder.Instance) : tracks.OrderBy(key, NaturalOrder.Instance);
}
