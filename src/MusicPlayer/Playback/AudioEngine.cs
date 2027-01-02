using System.Diagnostics;
using System.Runtime.InteropServices;
using MusicPlayer.Library;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>소리를 낼 곳.</summary>
/// <param name="Device">출력 장치의 Id. null이면 Windows의 기본 장치. 연결되어 있지 않은 동안에도 기본 장치를 쓴다.</param>
/// <param name="Exclusive">독점 모드로 낸다. 열 수 없는 곡은 공유 모드로 낸다.</param>
public readonly record struct OutputChoice(string? Device, bool Exclusive);

/// <summary>파일 하나를 고른 출력 장치로 재생한다. 지금 스피커에서 나는 위치의 소리를 스펙트럼과 채널별 크기로도 돌려준다.</summary>
public sealed class AudioEngine : ISampleProvider, IDisposable
{
    private const int DeviceLost = unchecked((int)0x88890004);      // AUDCLNT_E_DEVICE_INVALIDATED
    private const int DeviceInUse = unchecked((int)0x8889000A);     // AUDCLNT_E_DEVICE_IN_USE
    private const double LevelSeconds = 0.03;       // 채널별 크기를 재는 구간
    private const double AverageSeconds = 0.05;     // 아날로그 미터의 평균을 재는 구간. 20Hz 한 번의 길이라 낮은 음에서도 값이 떨리지 않는다

    private const double FadeSeconds = 0.5, QuickFadeSeconds = 0.25;

    private readonly object _lock = new();
    private readonly WaveStream _reader;
    private readonly ISampleProvider _source;
    private readonly Task _after;
    private readonly TaskCompletionSource _gone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private OutputChoice _choice;
    private bool _refused;          // 이 곡은 독점 모드로 열 수 없어 공유 모드로 낸다
    private string _deviceId = "";
    private IOutput _output;
    private bool _playing;          // 멈추라고 하기 전까지 true. 장치를 옮긴 뒤 이어서 재생할지 정한다
    private readonly SpectrumAnalyzer _analyzer;
    private readonly ChannelMeter _meter = new();
    // 최근 소리. 음량 적용 전. 모두 합친 것과, 앞의 두 채널 따로
    private readonly float[] _ring = new float[1 << 16], _left = new float[1 << 16], _right = new float[1 << 16];
    private long _written;          // 출력 장치에 넘긴 프레임 수. 장치를 옮겨도 이어서 센다
    private long _outputStart;      // 지금 장치에 처음 넘긴 프레임
    private long _played;           // 지금까지 들린 프레임 수
    private long _metered;          // ReadMeter가 가장 큰 샘플을 어디까지 찾아보았는지
    private TimeSpan _readTime;     // 마지막으로 넘긴 프레임의 곡 안 위치
    private TimeSpan? _seekTarget;  // 이동 직후, 새 위치의 소리가 나올 때까지 보여줄 위치
    private long _seekMark;
    private bool _finished;
    private volatile float _volume = 1;

    // 페이드
    private readonly object _fadeLock = new();      // _output을 멈추고 트는 것과 없애는 것도 이 잠금 안에서 한다
    private double _level = 1, _levelWanted = 1;
    private bool _fading, _leaving, _quick, _disposed;
    private bool _released;         // 더는 쓰지 않는다. 뒤에서 정리하는 동안 늦게 온 알림을 버린다

    /// <summary>곡이 끝까지 재생됨 (만든 스레드에서 발생).</summary>
    public event Action? Ended;

    /// <summary>재생이 끊기고 이어 갈 출력 장치도 없음 (만든 스레드에서 발생).</summary>
    public event Action<Exception>? Failed;

    /// <summary>독점 모드로 열 수 없어 공유 모드로 재생함. 오류는 그 이유 (만든 스레드에서 발생).</summary>
    public event Action<Exception>? Shared;

    /// <summary>독점 모드로 소리를 내기 시작했거나(true), 공유 모드로 바뀜(false) (만든 스레드에서 발생).</summary>
    public event Action<bool>? ExclusiveChanged;

