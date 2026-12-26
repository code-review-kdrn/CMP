using MusicPlayer.Localization;

using Color = Windows.UI.Color;

namespace MusicPlayer.Appearance;

/// <summary>Id는 설정 파일에 저장되므로 바꾸거나 다시 쓰지 않는다. 화면에는 목록 순서대로 나온다.</summary>
public sealed record GlassTone(int Id, Func<string> Name, Color Color);

/// <summary>유리 색 목록.</summary>
public static class GlassTones
{
    /// <summary>목록의 색 대신 앨범아트에서 고른 색을 쓰는 선택의 Id.</summary>
    public const int Art = 4;

    public static readonly GlassTone[] All =
    [
        new(0, () => Strings.BlueGray, Color.FromArgb(255, 62, 82, 112)),
        new(1, () => Strings.Sunset, Color.FromArgb(255, 128, 74, 78)),
        new(2, () => Strings.Forest, Color.FromArgb(255, 44, 88, 74)),
        new(3, () => Strings.Ink, Color.FromArgb(255, 18, 20, 26)),
    ];

    /// <summary>없는 Id면 첫 번째 색.</summary>
    public static Color Get(int id) => (All.FirstOrDefault(t => t.Id == id) ?? All[0]).Color;
}
