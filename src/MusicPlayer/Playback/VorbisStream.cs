using NVorbis;
using NVorbis.Contracts;

namespace MusicPlayer.Playback;

/// <summary>OGG에 담긴 Vorbis. NVorbis의 이동 기능은 곡의 처음과 끝 근처에서 멈춰 버려서, 푸는 일만 맡기고 위치는 여기서 센다.</summary>
public sealed class VorbisStream : OggStream
{
    private const int Preroll = 8192;       // 가장 긴 패킷. 첫 패킷은 다음 패킷과 겹쳐야 소리가 나온다

    private readonly OggFile _file;
    private readonly Packets _packets;
    private readonly StreamDecoder _decoder;
    private readonly byte[]? _order;
    private readonly float[] _discard = new float[4096];

    public VorbisStream(OggFile file)
    {
        _file = file;
        _packets = new Packets(file);
        _decoder = new StreamDecoder(_packets);     // 머리말 패킷 세 개를 읽는다
        file.BeginData();
        _decoder.SeekTo(0);
        _order = WindowsOrder(_decoder.Channels);
        SetFormat(_decoder.SampleRate, _decoder.Channels, file.FindEnd() - _packets.FirstGranule);
    }

    protected override void SeekTo(long frame)
    {
        _packets.Target = _packets.FirstGranule + frame;
        _decoder.SeekTo(0);
        for (long left = (_packets.Target - _packets.Granule) * _decoder.Channels; left > 0;)
        {
            int read = ReadSamples(_discard.AsSpan(0, (int)Math.Min(left, _discard.Length / _decoder.Channels * _decoder.Channels)));
            if (read == 0) break;
            left -= read;
        }
    }

    protected override int ReadSamples(Span<float> samples)
    {
        int read = _decoder.Read(samples, 0, samples.Length);
        if (_order is null) return read;
        Span<float> frame = stackalloc float[_order.Length];
        for (var left = samples[..read]; left.Length > 0; left = left[frame.Length..])
        {
            left[..frame.Length].CopyTo(frame);
            for (int c = 0; c < frame.Length; c++) left[c] = frame[_order[c]];
        }
        return read;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _file.Dispose();
        base.Dispose(disposing);
    }

    // NVorbis에 패킷을 건네준다. 위치와 끝은 알려주지 않아 NVorbis가 소리를 잘라내지 않는다
    private sealed class Packets(OggFile file) : IPacketProvider
    {
        private Packet? _next;

        /// <summary>곡의 시작. 처음 이동할 때 정해진다.</summary>
        public long FirstGranule { get; private set; } = -1;
        /// <summary>옮기고 싶은 위치.</summary>
        public long Target { get; set; }
        /// <summary>이동한 뒤 처음 나올 소리의 위치. Target보다 앞이거나 같다.</summary>
        public long Granule { get; private set; }

        public bool CanSeek => true;
        public int StreamSerial => 0;
        public long GetGranuleCount() => 0;

        public IPacket? PeekNextPacket() => _next ??= file.ReadPacket() ? new Packet(file.Packet.ToArray()) : null;

        public IPacket? GetNextPacket()
        {
            var packet = PeekNextPacket();
            _next = null;
            return packet;
        }

        // StreamDecoder.SeekTo가 부른다. 돌려준 값과 요청한 위치가 같으면(0) NVorbis는 위치를 더 옮기지 않는다
        public long SeekTo(long granulePos, int preRoll, GetPacketGranuleCount count)
        {
            _next = null;
            if (FirstGranule < 0) FirstGranule = Target = FindFirst(count);
            if (file.SeekBefore(Target - Preroll) is { } granule)
            {
                Granule = granule;
                if (PeekNextPacket() is { } packet) { Granule += count(packet); packet.Reset(); }      // 첫 패킷의 소리는 나오지 않는다
            }
            else Granule = FirstGranule;
            return granulePos;
        }

        // 방송을 잘라 만든 파일은 0에서 시작하지 않으므로, 첫 페이지의 끝에서 거꾸로 센다
        private long FindFirst(GetPacketGranuleCount count)
        {
            long frames = 0;
            bool first = true;
            do
            {
                if (GetNextPacket() is not { } packet) return 0;
                if (!first) frames += count(packet);
                first = false;
            } while (file.PageGranule < 0 || file.HasWholePacket);
            return Math.Max(0, file.PageGranule - frames);
        }
    }

    private sealed class Packet(byte[] data) : DataPacket
    {
        private int _at;

        protected override int TotalBits => data.Length * 8;
        protected override int ReadNextByte() => _at < data.Length ? data[_at++] : -1;
        public override void Reset() { _at = 0; base.Reset(); }
    }
}
