using System.Text.Json;
using MusicPlayer.Settings;

namespace MusicPlayer.Library;

/// <summary>이름을 붙여 저장해 둔 재생목록.</summary>
/// <param name="Files">음악 파일의 전체 경로. 재생 순서대로.</param>
public sealed record SavedPlaylist(string Name, List<string> Files);

/// <summary>저장해 둔 재생목록을 모두 담은 파일. 지금 듣는 재생목록은 여기가 아니라 <see cref="AppSettings.Files"/>에 있다.</summary>
public static class SavedPlaylists
{
    private static readonly string FilePath = AppSettings.PathOf("playlists.json");

    private sealed record Content(List<SavedPlaylist?>? Playlists);

    /// <summary>모두 읽는다. 파일이 있는데 열 수 없으면 예외를 내어, 빈 목록으로 덮어쓰는 일이 없게 한다.</summary>
    public static List<SavedPlaylist> Load()
    {
        if (!File.Exists(FilePath)) return [];
        string text = File.ReadAllText(FilePath);
        try
        {
            if (JsonSerializer.Deserialize<Content>(text)?.Playlists is { } saved) return [.. saved.OfType<SavedPlaylist>().Where(p => p is { Name: not null, Files: not null })];
        }
        catch (JsonException) { }
        File.Copy(FilePath, FilePath + ".bad", true);       // 깨진 파일은 새로 저장해도 되살려 볼 수 있게 남긴다
        return [];
    }

    /// <summary>모두 저장한다. 쓸 수 없으면 false.</summary>
    public static bool Save(List<SavedPlaylist> playlists) => AppSettings.Write(FilePath, JsonSerializer.Serialize(new Content([.. playlists])));
}
