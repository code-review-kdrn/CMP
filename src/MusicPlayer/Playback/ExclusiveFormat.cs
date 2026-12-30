using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>
/// 독점 모드로 장치에 넘길 형식(WAVEFORMATEXTENSIBLE). NAudio의 것에는 32비트에 담은 24비트와 32비트 정수가 없는데,
/// 내장 사운드에는 24비트를 그 형식으로만 받는 것이 많다. 공유 모드에서도 채널이 셋 이상이면 스피커의 자리를 적어야 해서 함께 쓴다.
/// </summary>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 2)]
internal sealed class ExclusiveFormat : WaveFormat
{
    private static readonly Guid Pcm = new("00000001-0000-0010-8000-00aa00389b71"), Float = new("00000003-0000-0010-8000-00aa00389b71");

    // 순서와 크기가 Windows의 구조체와 같아야 한다
    private readonly short _validBits;
    private readonly int _speakers;
    private readonly Guid _kind;

    private const int BackSpeakers = 0x13F;     // 6.1에서 옆 대신 뒤 왼쪽과 뒤 오른쪽을 쓰는 배치

    private ExclusiveFormat(int rate, int channels, int speakers, int bits, int validBits, bool isFloat) : base(rate, bits, channels)
    {
        waveFormatTag = WaveFormatEncoding.Extensible;
        extraSize = 22;
        (_validBits, _speakers, _kind) = ((short)validBits, speakers, isFloat ? Float : Pcm);
    }

    /// <summary>장치가 곡의 샘플레이트 그대로 받는 형식을 좋은 것부터. 모노를 받지 않는 장치에는 스테레오로 넘긴다.</summary>
    public static IEnumerable<ExclusiveFormat> Supported(AudioClient client, WaveFormat song)
    {
        int[] counts = song.Channels == 1 ? [1, 2] : [song.Channels];
        foreach (int channels in counts)
            foreach (var (bits, valid, isFloat) in new[] { (32, 24, false), (32, 32, false), (24, 24, false), (32, 32, true), (16, 16, false) })
                foreach (int speakers in Speakers(channels))
                {
                    var format = new ExclusiveFormat(song.SampleRate, channels, speakers, bits, valid, isFloat);
                    if (client.IsFormatSupported(AudioClientShareMode.Exclusive, format)) yield return format;
                }
    }

    /// <summary>공유 모드로 넘길 형식. 샘플은 곡의 것 그대로이고 스피커의 자리만 덧붙인다.</summary>
    public static ExclusiveFormat Shared(WaveFormat song) => new(song.SampleRate, song.Channels, Speakers(song.Channels)[0], 32, 32, true);

    // 채널 수마다 스피커를 놓는 방법. 장치마다 뒤와 옆 가운데 하나만 받는다. 샘플은 첫 번째 배치의 순서로 온다
    private static int[] Speakers(int channels) => channels switch
    {
        1 => [0x4],
        2 => [0x3],
        3 => [0x7],
        4 => [0x33, 0x603],
        5 => [0x37, 0x607],
        6 => [0x3F, 0x60F],
        7 => [0x70F, BackSpeakers],
        8 => [0x63F, 0xFF],
        _ => [0],       // 정해진 배치가 없다. 장치의 채널에 차례로 넘긴다
    };

    /// <summary>샘플을 이 형식으로 바꿔 적는다. 음량을 바꾸지 않은 24비트까지의 음원은 값이 그대로 보존된다.</summary>
    /// <param name="from">곡의 채널 수로 된 샘플</param>
    public unsafe void Write(ReadOnlySpan<float> from, int songChannels, byte* to)
    {
        int copies = Channels / songChannels;       // 모노를 스테레오로 넘기면 2
        // 뒤 가운데가 옆보다 앞이지만 뒤 왼쪽과 오른쪽보다는 뒤여서, 이 배치만 순서가 다르다
        ReadOnlySpan<int> order = _speakers == BackSpeakers ? [0, 1, 2, 3, 5, 6, 4] : [];
        for (int i = 0; i < from.Length; i++)
        {
            float sample = order.IsEmpty ? from[i] : from[i - i % order.Length + order[i % order.Length]];
            for (int c = 0; c < copies; c++)
            {
                if (_kind == Float) *(float*)to = sample;
                else if (BitsPerSample == 16) *(short*)to = (short)Scale(sample, 1 << 15);
                else if (_validBits == 24)
                {
                    int value = (int)Scale(sample, 1 << 23);
                    if (BitsPerSample == 32) *(int*)to = value << 8;        // 위쪽 24비트에 담는다
                    else (to[0], to[1], to[2]) = ((byte)value, (byte)(value >> 8), (byte)(value >> 16));
                }
                else *(int*)to = (int)Scale(sample, 1L << 31);
                to += BitsPerSample / 8;
            }
        }
    }

    private static long Scale(float sample, long full) => Math.Clamp((long)Math.Round((double)sample * full), -full, full - 1);
}
