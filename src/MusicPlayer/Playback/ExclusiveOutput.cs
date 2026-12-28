using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MusicPlayer.Playback;

/// <summary>
/// WASAPI 독점 모드로 낸다. Windows의 믹서를 거치지 않고 곡의 샘플레이트 그대로 장치에 넘기며, 그동안 다른 프로그램은 그 장치로 소리를 낼 수 없다.
/// 그래서 소리를 내는 동안에만 장치를 연다. 여는 것은 재생 스레드가 하므로 <see cref="Play"/>는 바로 돌아오고, 열지 못하면 <see cref="Refused"/>로 알린다.
/// </summary>
internal sealed class ExclusiveOutput : IOutput
{
    // 버퍼 두 개를 번갈아 쓴다. 하나가 나는 동안 다음 것을 채워야 하므로, 느린 디스크나 네트워크 폴더를 읽어도 끊기지 않을 만큼 둔다
    private const long BufferTime = 100 * 10_000;       // 100ms
    private const int NotAligned = unchecked((int)0x88890019), Unsupported = unchecked((int)0x88890008), BadArgument = unchecked((int)0x80070057);

    private readonly ISampleProvider _source;
    private readonly string _deviceId;
    private readonly Task _after;
    private readonly SynchronizationContext? _creator = SynchronizationContext.Current;
    private readonly AutoResetEvent _wake = new(false);      // 장치가 다음 버퍼를 기다리거나, 그만두라고 했다

    private readonly Lock _lock = new();
    private Thread? _thread;
    private AudioClockClient? _clock;       // 장치가 열려 있을 때만
    private long _before;                   // 지금 장치를 열기 전까지 들려준 프레임
    private long _given;                    // 넘긴 프레임. 끝에 붙인 무음은 세지 않는다
    private volatile bool _wanted, _closing;
    private volatile float _level = 1;
    private float _applied;                 // 마지막으로 넘긴 샘플에 적용한 크기
    private float[] _samples = [];

    public event Action<IOutput, Exception?>? Stopped;

    /// <summary>독점 모드로 열려 소리가 나기 시작함 (만든 스레드에서 발생). 멈췄다가 다시 틀면 또 온다.</summary>
    public event Action<ExclusiveOutput>? Opened;

    /// <summary>독점 모드로 열 수 없음 (만든 스레드에서 발생).</summary>
    public event Action<ExclusiveOutput, Exception>? Refused;

    /// <param name="deviceId">낼 장치. 화면 스레드에서 얻은 MMDevice는 재생 스레드에서 쓸 수 없으므로 Id로 받는다.</param>
    /// <param name="after">앞 곡이 장치를 놓는 때. 그 뒤에 연다.</param>
    public ExclusiveOutput(ISampleProvider source, string deviceId, Task after) => (_source, _deviceId, _after) = (source, deviceId, after);

    public bool Playing => _wanted;
    public bool Sounding { get { lock (_lock) return _clock is not null; } }
    public double Drain => 0;           // 크기는 넘기는 샘플에 곱하므로, 다 줄인 다음 멈춰야 한다

    public long? Played
    {
        get
        {
            lock (_lock)
            {
                try { return Math.Min(_given, _before + Heard()); }
                catch (COMException) { return null; }       // 장치가 빠졌다. 곧 Stopped로 온다
            }
        }
    }

    // 지금 연 장치가 들려준 프레임
    private long Heard() => _clock is null ? 0 : (long)(_clock.AdjustedPosition * (double)_source.WaveFormat.SampleRate / _clock.Frequency);

    public void SetLevel(float level) => _level = level;

