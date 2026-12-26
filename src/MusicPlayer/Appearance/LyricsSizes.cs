using MusicPlayer.Localization;

namespace MusicPlayer.Appearance;

/// <summary>Id는 설정 파일에 저장되므로 바꾸거나 다시 쓰지 않는다. 화면에는 목록 순서대로 나온다.</summary>
public sealed record LyricsSize(int Id, Func<string> Name, double Font, double Line);

/// <summary>가사 글자 크기 목록.</summary>
public static class LyricsSizes
{
    public const int Normal = 1;

    public static readonly LyricsSize[] All =
    [
        new(0, () => Strings.Small, 13, 23),
        new(Normal, () => Strings.Medium, 15, 27),
        new(2, () => Strings.Large, 18, 32),
    ];

    /// <summary>없는 Id면 보통 크기.</summary>
    public static LyricsSize Get(int id) => All.FirstOrDefault(s => s.Id == id) ?? All.First(s => s.Id == Normal);
}
