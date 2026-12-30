using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>ADTS 형식(.aac)의 소리. Windows에 파일을 그대로 맡기면 길이도 틀리고, 앞에 태그가 붙은 파일은 열지 못한다.</summary>
public sealed class AdtsStream : FrameStream
{
    public static bool IsAac(string path) => Path.GetExtension(path).Equals(".aac", StringComparison.OrdinalIgnoreCase);

    /// <summary>파일을 연다. 확장자만 .aac이고 ADTS 형식이 아니면 null.</summary>
    public static AdtsStream? Open(string path)
    {
        if (AdtsFile.Open(path) is not { } file) return null;
        try
        {
            // 머리말만으로는 HE-AAC인지 알 수 없어 디코더가 샘플레이트와 채널을 넉넉히 잡아 둔다. 조금 풀어 봐야 진짜 형식이 나온다
            using var sound = Decode(file, file.Before(0).At);
            _ = sound.Read(new byte[1 << 12], 0, 1 << 12);
            return new(file, sound.WaveFormat);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private AdtsStream(AdtsFile file, WaveFormat format) : base(file, null) => WaveFormat = format;

    public override WaveFormat WaveFormat { get; }

    // 프레임은 앞 프레임과 겹쳐야 온전한 소리가 되고, HE-AAC의 높은 소리는 0.5~1초마다 한 번 나오는 설정을 읽어야 살아난다
    protected override int Lead => 32 * 1024;
}
