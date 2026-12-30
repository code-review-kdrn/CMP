using System.Text.Json;
using MusicPlayer.Settings;

namespace MusicPlayer.Library;

/// <summary>
/// 지금 듣는 재생목록과 저장된 재생목록에 있는 곡들의 정보를 저장해 두는 파일. 켤 때 음악 파일을 모두 다시 읽지 않고 목록을 바로 보여주려고 쓴다.
/// 목록과 순서는 <see cref="AppSettings.Files"/>가 정하므로, 이 파일은 없어지거나 깨져도 음악 파일에서 다시 만들어진다.
/// </summary>
public static class SongCache
{
    // 태그를 읽는 방법이 바뀌면 올린다. 그러면 켤 때 모두 새로 읽느라 기다리게 되므로, 읽는 것이 늘기만 하면
    // 올리지 않고 SongInfo.IsStale이 덜 읽은 곡을 가려 뒤에서 채우게 한다
    private const int Version = 1;
    private static readonly string FilePath = AppSettings.PathOf("songs.json");
    private static Task s_saving = Task.CompletedTask;

    private sealed record Content(int Version, List<SongInfo> Songs);

    /// <summary>저장된 곡 정보를 파일 경로로 찾을 수 있게 돌려준다. 없거나 깨졌으면 비어 있다.</summary>
    public static Dictionary<string, SongInfo> Load()
    {
        var songs = new Dictionary<string, SongInfo>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (JsonSerializer.Deserialize<Content>(File.ReadAllText(FilePath)) is { Version: Version, Songs: { } saved }
                && saved.TrueForAll(s => s is { Path: not null, Title: not null }))
                foreach (var song in saved) songs[song.Path] = song;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException) { songs.Clear(); }
        return songs;
    }

    /// <summary>이 곡들의 정보를 뒤에서 저장한다. 잇달아 불러도 차례대로 쓴다. UI 스레드에서만 부른다.</summary>
    public static void Save(List<SongInfo> songs)
    {
        s_saving = s_saving.ContinueWith(_ => AppSettings.Write(FilePath, JsonSerializer.Serialize(new Content(Version, songs))), TaskScheduler.Default);
    }
}
