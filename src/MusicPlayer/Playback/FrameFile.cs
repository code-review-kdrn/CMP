using Microsoft.Win32.SafeHandles;

namespace MusicPlayer.Playback;

/// <summary>
/// 소리가 작은 조각(프레임)으로 이어져 있는 파일. 어느 시각의 소리가 파일의 어디에 있는지 찾는다.
/// Windows의 디코더는 그 자리를 비트레이트로 어림해 몇 초씩 어긋나므로, 찾은 자리부터 따로 있는 파일처럼 넘겨 풀게 한다.
/// </summary>
public abstract class FrameFile : IDisposable
{
    /// <summary>프레임이 시작하는 자리.</summary>
    /// <param name="At">파일 안의 위치</param>
    /// <param name="Samples">그 앞까지의 소리 길이</param>
    public readonly record struct Mark(long At, long Samples);

    private readonly SafeFileHandle _file;
    private byte[] _buffer = [];    // 파일의 _bufferAt부터 _buffered만큼
    private long _bufferAt;
    private int _buffered;

    /// <param name="path">재생하는 동안에도 이름을 바꾸거나 지울 수 있게 연다. Windows의 디코더도 그렇게 연다.</param>
    protected FrameFile(string path, FileShare share = FileShare.Read | FileShare.Delete)
    {
        _file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, share);
        FileSize = RandomAccess.GetLength(_file);
    }

    public abstract int SampleRate { get; }

    /// <summary>소리의 길이. <see cref="SampleRate"/>로 센 것이다.</summary>
    public long Samples { get; protected set; }

    public TimeSpan Duration => TimeSpan.FromSeconds((double)Samples / SampleRate);

    /// <summary>samples보다 뒤가 아닌 프레임 가운데 찾을 수 있는 가장 가까운 것.</summary>
    public abstract Mark Before(long samples);

    /// <summary>파일의 이 자리부터 끝까지를 따로 있는 파일처럼 읽는다. 이 객체를 없앤 뒤에는 읽을 수 없다.</summary>
    public virtual Stream From(long at) => new Part(_file, [], at, FileSize - at);

    public void Dispose()
    {
        _file.Dispose();
        GC.SuppressFinalize(this);
    }

    protected long FileSize { get; }

    /// <summary>한 번에 읽어 두는 크기. NAS에서는 읽는 양보다 횟수가 시간을 좌우한다.</summary>
    protected int ReadSize { get; set; } = 1 << 13;

    /// <summary>파일의 at부터 읽어 둔 만큼. 적어도 count바이트이고, 파일 끝에서만 그보다 짧다.</summary>
    protected ReadOnlySpan<byte> Peek(long at, int count)
    {
        if (at < _bufferAt || at + count > _bufferAt + _buffered)
        {
            int size = Math.Max(count, ReadSize);
            if (_buffer.Length < size) _buffer = new byte[size];
            (_bufferAt, _buffered) = (at, 0);
            _buffered = Fill(_file, _buffer.AsSpan(0, size), at);
        }
        int skipped = (int)(at - _bufferAt);
        return _buffer.AsSpan(skipped, _buffered - skipped);
    }

    /// <summary>읽어 둔 것을 버린다. 재생하는 동안 쥐고 있지 않게 한다.</summary>
    protected void Forget() => (_buffer, _buffered) = ([], 0);

    /// <summary>앞에 붙은 ID3 태그가 끝나는 자리. 앨범아트가 들어 있으면 수 MB일 수 있다.</summary>
    protected long SkipTags()
    {
        long at = 0;
        while (Peek(at, 10) is [(byte)'I', (byte)'D', (byte)'3', _, _, var flags, var a, var b, var c, var d, ..] && (a | b | c | d) < 0x80)
            at += 10 + (a << 21 | b << 14 | c << 7 | d) + ((flags & 0x10) != 0 ? 10 : 0);
        return at;
    }

    /// <summary>head가 앞에 붙은, 파일의 at부터 끝까지.</summary>
    protected Stream From(long at, byte[] head) => new Part(_file, head, at, FileSize - at);

    // 파일이 끝나지 않았으면 가득 채운다
    private static int Fill(SafeFileHandle file, Span<byte> buffer, long at)
    {
        int filled = 0;
        while (filled < buffer.Length && RandomAccess.Read(file, buffer[filled..], at + filled) is > 0 and var read) filled += read;
        return filled;
    }

    private sealed class Part(SafeFileHandle file, byte[] head, long start, long length) : Stream
    {
        public override long Position { get; set; }
        public override long Length => head.Length + length;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        // 달라는 만큼 채워 준다. 덜 주면 Windows의 디코더가 나머지를 건너뛰어 소리가 빠진다
        public override int Read(Span<byte> buffer)
        {
            buffer = buffer[..(int)Math.Clamp(Length - Position, 0, buffer.Length)];
            int fromHead = (int)Math.Clamp(head.Length - Position, 0, buffer.Length);
            head.AsSpan((int)Math.Min(Position, head.Length), fromHead).CopyTo(buffer);
            int read = fromHead + Fill(file, buffer[fromHead..], start + Position + fromHead - head.Length);
            Position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin) =>
            Position = offset + origin switch { SeekOrigin.Begin => 0, SeekOrigin.Current => Position, _ => Length };

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
