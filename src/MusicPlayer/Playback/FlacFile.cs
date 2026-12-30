namespace MusicPlayer.Playback;

/// <summary>
/// FLAC 파일. 프레임마다 몇 번째 소리인지 적혀 있으므로, 파일을 다 읽지 않고 옮길 자리 언저리를 몇 번 들여다보며 좁혀 간다.
/// 자리 표(SEEKTABLE)는 없는 파일이 많고 몇 초 간격이라 쓰지 않는다.
/// </summary>
public sealed class FlacFile : FrameFile
{
    private const int InfoSize = 34, MaxHeaderSize = 16;
    private const int SmallestReach = 1 << 16, LargestReach = 1 << 23;
    private const int MaxLooks = 64;            // 이만큼 읽어도 못 찾으면 찾은 데까지만 쓰고 나머지는 풀어서 버린다

    /// <param name="Samples">그 앞까지의 소리 길이</param>
    /// <param name="Size">이 프레임의 소리 길이</param>
    private readonly record struct Frame(long At, long Samples, int Size, bool IsVariable)
    {
        public long End => Samples + Size;
    }

    private readonly byte[] _head;      // 잘라 낸 자리 앞에 붙일, 형식만 적힌 머리말
    private readonly long _info;        // 형식이 적힌 자리(STREAMINFO)
    private readonly int _channels, _reach;
    private int _block;                 // 프레임의 길이가 모두 같은 파일이면 그 길이
    private Frame? _first;              // 첫 프레임. 처음 옮길 때 찾는다
    private long _base;                 // 첫 프레임에 적힌 위치. 긴 녹음에서 잘라 낸 파일은 0이 아닐 수 있다

    /// <summary>머리말만 읽는다. FLAC 형식이 아니면 null.</summary>
    public static FlacFile? Open(string path)
    {
        var file = new FlacFile(path);
        if (file.SampleRate > 0) return file;
        file.Dispose();
        return null;
    }

