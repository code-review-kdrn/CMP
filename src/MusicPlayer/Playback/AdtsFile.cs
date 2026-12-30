namespace MusicPlayer.Playback;

/// <summary>ADTS 형식(.aac) 파일. 길이가 적혀 있지 않아 늘 끝까지 센다.</summary>
public sealed class AdtsFile : CountedFile
{
    private const int FrameSamples = 1024;
    private static readonly int[] SampleRates = [96000, 88200, 64000, 48000, 44100, 32000, 24000, 22050, 16000, 12000, 11025, 8000, 7350];

    /// <summary>파일을 끝까지 훑는다. ADTS 형식이 아니면 null.</summary>
    public static AdtsFile? Open(string path)
    {
        var file = new AdtsFile(path);
        try
        {
            file.Count(file.FindFirst());
            if (file.Samples > 0) return file;
            file.Dispose();
            return null;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>소리의 길이. ADTS 형식이 아니면 null.</summary>
    public static TimeSpan? Measure(string path)
    {
        using var file = Open(path);
        return file?.Duration;
    }

    private AdtsFile(string path) : base(path) { }

    /// <summary>머리말에 적힌 샘플레이트. HE-AAC는 이보다 높게 풀릴 수 있다.</summary>
    public override int SampleRate => SampleRates[Kind];

    protected override bool ReadHeader(long at, out int kind, out int size, out int samples)
    {
        (kind, size, samples) = (0, 0, 0);
        var head = Peek(at, HeaderSize);
        if (head.Length < HeaderSize || head[0] != 0xFF || (head[1] & 0xF6) != 0xF0) return false;
        kind = head[2] >> 2 & 15;
        size = (head[3] & 3) << 11 | head[4] << 3 | head[5] >> 5;
        samples = ((head[6] & 3) + 1) * FrameSamples;
        return kind < SampleRates.Length && size > HeaderSize;
    }
}
