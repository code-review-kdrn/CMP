using MusicPlayer.Library;
using MusicPlayer.Playback;
using MusicPlayer.Settings;
using Color = Windows.UI.Color;

namespace MusicPlayer.Appearance;

/// <summary>유리를 그리는 데 필요한 값. 비율은 모두 0~1.</summary>
/// <param name="Solid">1이면 뒤가 전혀 비치지 않는다.</param>
public readonly record struct GlassLook(Color Tone, double Tint, double Solid, double Dim, double Rim, bool Blur);

/// <param name="Neon">네온사인처럼 막대 끝이나 선의 밝은 곳은 희게, 둘레의 빛은 진하게 그린다.</param>
/// <param name="Full">둘레에 빛이 번지고 바닥에 비치며, 화면 주사율에 맞춰 움직인다. false면 빛 없이 조금 뜸하게 움직여 부하를 줄인다.</param>
public sealed record SpectrumLook(Color[] Colors, bool Neon, bool Full = true);

/// <summary>설정과 지금 곡의 앨범아트로 화면 색을 정한다. 화면은 Changed를 받아 다시 칠하기만 하면 된다.</summary>
public sealed class Theme
{
    private readonly AppSettings _settings;
    private readonly Player _player;
    private ArtColors? _artColors;

    public Theme(AppSettings settings, Player player)
    {
        _settings = settings;
        _player = player;
        settings.PropertyChanged += (_, e) =>
        {
            Changed?.Invoke();
            if (e.PropertyName is nameof(AppSettings.Tone) or nameof(AppSettings.SpectrumTone)) UpdateArtColors();
        };
        player.TrackChanged += UpdateArtColors;
        UpdateArtColors();
    }

    public event Action? Changed;

    public GlassLook Glass
    {
        get
        {
            var art = _settings.Tone == GlassTones.Art ? _artColors : null;
            double tint = _settings.TintStrength / 100;
            if (art is not null) tint = 0.6 + 0.4 * tint;       // 앨범 색이 분명히 드러나도록 최소 농도를 둔다
            return new(
                Tone: art?.Glass ?? GlassTones.Get(_settings.Tone),
                Tint: tint,
                Solid: 1 - _settings.Transparency / 100,
                Dim: _settings.Dim / 100 * 0.9,
                Rim: _settings.Rim / 100,
                Blur: _settings.Blur);
        }
    }

    /// <summary>유리 위에 얹는 표시의 색. 유리와 같은 색조로, 유리보다 훨씬 밝다.</summary>
    public Color Accent
    {
        get
        {
            var tone = Glass.Tone;
            double max = Math.Max(1d, Math.Max(tone.R, Math.Max(tone.G, tone.B)));
            byte Bright(byte x) => (byte)(255 * (0.65 * x / max + 0.35));
            return Color.FromArgb(255, Bright(tone.R), Bright(tone.G), Bright(tone.B));
        }
    }

    /// <summary>설정에서 고른 시각화</summary>
    public Visualizer Visualizer => Visualizers.Get(_settings.Visualizer);

    public SpectrumLook Spectrum => _settings.SpectrumTone == SpectrumPalettes.Art && _artColors is { } art
        ? new(art.Spectrum, true, _settings.SpectrumMaxQuality)
        : new(SpectrumPalettes.Get(_settings.SpectrumTone), false, _settings.SpectrumMaxQuality);

    private async void UpdateArtColors()
    {
        if (_settings.Tone != GlassTones.Art && _settings.SpectrumTone != SpectrumPalettes.Art) return;
        Track? track = _player.Current;
        int? version = track?.Version;
        var colors = track is null ? null : await track.GetArtColorsAsync();
        if (track != _player.Current || track?.Version != version) return;       // 기다리는 사이 곡이 바뀌었거나 파일을 다시 읽음
        _artColors = colors;
        Changed?.Invoke();
    }
}
