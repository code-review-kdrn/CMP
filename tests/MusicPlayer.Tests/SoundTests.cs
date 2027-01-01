using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Library;
using MusicPlayer.Playback;
using NAudio.Wave;

namespace MusicPlayer.Tests;

/// <summary>높이를 아는 소리를 풀어 보고 자리와 채널을 확인한다. 음원은 tests/audio/make.ps1이 만든다.</summary>
[TestClass]
public class SoundTests
{
    private static readonly int[] Tones = [300, 500, 700, 80, 1100, 1300, 1500, 1700];     // 채널마다의 높이. make.ps1과 같아야 한다

    // ------------------------------------------------------------ 재는 방법

    private static float[] Take(WaveStream sound, double seconds)
    {
        byte[] data = new byte[(int)(sound.WaveFormat.SampleRate * seconds) * sound.WaveFormat.BlockAlign];
        int filled = 0;
        while (filled < data.Length && sound.Read(data, filled, data.Length - filled) is > 0 and var read) filled += read;
        return MemoryMarshal.Cast<byte, float>(data.AsSpan(0, filled)).ToArray();
    }

    /// <summary>옮긴 자리에서 실제로 몇 초 어긋난 소리가 나는지. 순간 높이가 300 + slope·t인 소리와 견준다.</summary>
    private static double Offset(WaveStream sound, double at, double slope)
    {
        const double Skip = 0.3, Length = 0.3;      // 옮긴 직후의 아주 짧은 무음은 건너뛰고 잰다
        sound.CurrentTime = TimeSpan.FromSeconds(at);
        float[] x = Take(sound, Skip + Length);
        int rate = sound.WaveFormat.SampleRate, channels = sound.WaveFormat.Channels, step = Math.Max(1, rate / 15000);
        int from = (int)(rate * Skip), count = Math.Min((int)(rate * Length), x.Length / channels - from);
        Assert.IsTrue(count > rate * Length / 2, $"{at}초로 옮긴 뒤 소리가 끊김");
        double best = -1, offset = 0;
        for (double shift = -4; shift <= 4; shift += 0.01)
        {
            double re = 0, im = 0;
            for (int i = 0; i < count; i += step)
            {
                double t = at + Skip + shift + i / (double)rate;
                var (sin, cos) = Math.SinCos(2 * Math.PI * (300 * t + slope / 2 * t * t));
                re += x[(from + i) * channels] * cos;
                im += x[(from + i) * channels] * sin;
            }
            if (re * re + im * im is var match && match > best) (best, offset) = (match, shift);
        }
        return offset;
    }

    private static double Loudness(float[] x, int channels, int channel)
    {
        double sum = 0;
        for (int i = channel; i < x.Length; i += channels) sum += x[i] * x[i];
        return Math.Sqrt(sum / (x.Length / channels));
    }

    // 채널에서 가장 크게 들리는 높이
    private static int Tone(float[] x, int channels, int channel, int rate) => Tones.MaxBy(tone =>
    {
        double re = 0, im = 0;
        for (int i = 0; i * channels + channel < x.Length; i++)
        {
            var (sin, cos) = Math.SinCos(2 * Math.PI * tone * i / rate);
            re += x[i * channels + channel] * cos;
            im += x[i * channels + channel] * sin;
        }
        return re * re + im * im;
    });

    private static void IsNear(double expected, double actual, double tolerance, string what) =>
        Assert.IsTrue(Math.Abs(expected - actual) <= tolerance, $"{what}: {expected:0.###}이어야 하는데 {actual:0.###}");

    // ------------------------------------------------------------ 형식마다

    [TestMethod, Feature("소리-1")]
    public void 지원하는_확장자마다_시험용_음원이_있다()
    {
        var have = Directory.GetFiles(Repository.Audio("")).Select(Path.GetExtension).ToHashSet();
        Assert.AreEqual("", string.Join(" ", Track.Formats.Except(have)));
    }

