using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using System.Runtime.InteropServices.WindowsRuntime;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using Windows.Media;
using Windows.Storage.Streams;

namespace MusicPlayer.Playback;

/// <summary>
/// Windows 미디어 컨트롤에 플레이어를 등록한다. 키보드·마우스·헤드셋의 미디어 키가 창이 뒤에 있어도 전달되고,
/// 음량 조절 화면에 지금 곡이 나온다. 여러 앱이 재생 중이면 Windows가 받을 앱을 고르므로,
/// 플레이어 창이 앞에 있을 때 누른 키는 Windows에 넘기지 않고 창에서 바로 처리한다.
/// </summary>
public sealed class MediaKeys
{
    private readonly Player _player;
    private readonly SystemMediaTransportControls _controls;
    private readonly SubclassProc _onMessage;       // GC 방지용 참조

    public MediaKeys(nint hwnd, Player player)
    {
        _player = player;
        _controls = SystemMediaTransportControlsInterop.GetForWindow(hwnd);
        _controls.IsPlayEnabled = _controls.IsPauseEnabled = _controls.IsStopEnabled = true;
        _controls.IsNextEnabled = _controls.IsPreviousEnabled = true;

        var ui = DispatcherQueue.GetForCurrentThread();
        _controls.ButtonPressed += (_, e) => { var button = e.Button; ui.TryEnqueue(() => Press(button)); };
        _onMessage = OnMessage;
        SetWindowSubclass(hwnd, _onMessage, 2, 0);
        player.TrackChanged += ShowTrack;
        player.StateChanged += ShowState;
        Languages.Changed += ShowTrack;     // 아티스트가 없는 곡에 쓰는 글자
        ShowTrack();
        ShowState();
    }

    public void Close() => _controls.IsEnabled = false;

    private void Press(SystemMediaTransportControlsButton button)
    {
        switch (button)
        {
            case SystemMediaTransportControlsButton.Play: if (!_player.IsPlaying) _player.Toggle(); break;
            case SystemMediaTransportControlsButton.Pause: if (_player.IsPlaying) _player.Toggle(); break;
            case SystemMediaTransportControlsButton.Stop: _player.Stop(); break;
            case SystemMediaTransportControlsButton.Next: _player.Next(); break;
            case SystemMediaTransportControlsButton.Previous: _player.Previous(); break;
        }
    }

    private nint OnMessage(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data)
    {
        const uint appCommand = 0x0319;     // WM_APPCOMMAND
        SystemMediaTransportControlsButton? button = msg != appCommand ? null : ((int)(l >> 16) & 0xFFF) switch
        {
            11 => SystemMediaTransportControlsButton.Next,
            12 => SystemMediaTransportControlsButton.Previous,
            13 => SystemMediaTransportControlsButton.Stop,
            14 => _player.IsPlaying ? SystemMediaTransportControlsButton.Pause : SystemMediaTransportControlsButton.Play,
            46 => SystemMediaTransportControlsButton.Play,
            47 => SystemMediaTransportControlsButton.Pause,
            _ => null,
        };
        if (button is null) return DefSubclassProc(hwnd, msg, w, l);
        Press(button.Value);
        return 1;       // 처리했으니 다른 앱에 넘기지 않는다
    }

    private void ShowState() =>
        _controls.PlaybackStatus = _player.IsPlaying ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;

    private async void ShowTrack()
    {
        Track? track = _player.Current;
        _controls.IsEnabled = track is not null;
        if (track is null) return;
        var art = await track.ReadArtAsync();
        // Windows가 다른 프로세스에서 읽으므로 복제할 수 있는 스트림이어야 한다
        InMemoryRandomAccessStream? picture = null;
        if (art is not null) await (picture = new()).WriteAsync(art.AsBuffer());
        if (track != _player.Current) return;       // 기다리는 사이 곡이 바뀜

        var display = _controls.DisplayUpdater;
        display.ClearAll();
        display.Type = MediaPlaybackType.Music;
        display.MusicProperties.Title = track.Title;
        display.MusicProperties.Artist = track.Artist;
        if (picture is not null) display.Thumbnail = RandomAccessStreamReference.CreateFromStream(picture);
        display.Update();
    }

    private delegate nint SubclassProc(nint hwnd, uint msg, nint w, nint l, nuint id, nuint data);

    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern nint DefSubclassProc(nint hwnd, uint msg, nint w, nint l);
}
