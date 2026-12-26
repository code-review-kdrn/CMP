using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace MusicPlayer.Playback;

/// <summary>Windows의 기본 출력 장치를 알아내고, 바뀌면 알린다.</summary>
public sealed class OutputDevices : IMMNotificationClient, IDisposable
{
    private readonly MMDeviceEnumerator _devices = new();
    private readonly SynchronizationContext? _thread = SynchronizationContext.Current;

    /// <summary>기본 출력 장치가 바뀌었거나 없어짐 (만든 스레드에서 발생).</summary>
    public event Action? DefaultChanged;

    public OutputDevices() => _devices.RegisterEndpointNotificationCallback(this);

    /// <summary>지금의 기본 출력 장치. 없으면 COMException.</summary>
    public MMDevice Default => _devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);

    // Windows의 오디오 스레드에서 온다. 여기서 장치를 다루면 멎을 수 있으므로 넘기기만 한다
    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow != DataFlow.Render || role != Role.Console) return;
        if (_thread is null) DefaultChanged?.Invoke();
        else _thread.Post(_ => DefaultChanged?.Invoke(), null);
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState) { }
    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) { }
    void IMMNotificationClient.OnDeviceRemoved(string deviceId) { }
    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        _devices.UnregisterEndpointNotificationCallback(this);
        _devices.Dispose();
    }
}
