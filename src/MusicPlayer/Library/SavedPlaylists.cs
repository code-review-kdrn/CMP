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
        var playlists = FromJson(File.ReadAllText(FilePath), out bool damaged);
        if (damaged) File.Copy(FilePath, FilePath + ".bad", true);      // 깨진 파일은 새로 저장해도 되살려 볼 수 있게 남긴다
        return playlists;
    }

    /// <summary>모두 저장한다. 쓸 수 없으면 false.</summary>
    public static bool Save(List<SavedPlaylist> playlists) => AppSettings.Write(FilePath, ToJson(playlists));

    internal static string ToJson(List<SavedPlaylist> playlists) => JsonSerializer.Serialize(new Content([.. playlists]));

    /// <summary>저장된 내용에서 재생목록을 읽는다. 저장된 파일도 백업도 이것으로 읽는다.</summary>
    /// <param name="damaged">쓸 수 없는 것이 섞여 있다. 그러면 쓸 수 있는 것만 돌려준다. 곡이 하나도 남지 않은 재생목록은 빼고, 처음부터 비어 있던 것은 그대로 둔다.</param>
    internal static List<SavedPlaylist> FromJson(string json, out bool damaged)
    {
        List<SavedPlaylist?>? saved = null;
        try { saved = JsonSerializer.Deserialize<Content>(json)?.Playlists; }
        catch (JsonException) { }
        damaged = saved is null || saved.Exists(p => p is not { Name: not null, Files: not null } || p.Files.Exists(string.IsNullOrWhiteSpace));
        return [.. (saved ?? []).OfType<SavedPlaylist>().Where(p => p is { Name: not null, Files: not null })
            .Where(p => p.Files.Count == 0 || !p.Files.TrueForAll(string.IsNullOrWhiteSpace))
            .Select(p => p with { Files = [.. p.Files.Where(f => !string.IsNullOrWhiteSpace(f))] })];
    }
}
