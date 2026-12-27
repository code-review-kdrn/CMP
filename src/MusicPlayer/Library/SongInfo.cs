namespace MusicPlayer.Library;

/// <summary>파일에서 읽은 곡 정보. <see cref="SongCache"/>에 그대로 저장된다.</summary>
/// <param name="Artist">파일에 적힌 아티스트. 없으면 null.</param>
/// <param name="Size">읽었을 때의 파일 크기. 고친 시각과 함께, 그 뒤로 파일이 바뀌었는지 가리는 데 쓴다.</param>
/// <param name="Modified">읽었을 때의 파일을 고친 시각(UTC).</param>
public sealed record SongInfo(string Path, string Title, string? Artist, TimeSpan Duration, long Size, DateTime Modified)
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
                string.IsNullOrWhiteSpace(tag.JoinedPerformers) ? null : TagText.Repair(tag.JoinedPerformers).Trim(),
                file.Properties.Duration, now.Length, now.LastWriteTimeUtc);
        }
        catch (Exception) { return null; }      // 깨진 파일 하나 때문에 함께 넣은 곡들까지 놓치지 않는다
    }

    /// <summary>파일이 없거나 읽지 못한 곡. 파일 이름만 보여주고, 읽을 수 있게 되면 새로 읽는다 (<see cref="IsStale"/>).</summary>
    public static SongInfo Unread(string path) => new(path, System.IO.Path.GetFileNameWithoutExtension(path), null, TimeSpan.Zero, 0, default);

    /// <summary>파일이 있고, 읽은 뒤로 바뀌었으면 true.</summary>
    public bool IsStale
    {
        get
        {
            try { return new FileInfo(Path) is { Exists: true } now && (now.Length != Size || now.LastWriteTimeUtc != Modified); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        }
    }
}
