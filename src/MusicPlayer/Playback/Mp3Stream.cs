using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>가변 비트레이트 MP3의 소리 (<see cref="Mp3File"/>).</summary>
public sealed class Mp3Stream : FrameStream
{
    private readonly Mp3File _file;
    private readonly long _length;      // 파일에 적힌 길이(바이트)
    // 옮길 때 자리를 다 세기를 기다려 줄 시간(ms). 그동안 화면도 멈추므로 짧게, 한 번만 기다린다
    private int _patience = 300;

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

    private Mp3Stream(Mp3File file, WaveStream sound) : base(file, sound) => (_file, WaveFormat, _length) = (file, sound.WaveFormat, sound.Length);

    public override WaveFormat WaveFormat { get; }
    public override bool IsCounted => _file.IsCounted;
    public override long Length => IsCounted ? base.Length : _length;
    public override TimeSpan TotalTime => IsCounted ? base.TotalTime : TimeSpan.FromSeconds((double)_length / WaveFormat.AverageBytesPerSecond);

    // 재생할 때만 센다. 길이만 알아보려고 열었을 때는 파일을 다 읽지 않는다
    public override int Read(byte[] buffer, int offset, int count)
    {
        _ = _file.CountPlaces();
        return base.Read(buffer, offset, count);
    }

    // 느린 디스크에서 큰 파일을 막 열었으면 아직 다 세지 못했을 수 있다. 그때만 Windows가 어림한 자리로 옮긴다
    protected override WaveStream OpenAt(long frame)
    {
        var counting = _file.CountPlaces();
        if (counting.Wait(_patience) && counting.Result) return base.OpenAt(frame);
        _patience = 0;
        var sound = Decode(_file, 0);
        sound.Position = frame * WaveFormat.BlockAlign;
        return sound;
    }

    // 프레임의 소리 일부는 앞 프레임들에 남는 자리에 담겨 있다. 비트레이트가 낮으면 수십 프레임 앞까지 거슬러 간다
    protected override int Lead => 32 * 1152;
}