    [TestMethod, Feature("소리-1", "소리-2")]
    [DataRow("sweep.flac", 10, 44100, 0.03)]
    [DataRow("sweep-96k24.flac", 4, 96000, 0.03)]
    [DataRow("sweep-cbr.mp3", 10, 44100, 0.1)]
    [DataRow("sweep-nolength.mp3", 10, 44100, 0.06)]
    [DataRow("sweep-aac.m4a", 10, 48000, 0.12)]
    [DataRow("sweep-alac.m4a", 10, 44100, 0.12)]
    [DataRow("sweep.aac", 10, 48000, 0.06)]
    [DataRow("sweep.wav", 4, 44100, 0.01)]
    [DataRow("sweep.wma", 10, 44100, 0.25)]       // Windows가 묶음(약 0.2초) 단위로만 옮긴다
    [DataRow("sweep-vorbis.ogg", 10, 48000, 0.01)]
    [DataRow("sweep-opus.ogg", 10, 48000, 0.01)]
    [DataRow("sweep.opus", 10, 48000, 0.01)]
    [DataRow("sweep-vbr-long.mp3", 120, 44100, 0.06)]
    public void 길이가_맞고_옮긴_자리의_소리가_난다(string name, double seconds, int rate, double tolerance)
    {
        string path = Repository.Audio(name);
        using var sound = SoundFile.Open(path);
        Assert.AreEqual(rate, sound.WaveFormat.SampleRate);
        IsNear(seconds, sound.TotalTime.TotalSeconds, 0.1, "재생할 때의 길이");
        IsNear(seconds, SongInfo.Read(path)!.Duration.TotalSeconds, 0.1, "목록에 보이는 길이");
        // 앞뒤로 오간다. 뒤에서 앞으로 돌아올 때만 틀리는 디코더가 있다
        var found = new[] { 0.4, 0.75, 0.15, 0.6, 0.8, 0 }.Select(part => (At: part * seconds, Off: Offset(sound, part * seconds, seconds > 100 ? 10 : 40))).ToList();
        Assert.IsTrue(found.TrueForAll(f => Math.Abs(f.Off) <= tolerance), "어긋난 초: " + string.Join(", ", found.Select(f => $"{f.At:0.#}초→{f.Off:+0.00;-0.00;0}")));
    }

    [TestMethod, Feature("소리-1", "소리-3")]
    [DataRow("sweep.flac", 10)]
    [DataRow("sweep-cbr.mp3", 10)]
    [DataRow("sweep-nolength.mp3", 10)]
    [DataRow("sweep-aac.m4a", 10)]
    [DataRow("sweep.aac", 10)]
    [DataRow("sweep.wma", 10)]
    [DataRow("sweep-vorbis.ogg", 10)]
    [DataRow("sweep.opus", 10)]
    public void 끝까지_읽은_소리의_양이_길이와_같다(string name, double seconds)
    {
        using var sound = SoundFile.Open(Repository.Audio(name));
        IsNear(seconds, Take(sound, seconds + 5).Length / (double)sound.WaveFormat.Channels / sound.WaveFormat.SampleRate, 0.1, "읽은 길이");
    }

    [TestMethod, Feature("소리-3")]
    public void 길이를_적지_않은_FLAC의_길이를_센다()
    {
        // 녹음하면서 만든 FLAC에는 전체 샘플 수가 0으로 적힌다 (STREAMINFO의 36비트)
        byte[] data = File.ReadAllBytes(Repository.Audio("sweep.flac"));
        data[21] &= 0xF0;
        Array.Clear(data, 22, 4);
        string path = new TempFolder()["길이 없음.flac"];
        File.WriteAllBytes(path, data);
        IsNear(10, SongInfo.Read(path)!.Duration.TotalSeconds, 0.1, "목록에 보이는 길이");
        using var sound = SoundFile.Open(path);
        IsNear(10, sound.TotalTime.TotalSeconds, 0.1, "재생할 때의 길이");
        IsNear(0, Offset(sound, 6, 40), 0.03, "옮긴 자리");
    }

    [TestMethod, Feature("소리-1", "소리-3")]
    public void 앞에_ID3_태그가_붙은_AAC를_연다()
    {
        string path = new TempFolder()["태그.aac"];
        byte[] tag = [.. "ID3"u8, 4, 0, 0, 0, 0, 0x10, 0, .. new byte[2048]];     // 크기는 7비트씩 적는다: 0x10 << 7 = 2048
        File.WriteAllBytes(path, [.. tag, .. File.ReadAllBytes(Repository.Audio("sweep.aac"))]);
        IsNear(10, SongInfo.Read(path)!.Duration.TotalSeconds, 0.1, "목록에 보이는 길이");
        using var sound = SoundFile.Open(path);
        IsNear(0, Offset(sound, 6, 40), 0.06, "옮긴 자리");
    }

    [TestMethod, Feature("소리-1")]
    [DataRow("sweep.flac")]
    [DataRow("sweep-nolength.mp3")]
    [DataRow("sweep.aac")]
    [DataRow("sweep-vorbis.ogg")]
    [DataRow("sweep.opus")]
    public void 내려받다_끊긴_파일도_멈추지_않고_읽는다(string name)
    {
        byte[] data = File.ReadAllBytes(Repository.Audio(name));
        string path = new TempFolder()[name];
        File.WriteAllBytes(path, data[..(data.Length * 9 / 10)]);
        var reading = Task.Run(() =>
        {
            using var sound = SoundFile.Open(path);
            sound.CurrentTime = TimeSpan.FromSeconds(3);
            return Take(sound, 1).Length;
        });
        Assert.IsTrue(reading.Wait(10000), "10초 넘게 끝나지 않음");
        Assert.IsTrue(reading.Result > 0, "앞부분의 소리도 나지 않음");
    }

