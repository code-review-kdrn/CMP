namespace MusicPlayer.Playback;

/// <summary>
/// 곡의 길이도 시각마다의 자리도 적혀 있지 않은 파일. 프레임 머리말을 처음부터 끝까지 따라가며 센다.
/// 프레임마다 크기가 달라, 비트레이트로 어림하면 크게 틀린다.
/// </summary>
public abstract class CountedFile(string path, FileShare share = FileShare.Read | FileShare.Delete) : FrameFile(path, share)
{
    /// <summary>머리말을 읽는 데 필요한 크기. 프레임은 늘 이보다 크다.</summary>
    protected const int HeaderSize = 7;

    private const int Step = 32;                // 이만큼의 프레임마다 자리를 적어 둔다
    private const int FirstWithin = 1 << 20;    // 앞의 태그를 건너뛰고 이 안에서 첫 프레임을 찾는다

    private readonly List<Mark> _marks = [];

    /// <summary>샘플레이트처럼 모든 프레임에서 같아야 하는 값. 첫 프레임을 찾기 전에는 -1.</summary>
    protected int Kind { get; private set; } = -1;

    /// <summary>프레임 머리말을 읽는다. 머리말이 아니면 false.</summary>
    /// <param name="kind"><see cref="Kind"/></param>
    /// <param name="size">머리말을 포함한 프레임의 크기</param>
    protected abstract bool ReadHeader(long at, out int kind, out int size, out int samples);

    /// <summary>적어 둔 자리 가운데 samples보다 뒤가 아닌 가장 가까운 것.</summary>
    public override Mark Before(long samples)
    {
        int low = 0, high = _marks.Count;
        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            if (_marks[middle].Samples <= samples) low = middle;
            else high = middle;
        }
        return _marks[low];
    }

    /// <summary>첫 프레임의 자리. 없으면 -1.</summary>
    protected long FindFirst()
    {
        long start = SkipTags(), at = Find(start, Math.Min(FileSize, start + FirstWithin), 3);
        if (at >= 0 && ReadHeader(at, out int kind, out _, out _)) Kind = kind;
        return at;
    }

    /// <summary>첫 프레임부터 파일 끝까지 센다.</summary>
    protected void Count(long at)
    {
        ReadSize = 1 << 18;
        for (int count = 0; at >= 0 && at < FileSize; count++)
        {
            ReadHeader(at, out _, out int size, out int samples);
            if (count % Step == 0) _marks.Add(new(at, Samples));
            Samples += samples;
            // 바로 이어지지 않으면 깨진 곳이거나 뒤에 태그가 붙어 있다. 크기가 틀리게 적혔을 수 있으므로 바로 뒤부터 찾는다
            at = IsFrame(at + size) || at + size == FileSize ? at + size : Find(at + 1, FileSize, 2);
        }
        Forget();
    }

    /// <summary>from부터 to 전까지에서, 프레임이 count개 이어지는(그 전에 파일이 끝나도 된다) 첫 자리를 찾는다. 없으면 -1.</summary>
    protected long Find(long from, long to, int count)
    {
        for (long at = from; at < to; )
        {
            var bytes = Peek(at, HeaderSize);
            if (bytes.Length < HeaderSize) break;
            int next = bytes.IndexOf((byte)0xFF);
            if (next < 0) at += bytes.Length;
            else if (next > 0) at += next;
            else if (IsLinked(at, count)) return at;
            else at++;
        }
        return -1;
    }

    private bool IsLinked(long at, int count)
    {
        int kind = Kind;
        for (; count > 0; count--)
        {
            if (!ReadHeader(at, out int own, out int size, out _) || kind >= 0 && own != kind || at + size > FileSize) return false;
            kind = own;
            at += size;
            if (at == FileSize) return true;
        }
        return true;
    }

    // 끝이 잘린 프레임은 소리가 나지 않으므로 치지 않는다
    private bool IsFrame(long at) => ReadHeader(at, out int kind, out int size, out _) && kind == Kind && at + size <= FileSize;
}
