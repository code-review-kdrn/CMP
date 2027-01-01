using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>
/// <see cref="FrameFile"/>을 Windows의 디코더로 풀어 float 소리로 돌려준다. Windows에 파일을 그대로 맡기면 옮길 자리를 어림해
/// 몇 초씩 어긋나므로, 옮길 때마다 그 자리의 프레임을 찾아 거기부터 새로 풀게 한다.
/// </summary>
public abstract class FrameStream : WaveStream
{
    private readonly FrameFile _file;
    private WaveStream? _sound;     // 지금 풀고 있는 소리. 아직 읽지 않았으면 null
    private long _frame;            // 다음에 읽을 위치
    private bool _moved;            // 다음에 읽을 때 _frame으로 옮겨야 하는지

    /// <param name="file">다 쓰면 함께 없앤다.</param>
    /// <param name="sound">옮기기 전까지 읽을, 처음부터 푸는 소리. 없으면 여기서도 프레임을 찾아 푼다.</param>
    protected FrameStream(FrameFile file, WaveStream? sound) => (_file, _sound) = (file, sound);

    /// <summary>길이를 직접 세었는지. 그러면 태그에서 읽은 길이보다 맞다.</summary>
    public virtual bool IsCounted => true;

    /// <summary>옮길 자리보다 이만큼 앞에서부터 풀어 버린다. 앞 프레임이 있어야 온전한 소리가 되는 형식에 필요하다.</summary>
    protected virtual int Lead => 0;

    /// <summary>실제 이동은 다음에 읽을 때 한다. 화면이 멈추지 않고, 손잡이를 끄는 동안 지나친 자리는 풀지 않는다.</summary>
    public override long Position
    {
        get => _frame * WaveFormat.BlockAlign;
        set { _frame = Math.Clamp(value, 0, Length) / WaveFormat.BlockAlign; _moved = true; }
    }

    public override TimeSpan TotalTime => _file.Duration;
    public override long Length => Frames(_file.Samples) * WaveFormat.BlockAlign;

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_moved || _sound is null)
        {
            _sound?.Dispose();
            _sound = null;
            _sound = OpenAt(_frame);
            _moved = false;
        }
        int read = _sound.Read(buffer, offset, count - count % WaveFormat.BlockAlign);
        _frame += read / WaveFormat.BlockAlign;
        return read;
    }

    /// <summary>프레임이 시작하는 자리부터 푼다.</summary>
    protected static WaveStream Decode(FrameFile file, long at) =>
        new StreamMediaFoundationReader(file.From(at), new() { RequestFloatOutput = true, SingleReaderObject = true });

    /// <summary>frame부터 이어서 읽을 수 있게 연다.</summary>
    protected virtual WaveStream OpenAt(long frame)
    {
        var mark = _file.Before(frame * _file.SampleRate / WaveFormat.SampleRate - Lead);
        var sound = Decode(_file, mark.At);
        try
        {
            var unused = new byte[1 << 16];
            for (long left = (frame - Frames(mark.Samples)) * WaveFormat.BlockAlign; left > 0; )
            {
                int read = sound.Read(unused, 0, (int)Math.Min(left, unused.Length));
                if (read == 0) break;
                left -= read;
            }
            return sound;
        }
        catch
        {
            sound.Dispose();
            throw;
        }
    }

    // 파일에 적힌 샘플레이트로 센 길이를 풀린 소리의 길이로 바꾼다. HE-AAC는 두 배로 풀리곤 한다
    private long Frames(long samples) => samples * WaveFormat.SampleRate / _file.SampleRate;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sound?.Dispose();
            _file.Dispose();
        }
        base.Dispose(disposing);
    }
}
