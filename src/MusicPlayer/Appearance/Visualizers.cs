using MusicPlayer.Controls;
using MusicPlayer.Localization;

namespace MusicPlayer.Appearance;

/// <summary>Id는 설정 파일에 저장되므로 바꾸거나 다시 쓰지 않는다. 화면에는 목록 순서대로 나온다.</summary>
/// <param name="Painter">그리는 것을 만든다. null이면 <see cref="SpectrumView"/>가 그린다.</param>
public sealed record Visualizer(int Id, Func<string> Name, Func<LightPainter>? Painter);

/// <summary>곡 이름과 재생 막대 사이에서 소리에 맞춰 움직이는 그림의 종류.</summary>
public static class Visualizers
{
    public const int Spectrum = 0;

    public static readonly Visualizer[] All =
    [
        new(Spectrum, () => Strings.Spectrum, null),
        new(1, () => Strings.Oscilloscope, () => new ScopePainter()),
        new(2, () => Strings.AnalogMeter, () => new NeedlePainter()),
        new(3, () => Strings.Terrain, () => new TerrainPainter()),
        new(4, () => Strings.Galaxy, () => new GalaxyPainter()),
        new(5, () => Strings.Aurora, () => new AuroraPainter()),
    ];

    /// <summary>없는 Id면 스펙트럼.</summary>
    public static Visualizer Get(int id) => All.FirstOrDefault(v => v.Id == id) ?? All[0];

    /// <summary>목록에서 그 시각화보다 step만큼 뒤에 있는 것. 끝을 지나면 반대쪽 끝으로 이어진다.</summary>
    public static Visualizer Beside(int id, int step) => All[((Array.IndexOf(All, Get(id)) + step) % All.Length + All.Length) % All.Length];
}
