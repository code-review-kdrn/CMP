using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>
/// 독점 모드로 장치에 넘길 형식(WAVEFORMATEXTENSIBLE). NAudio의 것에는 32비트에 담은 24비트와 32비트 정수가 없는데,
/// 내장 사운드에는 24비트를 그 형식으로만 받는 것이 많다.
/// </summary>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 2)]
internal sealed class ExclusiveFormat : WaveFormat
{
    private static readonly Guid Pcm = new("00000001-0000-0010-8000-00aa00389b71"), Float = new("00000003-0000-0010-8000-00aa00389b71");

    // 순서와 크기가 Windows의 구조체와 같아야 한다
    private readonly short _validBits;
    private readonly int _speakers;
    private readonly Guid _kind;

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

    // 채널 수마다 스피커를 놓는 방법. 5.1과 7.1은 장치마다 뒤와 옆 가운데 하나만 받는다
    private static int[] Speakers(int channels) => channels switch
    {
        1 => [0x4],
        2 => [0x3],
        4 => [0x33, 0x107],
        6 => [0x3F, 0x60F],
        8 => [0x63F, 0xFF],
        _ => [(1 << channels) - 1],
    };

    /// <summary>샘플을 이 형식으로 바꿔 적는다. 음량을 바꾸지 않은 24비트까지의 음원은 값이 그대로 보존된다.</summary>
    /// <param name="from">곡의 채널 수로 된 샘플</param>
    public unsafe void Write(ReadOnlySpan<float> from, int songChannels, byte* to)
    {
        int copies = Channels / songChannels;       // 모노를 스테레오로 넘기면 2
        foreach (float sample in from)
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

    private static long Scale(float sample, long full) => Math.Clamp((long)Math.Round((double)sample * full), -full, full - 1);
}