    [TestMethod, Feature("소리-1", "재생-9")]
    public void 소리가_아닌_파일은_길이를_null로_알린다()
    {
        var folder = new TempFolder();
        foreach (string format in Track.Formats)
        {
            string path = folder["가짜" + format];
            File.WriteAllBytes(path, "이것은 음악이 아니다"u8.ToArray());
            Assert.IsNull(SoundFile.Length(path), format);
            File.WriteAllBytes(path, []);
            Assert.IsNull(SoundFile.Length(path), format + " (빈 파일)");
        }
    }

    // ------------------------------------------------------------ 다채널

    [TestMethod, Feature("소리-4")]
    [DataRow("six.flac", 6)]
    [DataRow("six.ogg", 6)]
    [DataRow("six.opus", 6)]
    [DataRow("six.m4a", 6)]
    [DataRow("eight.flac", 8)]
    [DataRow("eight.ogg", 8)]
    [DataRow("eight.opus", 8)]
    public void 채널이_Windows의_순서로_나온다(string name, int channels)
    {
        using var sound = SoundFile.Open(Repository.Audio(name));
        Assert.AreEqual(channels, sound.WaveFormat.Channels);
        float[] x = Take(sound, 1.5);
        // 7.1은 Windows가 뒤를 옆보다 먼저 둔다. make.ps1도 그 순서(FL FR FC LFE BL BR SL SR)로 만든다
        Assert.AreEqual(string.Join(" ", Tones.Take(channels)), string.Join(" ", Enumerable.Range(0, channels).Select(c => Tone(x, channels, c, sound.WaveFormat.SampleRate))));
        for (int c = 0; c < channels; c++) IsNear(0.283, Loudness(x, channels, c), 0.09, $"{c}번 채널의 크기");
    }

    private static ExclusiveFormat Format(int channels, int speakers, int bits, int validBits, bool isFloat) =>
        (ExclusiveFormat)typeof(ExclusiveFormat).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single().Invoke([48000, channels, speakers, bits, validBits, isFloat]);

    private static unsafe byte[] Write(ExclusiveFormat format, float[] from, int channels)
    {
        byte[] to = new byte[from.Length / channels * format.BlockAlign];
        fixed (byte* at = to) format.Write(from, channels, at);
        return to;
    }

    [TestMethod, Feature("소리-4", "소리-5")]
    public void 음원의_비트를_그대로_넘긴다()
    {
        int[] values = [0, 1, -1, 12345, -8388608, 8388607];
        float[] from = [.. values.Select(v => v / 8388608f)];
        byte[] packed = Write(Format(1, 4, 24, 24, false), from, 1), wide = Write(Format(1, 4, 32, 24, false), from, 1);
        for (int i = 0; i < values.Length; i++)
        {
            Assert.AreEqual(values[i], (sbyte)packed[i * 3 + 2] << 16 | packed[i * 3 + 1] << 8 | packed[i * 3], "24비트");
            Assert.AreEqual(values[i] << 8, BitConverter.ToInt32(wide, i * 4), "32비트에 담은 24비트");
        }
        short[] shorts = MemoryMarshal.Cast<byte, short>(Write(Format(1, 4, 16, 16, false), [2f, -2f, 0.5f], 1)).ToArray();
        CollectionAssert.AreEqual(new short[] { short.MaxValue, short.MinValue, 16384 }, shorts, "넘치는 소리는 뒤집히지 않고 잘려야 한다");
    }

    [TestMethod, Feature("소리-4")]
    public void 모노는_양쪽에_넘기고_뒤쪽_배치는_순서를_바꾼다()
    {
        CollectionAssert.AreEqual(new[] { 0.5f, 0.5f, 0.25f, 0.25f }, MemoryMarshal.Cast<byte, float>(Write(Format(2, 3, 32, 32, true), [0.5f, 0.25f], 1)).ToArray());
        float[] song = [0, 1, 2, 3, 4, 5, 6, 10, 11, 12, 13, 14, 15, 16];      // FL FR FC LFE BC SL SR
        CollectionAssert.AreEqual(new float[] { 0, 1, 2, 3, 5, 6, 4, 10, 11, 12, 13, 15, 16, 14 }, MemoryMarshal.Cast<byte, float>(Write(Format(7, 0x13F, 32, 32, true), song, 7)).ToArray());
    }

    [TestMethod, Feature("소리-4", "소리-5")]
    public void 공유_모드에_스피커_자리를_적는다()
    {
        var mask = typeof(ExclusiveFormat).GetField("_speakers", BindingFlags.NonPublic | BindingFlags.Instance)!;
        foreach (var (channels, speakers) in new[] { (3, 0x7), (4, 0x33), (5, 0x37), (6, 0x3F), (7, 0x70F), (8, 0x63F) })
            Assert.AreEqual(speakers, mask.GetValue(ExclusiveFormat.Shared(WaveFormat.CreateIeeeFloatWaveFormat(48000, channels))), $"{channels}채널");
    }
}
