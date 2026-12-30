using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>FLAC의 소리. 옮기기 전까지는 Windows에 파일을 그대로 맡겨 푼다.</summary>
public sealed class FlacStream : FrameStream
{
    private readonly long _length;      // 파일에 적힌 길이(바이트). 적혀 있지 않으면 0

    public static bool IsFlac(string path) => Path.GetExtension(path).Equals(".flac", StringComparison.OrdinalIgnoreCase);

    /// <summary>파일을 연다. 확장자만 .flac이고 FLAC 형식이 아니면 null.</summary>
    public static FlacStream? Open(string path)
    {
        if (FlacFile.Open(path) is not { } file) return null;
        try { return new(file, new MediaFoundationReader(path, new() { RequestFloatOutput = true })); }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private FlacStream(FlacFile file, WaveStream sound) : base(file, sound)
    {
        (WaveFormat, _length) = (sound.WaveFormat, sound.Length);
        if (_length == 0) file.Count();
    }

    public override WaveFormat WaveFormat { get; }
    public override bool IsCounted => _length == 0;
    public override long Length => _length > 0 ? _length : base.Length;
    public override TimeSpan TotalTime => _length > 0 ? TimeSpan.FromSeconds((double)_length / WaveFormat.AverageBytesPerSecond) : base.TotalTime;
}
