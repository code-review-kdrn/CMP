namespace MusicPlayer.Playback;

/// <summary>
/// 비트레이트가 바뀌는데 그 사실도 길이도 적혀 있지 않은 MP3. 보통은 첫머리에 Xing이나 VBRI 머리말이 있어 길이를 알 수 있지만,
/// 그것이 없으면 Windows도 TagLib도 첫 프레임의 비트레이트로 어림해 크게 틀린다. 그런 파일만 끝까지 센다.
/// </summary>
public sealed class Mp3File : CountedFile
{
    private const int Spots = 8;            // 비트레이트가 바뀌는지 살펴볼 곳의 수
    private const int DecoderDelay = 528;   // Windows의 디코더가 덜 내는 길이

    // 비트레이트(kbps). 앞은 MPEG-1, 뒤는 MPEG-2와 2.5
    private static readonly int[][] Bitrates =
        [[0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320], [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160]];
    private static readonly int[] SampleRates = [44100, 48000, 32000];

    /// <summary>세어야 하는 파일이면 끝까지 훑는다. 길이가 적혀 있거나 비트레이트가 한결같으면 조금만 읽고 null.</summary>
    public static Mp3File? Open(string path)
    {
        var file = new Mp3File(path);
        try
        {
            if (file.FindFirst() is >= 0 and var first && !file.HasLength(first) && file.IsVariable(first))
            {
                file.Count(first);
                file.Samples -= DecoderDelay;
                return file;
            }
            file.Dispose();
            return null;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>세어서 알아낸 소리의 길이. 세지 않아도 되는 파일이면 null.</summary>
    public static TimeSpan? Measure(string path)
    {
        using var file = Open(path);
        return file?.Duration;
    }

    // Windows의 디코더처럼, 동기화 프로그램 등이 쓰고 있는 파일도 연다
    private Mp3File(string path) : base(path, FileShare.ReadWrite | FileShare.Delete) { }

    // Kind는 머리말의 버전 두 비트와 샘플레이트 두 비트. 버전은 0이면 2.5, 2이면 2, 3이면 1
    public override int SampleRate => RateOf(Kind >> 2, Kind & 3);

    private static int RateOf(int version, int rate) => SampleRates[rate] >> version switch { 3 => 0, 2 => 1, _ => 2 };

    protected override bool ReadHeader(long at, out int kind, out int size, out int samples)
    {
        (kind, size, samples) = (0, 0, 0);
        var head = Peek(at, HeaderSize);
        // 표시 11비트 뒤로 버전, Layer III
        if (head.Length < HeaderSize || head[0] != 0xFF || (head[1] & 0xE6) != 0xE2) return false;
        int version = head[1] >> 3 & 3, rate = head[2] >> 2 & 3, bitrate = head[2] >> 4;
        if (version == 1 || rate == 3 || bitrate is 0 or 15) return false;
        kind = version << 2 | rate;
        samples = version == 3 ? 1152 : 576;
        size = samples / 8 * 1000 * Bitrates[version == 3 ? 0 : 1][bitrate] / RateOf(version, rate) + (head[2] >> 1 & 1);
        return true;
    }

    // 첫 프레임이 소리 대신 길이를 담고 있는지. Info는 비트레이트가 한결같다는 뜻이다
    private bool HasLength(long first)
    {
        ReadHeader(first, out _, out int size, out _);
        var frame = Peek(first, size);
        frame = frame[..Math.Min(Math.Min(size, 64), frame.Length)];
        return frame.IndexOf("Xing"u8) >= 0 || frame.IndexOf("Info"u8) >= 0 || frame.IndexOf("VBRI"u8) >= 0;
    }

    // 파일 곳곳에서 몇 프레임씩 비트레이트를 견주어 본다. 여기서 드러나지 않을 만큼 드물게 바뀌면 어림해도 크게 틀리지 않는다
    private bool IsVariable(long first)
    {
        int bitrate = Peek(first, HeaderSize)[2] >> 4;
        for (int i = 0; i < Spots; i++)
        {
            long at = first + (FileSize - first) / Spots * i;
            if (i > 0) at = Find(at, Math.Min(FileSize, at + ReadSize), 3);
            for (int n = 0; at >= 0 && n < 4 && ReadHeader(at, out int kind, out int size, out _) && kind == Kind; n++, at += size)
                if (Peek(at, HeaderSize)[2] >> 4 != bitrate) return true;
        }
        return false;
    }
}
