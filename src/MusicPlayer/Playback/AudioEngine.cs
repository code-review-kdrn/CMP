using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>파일 하나를 Windows의 기본 출력 장치로 재생한다. 지금 스피커에서 나는 위치의 소리를 스펙트럼과 채널별 크기로도 돌려준다.</summary>
public sealed class AudioEngine : ISampleProvider, IDisposable
{
    private const int LatencyMs = 150;
    private const int DeviceLost = unchecked((int)0x88890004);      // AUDCLNT_E_DEVICE_INVALIDATED
    private const double LevelSeconds = 0.03;       // 채널별 크기를 재는 구간

    private const double FadeSeconds = 0.5;
    private const double DrainSeconds = 0.12;       // 멈춘 뒤에도 이미 넘긴 소리(LatencyMs)는 마저 나므로, 페이드가 이만큼 남았을 때 먼저 멈춘다

    private readonly object _lock = new();
    private readonly WaveStream _reader;
    private readonly ISampleProvider _source;
    private readonly OutputDevices _devices;
    private string _deviceId = "";
    private WasapiOut _output;
    private bool _playing;          // 멈추라고 하기 전까지 true. 장치를 옮긴 뒤 이어서 재생할지 정한다
    private readonly SpectrumAnalyzer _analyzer;
    private readonly ChannelMeter _meter = new();
    // 최근 소리. 음량 적용 전. 모두 합친 것과, 앞의 두 채널 따로
    private readonly float[] _ring = new float[1 << 16], _left = new float[1 << 16], _right = new float[1 << 16];
    private long _written;          // 출력 장치에 넘긴 프레임 수. 장치를 옮겨도 이어서 센다
    private long _outputStart;      // 지금 장치에 처음 넘긴 프레임
    private long _played;           // 지금까지 들린 프레임 수
    private TimeSpan _readTime;     // 마지막으로 넘긴 프레임의 곡 안 위치
    private TimeSpan? _seekTarget;  // 이동 직후, 새 위치의 소리가 나올 때까지 보여줄 위치
    private long _seekMark;
    private bool _finished;
    private volatile float _volume = 1;

    // 페이드. 이미 출력 장치에 넘긴 소리까지 바로 작아지게, 넘기기 전이 아니라 Windows의 출력 음량을 움직인다
    private readonly object _fadeLock = new();      // _output을 멈추고 트는 것과 없애는 것도 이 잠금 안에서 한다
    private AudioStreamVolume _stream;
    private double _level = 1, _levelWanted = 1;
    private bool _fading, _leaving, _disposed;

    /// <summary>곡이 끝까지 재생됨 (만든 스레드에서 발생).</summary>
    public event Action? Ended;

    /// <summary>재생이 끊기고 이어 갈 출력 장치도 없음 (만든 스레드에서 발생).</summary>
    public event Action<Exception>? Failed;

    public AudioEngine(string path, OutputDevices devices)
    {
        _devices = devices;
        _reader = OggStream.IsOgg(path) ? OggStream.Open(path) : new MediaFoundationReader(path, new() { RequestFloatOutput = true });
        try
        {
            _source = _reader.ToSampleProvider();
            _analyzer = new SpectrumAnalyzer(WaveFormat.SampleRate);
            (_output, _stream) = Open(devices.Default);
        }
        catch
        {
            _reader.Dispose();
            throw;
        }
    }

