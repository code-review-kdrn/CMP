using System.Buffers.Binary;

namespace MusicPlayer.Playback;

/// <summary>OGG 파일에서 소리 하나의 패킷을 차례로 꺼낸다. 위치(granule)는 파일에 적힌 표본 번호다.</summary>
public sealed class OggFile : IDisposable
{
    private const int MaxPageSize = 27 + 255 + 255 * 255;

    private readonly Stream _file;
    private readonly int _serial;
    private long _dataStart;                // 소리가 시작되는 파일 위치

    // 지금 읽는 페이지
    private readonly byte[] _header = new byte[27];
    private readonly byte[] _segments = new byte[255];
    private readonly byte[] _body = new byte[255 * 255];
    private readonly MemoryStream _packet = new();
    private int _segmentCount, _segment, _bodyAt;
    private int _pageSerial;
    private long _pageStart;

    public OggFile(Stream file)
    {
        _file = file;
        ReadPage();
        _serial = _pageSerial;
    }

    /// <summary>마지막으로 읽은 패킷. 다음 패킷을 읽기 전까지만 쓸 수 있다.</summary>
    public ReadOnlySpan<byte> Packet => _packet.GetBuffer().AsSpan(0, (int)_packet.Length);

    /// <summary>지금 페이지에서 끝나는 마지막 패킷의 끝 위치. 끝나는 패킷이 없으면 음수.</summary>
    public long PageGranule { get; private set; }

    /// <summary>지금 페이지에서 끝나는 패킷이 남아 있는지.</summary>
    public bool HasWholePacket => _segments.AsSpan(_segment, _segmentCount - _segment).ContainsAnyExcept((byte)255);

    /// <summary>머리말 패킷을 다 읽은 뒤에 부른다. 소리는 그다음 페이지부터 시작한다.</summary>
    public void BeginData()
    {
        _dataStart = _file.Position;
        _segment = _segmentCount;
    }

    /// <summary>다음 패킷을 읽는다. 파일이 끝났으면 false.</summary>
    public bool ReadPacket()
    {
        _packet.SetLength(0);
        while (true)
        {
            while (_segment < _segmentCount)
            {
                int size = _segments[_segment++];
                _packet.Write(_body, _bodyAt, size);
                _bodyAt += size;
                if (size < 255) return true;
            }
            do { if (!ReadPage()) return false; } while (_pageSerial != _serial);

            // 페이지가 없어져 앞뒤가 이어지지 않는 패킷 조각은 버린다
            bool continued = (_header[5] & 1) != 0;
            if (!continued) _packet.SetLength(0);
            else if (_packet.Length == 0) SkipPacket();
        }
    }

    /// <summary>granule까지에서 끝나는 마지막 페이지의 바로 뒤로 옮기고, 그 위치를 돌려준다. 그런 페이지가 없으면 소리의 처음으로 옮기고 null.</summary>
    public long? SeekBefore(long granule)
    {
        long low = _dataStart, high = _file.Length;
        while (high - low > MaxPageSize)
        {
            long middle = low + (high - low) / 2;
            _file.Position = middle;
            if (!ReadGranulePage() || _pageStart >= high || PageGranule > granule) high = middle;
            else low = _pageStart;
        }
        long? found = null;
        _file.Position = low;
        while (ReadGranulePage() && PageGranule <= granule) found = _pageStart;

        _file.Position = found ?? _dataStart;
        _segment = _segmentCount = 0;
        if (found is null) return null;
        ReadPage();
        while (HasWholePacket) SkipPacket();        // 다음 페이지로 이어지는 패킷은 남긴다
        return PageGranule;
    }

    /// <summary>소리의 끝 위치. 알 수 없으면 -1.</summary>
    public long FindEnd()
    {
        for (long back = 2 * MaxPageSize; ; back *= 2)
        {
            long from = Math.Max(_dataStart, _file.Length - back), end = -1;
            _file.Position = from;
            while (ReadGranulePage()) end = PageGranule;
            if (end >= 0 || from == _dataStart) return end;
        }
    }

    private void SkipPacket()
    {
        while (_segment < _segmentCount)
        {
            int size = _segments[_segment++];
            _bodyAt += size;
            if (size < 255) return;
        }
    }

    // 이 소리의 페이지 중 위치가 적힌 다음 페이지
    private bool ReadGranulePage()
    {
        while (ReadPage())
            if (_pageSerial == _serial && PageGranule >= 0) return true;
        return false;
    }

    // 지금 위치부터 다음 페이지를 찾아 읽는다. 페이지 중간에서 시작해도 된다
    private bool ReadPage()
    {
        _segment = _segmentCount = _bodyAt = 0;
        int have = 0;
        while (true)
        {
            if (!Fill(_header.AsSpan(have))) return false;
            int at = _header.AsSpan().IndexOf("OggS\0"u8);
            if (at == 0) break;
            if (at < 0) at = _header.Length - 4;        // 끝에 걸친 표시를 놓치지 않게
            have = _header.Length - at;
            _header.AsSpan(at).CopyTo(_header);
        }
        _pageStart = _file.Position - _header.Length;
        PageGranule = BinaryPrimitives.ReadInt64LittleEndian(_header.AsSpan(6));
        _pageSerial = BinaryPrimitives.ReadInt32LittleEndian(_header.AsSpan(14));
        int count = _header[26], size = 0;
        if (!Fill(_segments.AsSpan(0, count))) return false;
        for (int i = 0; i < count; i++) size += _segments[i];
        if (!Fill(_body.AsSpan(0, size))) return false;
        _segmentCount = count;
        return true;
    }

    private bool Fill(Span<byte> buffer) => _file.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false) == buffer.Length;

    public void Dispose() => _file.Dispose();
}
