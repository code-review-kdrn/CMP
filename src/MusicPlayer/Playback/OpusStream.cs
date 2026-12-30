using System.Buffers.Binary;
using Concentus;
using Concentus.Structs;

namespace MusicPlayer.Playback;

/// <summary>OGG에 담긴 Opus (RFC 7845).</summary>
public sealed class OpusStream : OggStream
{
    private const int SampleRate = 48000;           // Opus는 원본과 상관없이 늘 48kHz로 푼다
    private const int MaxPacketFrames = 5760;       // 120ms
    private const int Preroll = 3840;               // 이동한 뒤 소리가 제자리를 찾는 데 필요한 80ms

    private readonly OggFile _file;
    private readonly IOpusMultiStreamDecoder _decoder;
    private readonly int _channels;
    private readonly float _gain;
    private readonly long _firstGranule;    // 첫 패킷의 시작
    private readonly long _start;           // 곡의 시작. 그 앞은 버리는 준비 구간
    private readonly float[] _decoded;
    private int _decodedAt, _decodedEnd;    // _decoded에서 아직 내보내지 않은 구간
    private long _granule;                  // 다음 패킷의 시작
    private long _from;                     // 이보다 앞의 소리는 버린다

    static OpusStream() => OpusCodecFactory.AttemptToUseNativeLibrary = false;     // PC에 있는 아무 opus.dll이나 쓰지 않게

    public OpusStream(OggFile file)
    {
        _file = file;
        if (!file.ReadPacket()) throw Broken();
        var head = file.Packet;
        if (head.Length < 19 || head[8] >= 16 || head[9] == 0) throw Broken();
        _channels = head[9];
        int preSkip = BinaryPrimitives.ReadUInt16LittleEndian(head[10..]);
        _gain = MathF.Pow(10, BinaryPrimitives.ReadInt16LittleEndian(head[16..]) / (20f * 256));
        int streams = 1, coupled = _channels - 1;
        byte[] mapping = _channels == 1 ? [0] : [0, 1];
        if (head[18] != 0)
        {
            if (head.Length < 21 + _channels) throw Broken();
            (streams, coupled) = (head[19], head[20]);
            mapping = head.Slice(21, _channels).ToArray();
            // 채널의 순서는 1에만 정해져 있다. 255와 아직 정해지지 않은 것은 적힌 순서대로 낸다
            if (head[18] == 1 && WindowsOrder(_channels) is { } order) mapping = [.. order.Select(i => mapping[i])];
        }
        else if (_channels > 2) throw Broken();
        _decoder = OpusCodecFactory.CreateMultiStreamDecoder(SampleRate, _channels, streams, coupled, mapping);
        _decoded = new float[MaxPacketFrames * _channels];

        if (!file.ReadPacket()) throw Broken();     // 태그
        file.BeginData();

        // 방송을 잘라 만든 파일은 0에서 시작하지 않으므로, 첫 페이지의 끝에서 거꾸로 센다
        long frames = 0;
        do
        {
            if (!file.ReadPacket()) throw Broken();
            frames += OpusPacketInfo.GetNumSamples(file.Packet, SampleRate);
        } while (file.PageGranule < 0 || file.HasWholePacket);
        _firstGranule = Math.Max(0, file.PageGranule - frames);
        _start = _firstGranule + preSkip;

        SetFormat(SampleRate, _channels, file.FindEnd() - _start);
    }

    protected override int ReadSamples(Span<float> samples)
    {
        while (_decodedAt == _decodedEnd)
            if (!DecodePacket()) return 0;
        int count = Math.Min(samples.Length, _decodedEnd - _decodedAt);
        _decoded.AsSpan(_decodedAt, count).CopyTo(samples);
        _decodedAt += count;
        return count;
    }

    private bool DecodePacket()
    {
        if (!_file.ReadPacket()) return false;
        if (_file.Packet.Length == 0) return true;
        int frames = _decoder.DecodeMultistream(_file.Packet, _decoded, MaxPacketFrames, false);
        _decodedAt = (int)Math.Clamp(_from - _granule, 0, frames) * _channels;
        _decodedEnd = frames * _channels;
        _granule += frames;
        if (_gain != 1)
            foreach (ref float sample in _decoded.AsSpan(_decodedAt, _decodedEnd - _decodedAt)) sample *= _gain;
        return true;
    }

    protected override void SeekTo(long frame)
    {
        _from = _start + frame;
        _decodedAt = _decodedEnd = 0;
        _decoder.ResetState();
        _granule = _file.SeekBefore(_from - Preroll) ?? _firstGranule;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _decoder.Dispose(); _file.Dispose(); }
        base.Dispose(disposing);
    }
}