    /// <summary>독점 모드로 낼 것인지. 아직 열지 않았으면 열 수 있을지는 모른다.</summary>
    public bool WantsExclusive => _output is ExclusiveOutput;
    /// <summary>지금 독점 모드로 장치를 쥐고 있는지.</summary>
    public bool IsExclusive => _output is ExclusiveOutput { Sounding: true };

    /// <summary>파일과 장치를 뒤에서 연다. 수십 ms가 걸려, 화면 스레드에서 열면 곡이 바뀔 때마다 화면이 멈칫한다.</summary>
    /// <param name="after">앞서 재생하던 곡이 소리를 다 줄이고 사라지는 때. 독점 모드에서는 그 뒤에 소리를 낸다.</param>
    /// <param name="cancel">그사이 다른 곡으로 넘어갔으면 장치를 열지 않고 그만둔다.</param>
    public static Task<AudioEngine> OpenAsync(string path, OutputChoice choice, Task after, CancellationToken cancel)
    {
        var creator = SynchronizationContext.Current;
        return Task.Run(() =>
        {
            // 출력은 만들어질 때의 스레드로 알림을 보낸다. 부른 스레드에서 만든 것처럼 해 둔다
            var before = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(creator);
            try { return new AudioEngine(path, choice, after, cancel); }
            finally { SynchronizationContext.SetSynchronizationContext(before); }
        }, cancel);
    }

    private AudioEngine(string path, OutputChoice choice, Task after, CancellationToken cancel)
    {
        (_choice, _after) = (choice, after);
        _reader = SoundFile.Open(path);
        try
        {
            _source = _reader.ToSampleProvider();
            _analyzer = new SpectrumAnalyzer(WaveFormat.SampleRate);
            cancel.ThrowIfCancellationRequested();
            _output = Open(OutputDevices.Find(choice.Device));
        }
        catch
        {
            _reader.Dispose();
            throw;
        }
    }

    private IOutput Open(MMDevice device)
    {
        IOutput output;
        if (_choice.Exclusive && !_refused)
        {
            var exclusive = new ExclusiveOutput(this, device.ID, _after);
            exclusive.Refused += OnRefused;
            exclusive.Opened += sender => { if (sender == _output) ExclusiveChanged?.Invoke(true); };
            output = exclusive;
        }
        else
        {
            try { output = new SharedOutput(this, device); }
            catch (COMException e) when (e.HResult == DeviceInUse && !_after.IsCompleted)
            {
                // 독점 모드를 막 껐다. 작아지고 있는 앞 곡이 장치를 놓을 때까지 잠깐 기다린다
                _after.Wait(1000);
                output = new SharedOutput(this, device);
            }
        }
        output.Stopped += OnStopped;
        _deviceId = device.ID;
        return output;
    }

    /// <summary>쓸 출력 장치가 바뀌었으면 듣던 곳부터 그 장치로 이어 간다. 옮기지 못하면 쓰던 장치에 그대로 둔다.</summary>
    public void FollowDevice()
    {
        bool exclusive = _output is ExclusiveOutput;
        if (Move(false) is { } error && exclusive) Failed?.Invoke(error);      // 독점 모드는 먼저 놓고 옮기므로 돌아갈 곳이 없다
    }

    /// <summary>출력 장치나 독점 모드를 바꾸고, 듣던 곳부터 이어 간다.</summary>
    public void Use(OutputChoice choice)
    {
        (_choice, _refused) = (choice, false);
        if (Move(true) is { } error) Failed?.Invoke(error);
    }

