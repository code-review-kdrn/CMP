namespace MusicPlayer.Playback;

/// <summary>채널 하나의 실제 크기. 1이 디지털 소리가 가질 수 있는 가장 큰 값(0dB)이다.</summary>
/// <param name="Average">짧은 구간의 평균 크기(RMS)</param>
/// <param name="Peak">지난번에 읽은 뒤로 가장 컸던 샘플</param>
public readonly record struct SoundLevel(double Average, double Peak)
{
    /// <summary>크기를 dB로. 0이 가장 크고, 소리가 없으면 음의 무한대다.</summary>
    public static double Db(double size) => 20 * Math.Log10(size);
}

/// <summary>지금 들리는 소리. 시각화가 매 프레임 읽어 간다. 모두 음량을 적용하기 전의 소리이고, 재생 중이 아니면 false나 null을 돌려준다.</summary>
public interface ISoundSource
{
    /// <summary>스펙트럼을 막대 높이(0~1)로 채운다.</summary>
    bool ReadSpectrum(float[] bars);

    /// <summary>들리는 순간 앞뒤의 파형을 채운다. 샘플레이트가 높으면 몇 개씩 묶어 초당 48,000개쯤으로 맞춘다.</summary>
    bool ReadWave(float[] left, float[] right);

    /// <summary>왼쪽과 오른쪽 채널의 실제 크기.</summary>
    (SoundLevel Left, SoundLevel Right)? ReadMeter();
}
