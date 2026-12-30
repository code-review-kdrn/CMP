using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>길이가 적혀 있지 않은 가변 비트레이트 MP3의 소리 (<see cref="Mp3File"/>).</summary>
public sealed class Mp3Stream : FrameStream
{
    public static bool IsMp3(string path) => Path.GetExtension(path).Equals(".mp3", StringComparison.OrdinalIgnoreCase);

    /// <summary>파일을 연다. Windows에 그대로 맡겨도 되는 MP3이거나 MP3가 아니면 null.</summary>
    public static Mp3Stream? Open(string path)
    {
        if (Mp3File.Open(path) is not { } file) return null;
        try { return new(file, new MediaFoundationReader(path, new() { RequestFloatOutput = true })); }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private Mp3Stream(Mp3File file, WaveStream sound) : base(file, sound) => WaveFormat = sound.WaveFormat;

    public override WaveFormat WaveFormat { get; }

    // 프레임의 소리 일부는 앞 프레임들에 남는 자리에 담겨 있다. 비트레이트가 낮으면 수십 프레임 앞까지 거슬러 간다
    protected override int Lead => 32 * 1152;
}