    private (WasapiOut, AudioStreamVolume) Open(MMDevice device)
    {
        var output = new WasapiOut(device, AudioClientShareMode.Shared, true, LatencyMs);
        try
        {
            output.Init(this);
            var stream = output.AudioStreamVolume;
            output.PlaybackStopped += OnStopped;
            _deviceId = device.ID;
            return (output, stream);
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    /// <summary>기본 출력 장치가 바뀌었으면 듣던 곳부터 그 장치로 이어 간다. 옮기지 못하면 쓰던 장치에 그대로 둔다.</summary>
    public void FollowDevice() => MoveToDefault(false);

    /// <param name="reopen">true면 같은 장치라도 새로 연다.</param>
    /// <returns>남은 장치가 없거나 열 수 없으면 false.</returns>
    private bool MoveToDefault(bool reopen)
    {
        WasapiOut output;
        AudioStreamVolume stream;
        try
        {
            var device = _devices.Default;
            if (!reopen && device.ID == _deviceId) return true;
            (output, stream) = Open(device);
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidOperationException
                                    or ArgumentException or NotSupportedException)
        {
            return false;
        }
        lock (_fadeLock)
        {
            var at = Position;
            _output.PlaybackStopped -= OnStopped;
            _output.Dispose();
            (_output, _stream) = (output, stream);
            // 전 장치에 넘겼지만 아직 들리지 않은 소리는 버려졌으므로, 들리던 위치로 되돌려 다시 넘긴다
            Seek(at);
            _outputStart = _played = _written;
            SetLevel(_level);
            if (_playing) _output.Play();
        }
        return true;
    }

    public WaveFormat WaveFormat => _source.WaveFormat;
    public TimeSpan Duration => _reader.TotalTime;

    /// <summary>0~1. 귀에 고르게 들리도록 제곱해서 적용한다.</summary>
    public double Volume { set => _volume = (float)(value * value); }

    /// <param name="fade">true면 소리가 서서히 커진다. 작아지던 중이면 그 크기에서 다시 커진다.</param>
    public void Play(bool fade)
    {
        lock (_fadeLock)
        {
            if (fade && _output.PlaybackState != PlaybackState.Playing && !_fading) SetLevel(0);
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
            if (_output.PlaybackState != PlaybackState.Playing) return;
            if (fade) FadeTo(0, true);
            else _output.Pause();
        }
    }

    /// <summary>소리가 서서히 작아진 다음 스스로 정리한다. 부른 뒤에는 쓰지 않는다.</summary>
    public void FadeAway()
    {
        _output.PlaybackStopped -= OnStopped;
        lock (_fadeLock)
        {
            _leaving = true;
            FadeTo(0, true);
        }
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
                double now = clock.Elapsed.TotalSeconds, step = (now - last) / FadeSeconds;
                last = now;
                SetLevel(_level + Math.Clamp(_levelWanted - _level, -step, step));
                if (_levelWanted == 0 && _level * FadeSeconds <= DrainSeconds) _output.Pause();
                if (_level != _levelWanted) continue;
                _fading = false;
                if (_leaving) Dispose();
                return;
            }
        }
    }

    // 음량과 같은 방식으로 제곱해서, 귀에 고르게 변하는 것으로 들리게 한다
    private void SetLevel(double level)
    {
        _level = level;
        try { _stream.SetAllVolumes([.. Enumerable.Repeat((float)(level * level), _stream.ChannelCount)]); }
        catch (COMException) { }        // 장치가 빠졌다. 재생이 끊긴 것은 Failed로 알린다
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

    // 그 프레임의 소리가 아직 남아 있는지
    private bool Kept(long frame) => frame >= 0 && frame < _written && frame >= _written - _ring.Length;

    private long Played
    {
        get
        {
            try
            {
                // 스스로 멈춘 장치는 0을 돌려주므로 마지막 값을 쓴다
                if (_output.PlaybackState != PlaybackState.Stopped)
                    _played = _outputStart + _output.GetPosition() / _output.OutputWaveFormat.BlockAlign;
            }
            catch (COMException) { }        // 장치가 빠졌다. 곧 OnStopped로 온다
            return _played;
        }
    }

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

    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        if (sender != _output) return;      // 장치를 옮기기 직전에 전 장치가 보낸 것
        if (e.Exception is null)
        {
            if (_finished) Ended?.Invoke();
        }
        // 쓰던 장치가 빠졌거나 설정이 바뀌었으면, 지금의 기본 장치를 새로 열어 이어 간다
        else if (e.Exception.HResult != DeviceLost || !MoveToDefault(true)) Failed?.Invoke(e.Exception);
    }

    public void Dispose()
    {
        _output.PlaybackStopped -= OnStopped;
        lock (_fadeLock)
        {
            if (_disposed) return;
            _disposed = true;
            _output.Dispose();
            _reader.Dispose();
        }
    }
}