    private FlacFile(string path) : base(path)
    {
        _head = [];
        try
        {
            long at = SkipTags();
            // 표시 다음에 늘 형식이 온다
            if (Peek(at, 8 + InfoSize) is not [(byte)'f', (byte)'L', (byte)'a', (byte)'C', var type, 0, 0, InfoSize, ..] || (type & 0x7F) != 0) return;
            _info = at + 4;
            var info = Peek(at, 8 + InfoSize)[8..];
            if (info.Length < InfoSize) return;
            _head = [.. "fLaC"u8, 0x80, 0, 0, InfoSize, .. info[..InfoSize]];
            _block = info[2] << 8 | info[3];
            int largest = info[7] << 16 | info[8] << 8 | info[9];
            SampleRate = info[10] << 12 | info[11] << 4 | info[12] >> 4;
            _channels = (info[12] >> 1 & 7) + 1;
            int bits = ((info[12] & 1) << 4 | info[13] >> 4) + 1;
            Samples = (long)(info[13] & 15) << 32 | (uint)(info[14] << 24 | info[15] << 16 | info[16] << 8 | info[17]);
            // 프레임이 두세 개는 들어가게 읽어야 이어지는지 볼 수 있다. 가장 큰 프레임의 크기가 적혀 있지 않으면 압축하지 않았을 때로 친다
            _reach = Math.Clamp(3 * (largest > 0 ? largest : _block * _channels * (bits + 1) / 8 + 64), SmallestReach, LargestReach);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public override int SampleRate { get; }

    public override Stream From(long at) => From(at, at < _info ? [] : _head);

    /// <summary>길이가 적혀 있지 않은 파일의 길이를 마지막 프레임에서 알아낸다. 찾지 못하면 0으로 둔다.</summary>
    public void Count()
    {
        if (First() is not { } first) return;
        // 뒤에 태그가 붙어 있을 수 있어 조금씩 앞으로 간다
        long at = FileSize;
        for (int i = 0; i < MaxLooks && at > first.At && Samples == 0; i++)
        {
            at = Math.Max(first.At, at - (i == 0 ? _reach : _reach / 2));
            if (Look(at, FileSize, 0, long.MaxValue) is [.., var last]) Samples = last.End;
            else if (at == first.At) Samples = first.End;
        }
        Forget();
    }

    /// <summary>samples번째 소리가 든 프레임.</summary>
    public override Mark Before(long samples)
    {
        if (First() is not { } low) return new(_info - 4, 0);
        long highAt = FileSize, high = Samples > samples ? Samples : long.MaxValue;     // samples는 low부터 high 전까지에 있다
        for (int i = 0; i < MaxLooks && samples >= low.End; i++)
        {
            // 비트레이트가 고르다고 치고 어림한 자리와 한가운데를 번갈아 본다. 조용한 데가 길면 어림만으로는 잘 좁혀지지 않는다
            long room = highAt - low.At;
            long at = low.At + (i % 2 == 0 && high < long.MaxValue ? (long)((double)(samples - low.Samples) / (high - low.Samples) * room) : room / 2) - _reach / 2;
            bool isNext = room <= _reach || at <= low.At;
            if (isNext) at = low.At;
            var frames = Look(at, highAt, low.Samples, high);
            // 깨진 곳이면 이어지는 데가 나올 때까지 뒤를 본다
            long next = at + _reach / 2;
            for (int n = 0; n < MaxLooks && next < highAt && frames.Count == 0; n++, next += _reach / 2)
                frames = Look(next, highAt, low.Samples, high);

            int after = frames.FindIndex(f => f.Samples > samples);
            if (after != 0 && frames.Count > 0 && frames[after < 0 ? ^1 : after - 1] is var before && before.At > low.At) low = before;
            else if (isNext) break;     // 바로 뒤가 깨져 있다
            if (after > 0) break;       // 바로 뒤의 프레임까지 찾았다
            if (after == 0) (highAt, high) = (at, frames[0].Samples);
            else if (frames.Count == 0) highAt = at;
        }
        Forget();
        return new(low.At, low.Samples);
    }

    // 첫 프레임. 앨범아트처럼 앞에 붙은 것들은 크기만 보고 건너뛴다
    private Frame? First()
    {
        if (_first is not null) return _first;
        long at = _info;
        for (bool isLast = false; !isLast; )
        {
            if (Peek(at, 4) is not [var type, var a, var b, var c, ..]) return null;
            isLast = (type & 0x80) != 0;
            at += 4 + (a << 16 | b << 8 | c);
        }
        if (ReadHeader(at, Peek(at, MaxHeaderSize)) is not { } first) return null;
        if (!first.IsVariable) first = first with { Samples = _block == 0 ? 0 : first.Samples / _block * first.Size };
        _block = first.Size;
        _base = first.Samples;
        return _first = first with { Samples = 0 };
    }

    // at부터 한 번 읽을 만큼에서, 소리가 low부터 high 사이인 프레임을 찾는다. 우연히 머리말처럼 생긴 것은 다음 프레임과 이어지지 않아 걸러진다
    private List<Frame> Look(long at, long to, long low, long high)
    {
        ReadSize = _reach;
        var bytes = Peek(at, _reach);
        bytes = bytes[..(int)Math.Min(bytes.Length, _reach)];
        var found = new List<Frame>();
        for (int i = 0; bytes[i..].IndexOf((byte)0xFF) is >= 0 and var next; i++)
        {
            i += next;
            if (ReadHeader(at + i, bytes[i..]) is { } frame && frame.Samples - _base >= low && frame.Samples - _base <= high)
                found.Add(frame with { Samples = frame.Samples - _base });
        }

        var linked = new List<Frame>();
        for (int i = 0; i < found.Count; i++)
        {
            int next = found.FindIndex(i + 1, f => f.Samples == found[i].End);
            if (next < 0) continue;
            if (linked.Count == 0 || linked[^1].At < found[i].At) linked.Add(found[i]);
            linked.Add(found[next]);
            i = next - 1;
        }
        linked.RemoveAll(f => f.At > to);
        return linked;
    }

    // 프레임 머리말을 읽는다. 머리말이 아니면 null
    private Frame? ReadHeader(long at, ReadOnlySpan<byte> head)
    {
        if (head.Length < 5 || head[0] != 0xFF || (head[1] & 0xFE) != 0xF8 || (head[3] & 1) != 0) return null;
        // 조용한 마지막 프레임은 가장 큰 머리말보다 작을 수 있다
        if (head.Length < MaxHeaderSize) head = (byte[])[.. head, .. new byte[MaxHeaderSize]];
        bool isVariable = (head[1] & 1) != 0;
        int block = head[2] >> 4, rate = head[2] & 15, channels = head[3] >> 4;
        if (block == 0 || rate == 15 || (channels < 8 ? channels + 1 : 2) != _channels || channels > 10) return null;
        if (_first is { } first && first.IsVariable != isVariable) return null;

        // 몇 번째인지는 UTF-8처럼 첫 바이트의 앞쪽 비트로 바이트 수를 적는다
        int size = 5, more = System.Numerics.BitOperations.LeadingZeroCount((uint)(byte)~head[4]) - 24;
        if (more is 1 or 8) return null;
        long number = more == 0 ? head[4] : head[4] & (0x7F >> more);
        for (; more > 1; more--, size++)
        {
            if ((head[size] & 0xC0) != 0x80) return null;
            number = number << 6 | (uint)(head[size] & 0x3F);
        }
        int samples = block switch
        {
            1 => 192,
            <= 5 => 576 << (block - 2),
            6 => head[size++] + 1,
            7 => (head[size++] << 8 | head[size++]) + 1,
            _ => 256 << (block - 8),
        };
        size += rate switch { 12 => 1, 13 or 14 => 2, _ => 0 };
        if (Crc(head[..size]) != head[size]) return null;
        // 프레임의 길이가 모두 같으면 소리의 위치 대신 몇 번째 프레임인지 적혀 있다
        return new(at, isVariable ? number : number * _block, samples, isVariable);
    }

    private static byte Crc(ReadOnlySpan<byte> bytes)
    {
        int crc = 0;
        foreach (byte value in bytes)
        {
            crc ^= value;
            for (int i = 0; i < 8; i++) crc = (crc & 0x80) != 0 ? crc << 1 ^ 0x107 : crc << 1;
        }
        return (byte)crc;
    }
}
