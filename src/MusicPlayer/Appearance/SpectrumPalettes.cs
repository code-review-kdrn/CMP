using MusicPlayer.Localization;

using Color = Windows.UI.Color;

namespace MusicPlayer.Appearance;

/// <summary>
/// 색은 왼쪽(낮은 음)에서 오른쪽(높은 음) 순서.
/// Id는 설정 파일에 저장되므로 바꾸거나 다시 쓰지 않는다. 화면에는 목록 순서대로 나온다.
/// </summary>
public sealed record SpectrumPalette(int Id, Func<string> Name, Color[] Colors);

/// <summary>스펙트럼 그라데이션 기본 색상 세트.</summary>
public static class SpectrumPalettes
{
    /// <summary>목록의 색 대신 앨범아트에서 고른 색을 쓰는 선택의 Id.</summary>
    public const int Art = 7;

    public static readonly SpectrumPalette[] All =
    [
        new(0, () => Strings.BlueSunset, Hex(0x7AA0FF, 0x8CAFFF, 0xA4C0FF, 0xF0F5FF, 0xFF9E86, 0xD6AAEB)),
        new(1, () => Strings.Aurora, Hex(0x3BE8B0, 0x5AD1FF, 0x8C8CFF, 0xD58CFF)),
        new(2, () => Strings.Ocean, Hex(0x3B82FF, 0x35B6FF, 0x5FE8F0, 0xD8FFFA)),
        new(3, () => Strings.Flame, Hex(0xFF5A5A, 0xFF8A3D, 0xFFC94D, 0xFFF3B0)),
        new(4, () => Strings.CherryBlossom, Hex(0xFF7EB6, 0xFFB3D1, 0xFFF0F5, 0xC9A8FF)),
        new(5, () => Strings.Rainbow, Hex(0xFF6B6B, 0xFFB84D, 0xF9F871, 0x5FE3A1, 0x5AA9FF, 0xB98CFF)),
        new(6, () => Strings.WhiteLight, Hex(0xDCE6FF, 0xFFFFFF, 0xDCE6FF)),
    ];

    /// <summary>없는 Id면 첫 번째 색.</summary>
    public static Color[] Get(int id) => (All.FirstOrDefault(p => p.Id == id) ?? All[0]).Colors;

    private static Color[] Hex(params int[] rgb) =>
        rgb.Select(c => Color.FromArgb(255, (byte)(c >> 16), (byte)(c >> 8), (byte)c)).ToArray();
}
