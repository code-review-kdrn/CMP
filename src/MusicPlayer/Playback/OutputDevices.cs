using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace MusicPlayer.Playback;

/// <summary>출력 장치 하나. 연결되어 있지 않을 때도 이름을 보여줄 수 있게 함께 저장한다.</summary>
/// <param name="Id">Windows가 붙인 이름. 다시 연결해도 같다.</param>
public sealed record OutputDevice(string Id, string Name);

/// <summary>소리를 낼 장치를 찾고, 기본 장치나 연결된 장치가 바뀌면 알린다.</summary>
public sealed class OutputDevices : IMMNotificationClient, IDisposable
{
    private readonly MMDeviceEnumerator _devices = new();
    private readonly SynchronizationContext? _thread = SynchronizationContext.Current;

    /// <summary>기본 출력 장치가 바뀌었거나, 장치가 연결되거나 빠짐 (만든 스레드에서 발생).</summary>
    public event Action? Changed;

    /// <summary><see cref="List"/>가 바뀌었을 수 있음 (만든 스레드에서 발생).</summary>
    public static event Action? ListChanged;

    public OutputDevices() => _devices.RegisterEndpointNotificationCallback(this);

    /// <summary>쓸 출력 장치. 없으면 COMException.</summary>
    /// <param name="id">고른 장치. null이거나 지금 연결되어 있지 않으면 Windows의 기본 장치를 돌려준다.</param>
    public static MMDevice Find(string? id)
    {
        using var devices = new MMDeviceEnumerator();       // 만든 스레드에서만 쓸 수 있는데, 곡을 여는 것은 뒤에서 한다
        if (id is not null)
        {
            try
            {
                var device = devices.GetDevice(id);
                if (device.State == DeviceState.Active) return device;
            }
            catch (Exception e) when (e is COMException or ArgumentException) { }       // 이 PC에 없던 장치
        }
        return devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
    }

    /// <summary>지금 연결된 출력 장치.</summary>
    public static List<OutputDevice> List()
    {
        try
        {
            using var devices = new MMDeviceEnumerator();
            return [.. devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).Select(d => new OutputDevice(d.ID, d.FriendlyName))];
        }
        catch (COMException) { return []; }     // 읽는 사이에 빠졌거나 Windows의 오디오 서비스가 멈췄다
    }

    // Windows의 오디오 스레드에서 온다. 여기서 장치를 다루면 멎을 수 있으므로 넘기기만 한다
    private void Tell()
    {
        if (_thread is null) Announce();
        else _thread.Post(_ => Announce(), null);

        void Announce()
        {
            Changed?.Invoke();
            ListChanged?.Invoke();
        }
    }

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow == DataFlow.Render && role == Role.Console) Tell();
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState) => Tell();
    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId) { }
    void IMMNotificationClient.OnDeviceRemoved(string deviceId) { }
    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        _devices.UnregisterEndpointNotificationCallback(this);
        _devices.Dispose();
    }
}
