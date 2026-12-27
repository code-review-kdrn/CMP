using System.Text.Json.Serialization;

namespace MusicPlayer.Library;

/// <summary>파일에서 읽은 곡 정보. <see cref="SongCache"/>에 그대로 저장된다.</summary>
/// <param name="Artist">파일에 적힌 아티스트. 없으면 null.</param>
/// <param name="Size">읽었을 때의 파일 크기. 고친 시각과 함께, 그 뒤로 파일이 바뀌었는지 가리는 데 쓴다.</param>
/// <param name="Modified">읽었을 때의 파일을 고친 시각(UTC).</param>
/// <param name="Album">파일에 적힌 앨범. 없으면 null.</param>
/// <param name="AlbumArtist">파일에 적힌 앨범 아티스트. 없으면 null.</param>
/// <param name="Disc">몇 번째 디스크인지. 적혀 있지 않으면 0.</param>
/// <param name="Number">디스크에서 몇 번째 곡인지. 적혀 있지 않으면 0, 앨범을 읽지 않던 1.0.59까지의 버전이 저장한 정보면 null.</param>
public sealed record SongInfo(string Path, string Title, string? Artist, TimeSpan Duration, long Size, DateTime Modified,
    string? Album = null, string? AlbumArtist = null, uint Disc = 0, uint? Number = null)
{
    /// <summary>태그를 읽는다. 읽을 수 없는 파일은 null.</summary>
    public static SongInfo? Read(string path)
    {
        try
        {
            var now = new FileInfo(path);
            using var file = TagLib.File.Create(path);
            var tag = file.Tag;
            return new(
                path,
                string.IsNullOrWhiteSpace(tag.Title) ? System.IO.Path.GetFileNameWithoutExtension(path) : TagText.Repair(tag.Title).Trim(),
                Text(tag.JoinedPerformers),
                file.Properties.Duration, now.Length, now.LastWriteTimeUtc,
                Text(tag.Album), Text(tag.JoinedAlbumArtists), tag.Disc, tag.Track);
        }
        catch (Exception) { return null; }      // 깨진 파일 하나 때문에 함께 넣은 곡들까지 놓치지 않는다

        static string? Text(string? written) => string.IsNullOrWhiteSpace(written) ? null : TagText.Repair(written).Trim();
    }

    /// <summary>파일이 없거나 읽지 못한 곡. 파일 이름만 보여주고, 읽을 수 있게 되면 새로 읽는다 (<see cref="IsStale"/>).</summary>
    public static SongInfo Unread(string path) => new(path, System.IO.Path.GetFileNameWithoutExtension(path), null, TimeSpan.Zero, 0, default);

    /// <summary>파일이 있고, 읽은 뒤로 바뀌었거나 덜 읽었으면 true.</summary>
    public bool IsStale
    {
        get
        {
            try { return new FileInfo(Path) is { Exists: true } now && (Number is null || now.Length != Size || now.LastWriteTimeUtc != Modified); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        }
    }

    /// <summary>다른 프로그램이 파일을 쓰고 있어 지금은 읽을 수 없는지. 이때도 소리는 날 수 있다.</summary>
    public static bool IsBusy(string path)
    {
        try
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return false;
        }
        catch (IOException e) when ((uint)e.HResult is 0x80070020 or 0x80070021) { return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>파일에서 읽은 적이 있는지. <see cref="Unread"/>면 false.</summary>
    [JsonIgnore]
    public bool IsRead => Modified != default;

    /// <summary>같은 내용의 파일에서 읽은 정보인지.</summary>
    public bool IsSameFile(SongInfo other) => (Size, Modified) == (other.Size, other.Modified);
}