    public void Play()
    {
        lock (_lock)
        {
            if (_closing) return;
            _wanted = true;
            if (_thread is not null) return;        // 멈추는 중이었으면 스레드가 보고 다시 연다
            _thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.Highest };
            _thread.Start();
        }
    }

    public void Pause() => _wanted = false;

    public void WaitQuiet()
    {
        Thread? thread;
        lock (_lock) thread = _thread;
        thread?.Join(1000);
    }

    public void Dispose()
    {
        Thread? thread;
        lock (_lock)
        {
            _closing = true;
            _wanted = false;
            thread = _thread;
        }
        _wake.Set();
        thread?.Join();
    }

    // ------------------------------------------------------------ 재생 스레드

    private void Run()
    {
        uint index = 0;
        nint boost = AvSetMmThreadCharacteristics("Pro Audio", ref index);      // 다른 작업이 바빠도 제때 채우게. 안 되면 0이고 그대로 간다
        try
        {
            while (true)
            {
                while (!_after.Wait(10) && _wanted) { }
                lock (_lock)
                {
                    if (!_wanted) { _thread = null; return; }
                }
                if (PlayUntilStopped()) continue;
                lock (_lock) { _wanted = false; _thread = null; }
                return;
            }
        }
        finally { if (boost != 0) AvRevertMmThreadCharacteristics(boost); }
    }

    // 장치를 열고, 멈추라고 할 때까지 재생한 다음 놓는다. 곡이 끝났거나 오류가 났으면 알리고 false
    private bool PlayUntilStopped()
    {
        AudioClient client;
        ExclusiveFormat format;
        try { (client, format) = Open(); }
        catch (Exception e)     // 여기서 놓치면 프로그램이 끝난다. 무엇이든 공유 모드로 이어 가게 한다
        {
            Tell(() => Refused?.Invoke(this, e));
            return false;
        }

        bool ended = false, quiet = false;
        Exception? error = null;
        try
        {
            var render = client.AudioRenderClient;
            int frames = client.BufferSize, silent = 0;
            _applied = _level;
            if (!Fill(render, format, frames)) ended = true;
            lock (_lock) _clock = client.AudioClockClient;
            _wake.Reset();      // 지난번에 연 장치의 신호가 남아 있으면 자리가 나기 전에 채우게 된다
            client.Start();
            Tell(() => Opened?.Invoke(this));
            while (!_closing)
            {
                if (!_wake.WaitOne(1000)) { _ = client.CurrentPadding; continue; }      // 장치가 빠졌으면 여기서 오류가 난다
                if (_closing) break;
                // 멈추라고 했어도, 크기를 다 줄인 것이면 0까지 이어지는 한 번을 더 채운다
                if (!ended && silent == 0 && (_wanted || _level == 0 && _applied > 0)) ended = !Fill(render, format, frames);
                else if (silent > 0 && (silent > 2 || _before + Heard() >= _given)) { quiet = true; break; }
                else
                {
                    render.GetBuffer(frames);
                    render.ReleaseBuffer(frames, AudioClientBufferFlags.Silent);
                    silent++;
                }
            }
        }
        catch (Exception e) { error = e; }

        lock (_lock)
        {
            // 도중에 그만두었으면 넘겼어도 들리지 않은 소리가 있다
            try { _before = quiet ? _given : Math.Min(_given, _before + Heard()); }
            catch (COMException) { }
            _clock = null;
        }
        try { client.Stop(); } catch (COMException) { }
        client.Dispose();
        if (error is null && !ended) return !_closing;
        if (!_closing) Tell(() => Stopped?.Invoke(this, error));
        return false;
    }

    private (AudioClient, ExclusiveFormat) Open()
    {
        using var devices = new MMDeviceEnumerator();
        var device = devices.GetDevice(_deviceId);
        var client = device.AudioClient;
        try
        {
            foreach (var format in ExclusiveFormat.Supported(client, _source.WaveFormat).ToList())
            {
                long time = BufferTime;
                for (int tries = 0; tries < 2; tries++)
                {
                    try
                    {
                        client.Initialize(AudioClientShareMode.Exclusive, AudioClientStreamFlags.EventCallback, time, time, format, Guid.Empty);
                        client.SetEventHandle(_wake.SafeWaitHandle.DangerousGetHandle());
                        return (client, format);
                    }
                    catch (Exception e) when (e.HResult is NotAligned or Unsupported or BadArgument)
                    {
                        // 길이가 장치의 단위에 맞지 않으면 알려 준 길이로 다시 연다. 받는다고 하고 받지 않는 형식이면 다음 것으로 넘어간다
                        bool again = e.HResult == NotAligned;
                        if (again) time = (long)(10_000_000.0 * client.BufferSize / format.SampleRate + 0.5);
                        client.Dispose();
                        client = device.AudioClient;       // 한 번 실패한 것은 다시 쓸 수 없다
                        if (!again) break;
                    }
                }
            }
            throw new COMException(null, Unsupported);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    // 버퍼 하나를 채운다. 모자라면 나머지는 무음이고, 더 읽을 것이 없으면 false
    private unsafe bool Fill(AudioRenderClient render, ExclusiveFormat format, int frames)
    {
        int channels = _source.WaveFormat.Channels, count = frames * channels, read = 0;
        if (_samples.Length < count) _samples = new float[count];
        while (read < count && _source.Read(_samples, read, count - read) is > 0 and var got) read += got;
        Array.Clear(_samples, read, count - read);
        lock (_lock) _given += read / channels;

        // 크기가 계단처럼 바뀌어 잡음이 나지 않게 버퍼에 걸쳐 고르게 옮겨 간다. 1이면 샘플을 건드리지 않는다
        float from = _applied, to = _level;
        if (from != 1 || to != 1)
            for (int i = 0; i < count; i++) _samples[i] *= from + (to - from) * (i / channels + 1) / frames;
        _applied = to;

        format.Write(_samples.AsSpan(0, count), channels, (byte*)render.GetBuffer(frames));
        render.ReleaseBuffer(frames, AudioClientBufferFlags.None);
        return read == count;
    }

    private void Tell(Action action)
    {
        if (_creator is null) action();
        else _creator.Post(_ => action(), null);
    }

    [DllImport("avrt.dll", EntryPoint = "AvSetMmThreadCharacteristicsW", CharSet = CharSet.Unicode)] private static extern nint AvSetMmThreadCharacteristics(string task, ref uint index);
    [DllImport("avrt.dll")] private static extern bool AvRevertMmThreadCharacteristics(nint handle);
}
