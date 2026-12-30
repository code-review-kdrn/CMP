using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MusicPlayer.Playback;

/// <summary>다른 프로그램의 소리와 섞어 낸다. 장치의 샘플레이트와 다르면 Windows가 변환한다.</summary>
internal sealed class SharedOutput : IOutput
{
    private const int LatencyMs = 150;

    private readonly WasapiOut _output;
    private readonly AudioStreamVolume _stream;     // 이미 넘긴 소리까지 바로 작아지게, 샘플이 아니라 Windows의 출력 음량을 움직인다

    public event Action<IOutput, Exception?>? Stopped;

    public SharedOutput(ISampleProvider source, MMDevice device)
    {
        _output = new WasapiOut(device, AudioClientShareMode.Shared, true, LatencyMs);
        try
        {
            // 채널이 셋 이상이면 스피커의 자리를 적지 않은 형식을 Windows가 받지 않는다
            if (source.WaveFormat.Channels > 2) _output.Init(new WithSpeakers(source));
            else _output.Init(source);
            _stream = _output.AudioStreamVolume;
            _output.PlaybackStopped += (_, e) => Stopped?.Invoke(this, e.Exception);
        }
        catch
        {
            _output.Dispose();
            throw;
        }
    }

    public bool Playing => _output.PlaybackState == PlaybackState.Playing;
    public bool Sounding => true;
    public double Drain => 0.12;        // LatencyMs보다 조금 짧게

    public long? Played
    {
        get
        {
            // 스스로 멈춘 장치는 0을 돌려준다
            try { return _output.PlaybackState == PlaybackState.Stopped ? null : _output.GetPosition() / _output.OutputWaveFormat.BlockAlign; }
            catch (COMException) { return null; }       // 장치가 빠졌다. 곧 Stopped로 온다
        }
    }

    public void SetLevel(float level)
    {
        try { _stream.SetAllVolumes([.. Enumerable.Repeat(level, _stream.ChannelCount)]); }
        catch (COMException) { }        // 장치가 빠졌다. 재생이 끊긴 것은 Stopped로 알린다
    }

    public void Play() => _output.Play();
    public void Pause() => _output.Pause();
    public void WaitQuiet() { }         // 크기가 0이 된 것이 바로 들린다
    public void Dispose() => _output.Dispose();

    // 샘플은 그대로 넘기고 형식에 스피커의 자리만 적는다
    private sealed class WithSpeakers(ISampleProvider source) : IWaveProvider
    {
        private readonly SampleToWaveProvider _bytes = new(source);

        public WaveFormat WaveFormat { get; } = ExclusiveFormat.Shared(source.WaveFormat);
        public int Read(byte[] buffer, int offset, int count) => _bytes.Read(buffer, offset, count);
    }
}
