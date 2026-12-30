using System.Runtime.InteropServices;
using MusicPlayer.Localization;
using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>Windows가 열지 못하는 OGG 파일(Vorbis, Opus)을 직접 풀어 float 소리로 돌려준다.</summary>
public abstract class OggStream : WaveStream
{
    private WaveFormat _format = null!;
    private long _frames;           // 곡 전체 길이
    private long _frame;            // 다음에 읽을 위치
    private bool _moved = true;     // 다음에 읽을 때 _frame으로 옮겨야 하는지

    public static bool IsOgg(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".ogg" or ".opus";

    /// <summary>확장자가 .ogg여도 Opus가 들어 있을 수 있어 내용을 보고 고른다.</summary>
    public static OggStream Open(string path)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        try
        {
            Span<byte> head = stackalloc byte[36];
            int read = file.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
            file.Position = 0;
            if (read == head.Length && head.StartsWith("OggS"u8))
            {
                if (head[28..].SequenceEqual("OpusHead"u8)) return new OpusStream(new OggFile(file));
                if (head[28..].StartsWith("\u0001vorbis"u8)) return new VorbisStream(new OggFile(file));
            }
            throw new ReasonException(() => Strings.UnknownOgg);
        }
        catch (Exception e)
        {
            file.Dispose();
            if (e is IOException or ReasonException) throw;
            throw new ReasonException(() => Strings.BrokenOgg, e);     // 디코더마다 오류의 종류가 제각각이다
        }
    }

    protected static ReasonException Broken() => new(() => Strings.UnsupportedFile);

    /// <summary>
    /// Vorbis와 Opus의 채널 순서(왼쪽, 중앙, 오른쪽, …, 저음)를 Windows의 순서(왼쪽, 오른쪽, 중앙, 저음, 뒤, 옆)로 바꾸는 표.
    /// 각 자리에 놓을 채널의 번호이고, 순서가 같거나(1, 2, 4채널) 정해지지 않았으면(9채널부터) null.
    /// </summary>
    protected static byte[]? WindowsOrder(int channels) => channels switch
    {
        3 => [0, 2, 1],
        5 => [0, 2, 1, 3, 4],
        6 => [0, 2, 1, 5, 3, 4],
        7 => [0, 2, 1, 6, 5, 3, 4],         // 뒤 가운데, 옆 왼쪽, 옆 오른쪽
        8 => [0, 2, 1, 7, 5, 6, 3, 4],      // 뒤 왼쪽, 뒤 오른쪽, 옆 왼쪽, 옆 오른쪽
        _ => null,
    };

    protected void SetFormat(int sampleRate, int channels, long frames)
    {
        _format = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
        _frames = Math.Max(0, frames);
    }

    /// <summary>읽을 위치를 옮긴다 (0 이상, 곡 길이 미만).</summary>
    protected abstract void SeekTo(long frame);

    /// <summary>소리를 채우고 채운 값의 수를 돌려준다. 더 없으면 0.</summary>
    protected abstract int ReadSamples(Span<float> samples);

    public override WaveFormat WaveFormat => _format;
    public override long Length => _frames * _format.BlockAlign;

    /// <summary>실제 이동은 다음에 읽을 때 한다. 깨진 파일의 오류가 재생 오류로 전해지고, 화면도 멈추지 않는다.</summary>
    public override long Position
    {
        get => _frame * _format.BlockAlign;
        set { _frame = Math.Clamp(value / _format.BlockAlign, 0, _frames); _moved = true; }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_frame >= _frames) return 0;
        int channels = _format.Channels;
        int wanted = (int)Math.Min(count / _format.BlockAlign, _frames - _frame) * channels;
        var samples = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(offset, wanted * sizeof(float)));
        int read;
        try
        {
            if (_moved) { SeekTo(_frame); _moved = false; }
            read = ReadSamples(samples);
        }
        catch (Exception e) when (e is not (IOException or ReasonException)) { throw new ReasonException(() => Strings.BrokenOgg, e); }
        _frame += read / channels;
        return read * sizeof(float);
    }
}