    /// <param name="reopen">true면 같은 장치라도 새로 연다.</param>
    /// <returns>남은 장치가 없거나 열 수 없으면 그 오류. 옮겼으면 null.</returns>
    private Exception? Move(bool reopen)
    {
        IOutput output;
        try
        {
            var device = OutputDevices.Find(_choice.Device);
            if (!reopen && device.ID == _deviceId) return null;
            if (device.ID != _deviceId) _refused = false;
            // 독점 모드로 쥐고 있으면 같은 장치를 다시 열 수 없다. 놓은 뒤에도 들려준 위치는 남아 있다
            if (_output is ExclusiveOutput) lock (_fadeLock) _output.Dispose();
            output = Open(device);
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidOperationException
                                    or ArgumentException or NotSupportedException)
        {
            return e;
        }
        lock (_fadeLock)
        {
            var at = Position;
            _output.Stopped -= OnStopped;
            _output.Dispose();
            _output = output;
            // 전 장치에 넘겼지만 아직 들리지 않은 소리는 버려졌으므로, 들리던 위치로 되돌려 다시 넘긴다
            Seek(at);
            _outputStart = _played = _written;
            SetLevel(_level);
            if (_playing) _output.Play();
        }
        if (!WantsExclusive) ExclusiveChanged?.Invoke(false);
        return null;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;
    public TimeSpan Duration => _reader.TotalTime;
    /// <summary>열면서 실제 소리로 센 길이. 파일에 적힌 길이를 그대로 쓰는 형식이면 null.</summary>
    public TimeSpan? CountedDuration => _reader is FrameStream { IsCounted: true } ? Duration : null;

    /// <summary>0~1. 귀에 고르게 들리도록 제곱해서 적용한다.</summary>
    public double Volume { set => _volume = (float)(value * value); }

    /// <param name="fade">true면 소리가 서서히 커진다. 작아지던 중이면 그 크기에서 다시 커진다.</param>
    public void Play(bool fade)
    {
        lock (_fadeLock)
        {
            if (fade && !_output.Playing && !_fading) SetLevel(0);
            FadeTo(1, fade);
            _playing = true;
            _output.Play();
        }
    }

    /// <param name="fade">true면 소리가 서서히 작아진 다음 멈춘다.</param>
    public void Pause(bool fade)
    {
        lock (_fadeLock)
        {
            _playing = false;
            if (!_output.Playing) return;
            if (fade) FadeTo(0, true);
            else _output.Pause();
        }
    }

    /// <summary>소리가 서서히 작아진 다음 스스로 정리한다. 부른 뒤에는 쓰지 않는다.</summary>
    /// <param name="quick">다음 곡이 기다리고 있으니 빨리 줄인다.</param>
    /// <returns>다 정리하고 장치를 놓는 때</returns>
    public Task FadeAway(bool quick)
    {
        _output.Stopped -= OnStopped;
        lock (_fadeLock)
        {
            (_leaving, _quick) = (true, quick);
            FadeTo(0, true);
        }
        return _gone.Task;
    }

    private void FadeTo(double level, bool smooth)
    {
        _levelWanted = level;
        if (!smooth) SetLevel(level);
        else if (!_fading)
        {
            _fading = true;
            new Thread(Fade) { IsBackground = true }.Start();       // 화면이 바빠도 소리가 고르게 변하도록 따로 돈다
        }
    }

    private void Fade()
    {
        var clock = Stopwatch.StartNew();
        double last = 0;
        while (true)
        {
            Thread.Sleep(5);
            lock (_fadeLock)
            {
                if (_disposed) return;
                double now = clock.Elapsed.TotalSeconds, length = _quick ? QuickFadeSeconds : FadeSeconds, step = (now - last) / length;
                last = now;
                if (!_output.Sounding)
                {
                    if (_levelWanted > 0) continue;     // 장치가 열린 다음부터 키운다
                    step = 1;                           // 들리는 것이 없으니 줄일 것도 없다
                }
                SetLevel(_level + Math.Clamp(_levelWanted - _level, -step, step));
                if (_levelWanted == 0 && _level * length <= _output.Drain) _output.Pause();       // 이미 넘긴 소리가 나는 동안 마저 작아진다
                if (_level != _levelWanted) continue;
                _fading = false;
                if (_leaving) { _output.WaitQuiet(); Dispose(); }
                return;
            }
        }
    }

    // 음량과 같은 방식으로 제곱해서, 귀에 고르게 변하는 것으로 들리게 한다
    private void SetLevel(double level)
    {
        _level = level;
        _output.SetLevel((float)(level * level));
    }

    public TimeSpan Position
    {
        get
        {
            long played = Played;
            lock (_lock)
            {
                if (_seekTarget is { } target)
                {
                    if (played <= _seekMark) return target;
                    _seekTarget = null;
                }
                var p = _readTime - TimeSpan.FromSeconds((double)(_written - played) / WaveFormat.SampleRate);
                return p > TimeSpan.Zero ? p : TimeSpan.Zero;
            }
        }
    }

    /// <summary>재생 위치를 옮긴다. 곡의 끝으로 옮기면 다 재생한 것으로 친다.</summary>
    public void Seek(TimeSpan position)
    {
        lock (_lock)
        {
            _finished = position >= Duration;
            if (!_finished) _reader.CurrentTime = position;     // 끝 위치로는 옮길 수 없다 (읽을 때 오류)
            _seekTarget = position;
            _seekMark = _written;
        }
    }

    /// <summary>지금 들리는 순간의 스펙트럼을 막대 높이(0~1)로 채운다.</summary>
    public void ReadSpectrum(Span<float> bars)
    {
        var window = _analyzer.Window;
        long start = Played - window.Length / 2;    // 들리는 순간이 분석 구간의 가운데에 오게
        lock (_lock)
        {
            // 남아 있는 구간만 통째로 옮긴다. 재생 스레드도 이 잠금을 기다리므로 빨리 끝내야 한다
            long from = Math.Max(start, Math.Max(0, _written - _ring.Length)), to = Math.Min(start + window.Length, _written);
            Array.Clear(window);
            for (long at = from; at < to;)
            {
                int begin = (int)(at & (_ring.Length - 1)), count = (int)Math.Min(to - at, _ring.Length - begin);
                Array.Copy(_ring, begin, window, at - start, count);
                at += count;
            }
        }
        _analyzer.Analyze(bars);
    }

    /// <summary>지금 들리는 순간의 왼쪽과 오른쪽 채널 밝기(0~1). <see cref="ChannelMeter"/> 참고.</summary>
    public (double Left, double Right) ReadLevels()
    {
        int count = (int)(WaveFormat.SampleRate * LevelSeconds);
        long start = Played - count / 2;
        double left = 0, right = 0;
        lock (_lock)
        {
            for (long at = start; at < start + count; at++)
            {
                if (!Kept(at)) continue;
                float l = _left[at & (_left.Length - 1)], r = _right[at & (_right.Length - 1)];
                left += l * l;
                right += r * r;
            }
        }
        return _meter.Measure(left / count, right / count);
    }

    /// <summary>지금 들리는 순간이 가운데에 오는 파형. <see cref="ISoundSource.ReadWave"/> 참고.</summary>
    public void ReadWave(Span<float> left, Span<float> right)
    {
        int step = Math.Max(1, (int)Math.Round(WaveFormat.SampleRate / 48000.0));
        long length = (long)left.Length * step, start = Played - length / 2;
        lock (_lock)
        {
            start = Math.Min(start, _written - length);     // 아직 읽지 않은 소리가 모자라면 조금 앞의 것을 보여준다
            for (int i = 0; i < left.Length; i++)
            {
                float l = 0, r = 0;
                for (long at = start + (long)i * step, end = at + step; at < end; at++)
                {
                    if (!Kept(at)) continue;
                    l += _left[at & (_left.Length - 1)];
                    r += _right[at & (_right.Length - 1)];
                }
                (left[i], right[i]) = (l / step, r / step);
            }
        }
    }

    /// <summary>왼쪽과 오른쪽 채널의 실제 크기. 평균은 지금 들리는 순간의 앞뒤에서, 가장 큰 샘플은 지난번에 읽은 뒤로 들린 모든 소리에서 찾는다.</summary>
    public (SoundLevel Left, SoundLevel Right) ReadMeter()
    {
        int count = (int)(WaveFormat.SampleRate * AverageSeconds);
        long now = Played, start = now - count / 2;
        long from = Math.Clamp(_metered, now - _left.Length / 4, now);      // 한동안 읽지 않았으면 최근 것만 본다
        _metered = now;
        double left = 0, right = 0;
        float leftTop = 0, rightTop = 0;
        lock (_lock)
        {
            for (long at = start; at < start + count; at++)
            {
                if (!Kept(at)) continue;
                float l = _left[at & (_left.Length - 1)], r = _right[at & (_right.Length - 1)];
                left += l * l;
                right += r * r;
            }
            for (long at = from; at < now; at++)
            {
                if (!Kept(at)) continue;
                leftTop = Math.Max(leftTop, Math.Abs(_left[at & (_left.Length - 1)]));
                rightTop = Math.Max(rightTop, Math.Abs(_right[at & (_right.Length - 1)]));
            }
        }
        return (new(Math.Sqrt(left / count), leftTop), new(Math.Sqrt(right / count), rightTop));
    }

    // 그 프레임의 소리가 아직 남아 있는지
    private bool Kept(long frame) => frame >= 0 && frame < _written && frame >= _written - _ring.Length;

    // 장치가 스스로 멈췄거나 빠져서 알 수 없으면 마지막 값을 쓴다
    private long Played => _output.Played is { } played ? _played = _outputStart + played : _played;

    // 재생 스레드가 소리를 가져가는 곳
    int ISampleProvider.Read(float[] buffer, int offset, int count)
    {
        lock (_lock)
        {
            int read = _finished ? 0 : _source.Read(buffer, offset, count);
            if (read == 0) { _finished = true; return 0; }
            int channels = WaveFormat.Channels;
            float volume = _volume;
            for (int i = 0; i + channels <= read; i += channels)
            {
                float sum = 0, left = buffer[offset + i], right = channels > 1 ? buffer[offset + i + 1] : left;
                for (int c = 0; c < channels; c++)
                {
                    sum += buffer[offset + i + c];
                    buffer[offset + i + c] *= volume;
                }
                long at = _written++ & (_ring.Length - 1);
                (_ring[at], _left[at], _right[at]) = (sum / channels, left, right);
            }
            _readTime = _reader.CurrentTime;
            return read;
        }
    }

    private void OnStopped(IOutput sender, Exception? error)
    {
        if (sender != _output) return;      // 장치를 옮기기 직전에 전 장치가 보낸 것
        if (error is null)
        {
            if (_finished) Ended?.Invoke();
            else if (_playing && sender is ExclusiveOutput) sender.Play();      // 끝나는 순간에 앞으로 되돌렸다
        }
        // 쓰던 장치가 빠졌거나 설정이 바뀌었으면, 지금 쓸 수 있는 장치를 새로 열어 이어 간다
        else if (error.HResult != DeviceLost) Failed?.Invoke(error);
        else if (Move(true) is { } moving) Failed?.Invoke(moving);
    }

    private void OnRefused(ExclusiveOutput sender, Exception error)
    {
        if (sender != _output || _released || _leaving) return;
        _refused = true;
        if (Move(true) is { } moving) Failed?.Invoke(moving);
        else Shared?.Invoke(error);
    }

    /// <summary>소리를 바로 끊고 뒤에서 정리한다. 장치가 멎기를 기다리느라 화면이 멈칫하지 않는다. 부른 뒤에는 쓰지 않는다.</summary>
    /// <returns>다 정리하고 장치를 놓는 때</returns>
    public Task Release()
    {
        _released = true;
        _output.Stopped -= OnStopped;
        _ = Task.Run(Dispose);
        return _gone.Task;
    }

    public void Dispose()
    {
        _output.Stopped -= OnStopped;
        lock (_fadeLock)
        {
            if (_disposed) return;
            _disposed = true;
            try { _output.Dispose(); }
            finally
            {
                _reader.Dispose();
                _gone.SetResult();      // 정리하다 오류가 나도 다음 곡이 기다리다 멎지 않게 한다
            }
        }
    }
}
