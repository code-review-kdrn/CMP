using System.Text.Json.Serialization;
using MusicPlayer.Playback;

namespace MusicPlayer.Library;

/// <summary>파일에서 읽은 곡 정보. <see cref="SongCache"/>에 그대로 저장된다.</summary>
/// <param name="Artist">파일에 적힌 아티스트. 없으면 null.</param>
/// <param name="Size">읽었을 때의 파일 크기. 고친 시각과 함께, 그 뒤로 파일이 바뀌었는지 가리는 데 쓴다.</param>
/// <param name="Modified">읽었을 때의 파일을 고친 시각(UTC).</param>
/// <param name="Album">파일에 적힌 앨범. 없으면 null.</param>
/// <param name="AlbumArtist">파일에 적힌 앨범 아티스트. 없으면 null.</param>
/// <param name="Disc">몇 번째 디스크인지. 적혀 있지 않으면 0.</param>
/// <param name="Number">디스크에서 몇 번째 곡인지. 적혀 있지 않으면 0, 앨범을 읽지 않던 1.0.59까지의 버전이 저장한 정보면 null.</param>
/// <param name="Counted">
/// 길이가 적혀 있지 않을 수 있는 형식(.aac, .mp3)에서, 어림한 길이가 맞는지 보고 틀리면 실제 소리로 세었는지.
/// 1.0.64까지의 버전은 크게 틀릴 수 있는 어림값을 저장했다. 다른 형식이면 태그에 길이가 없어 소리에서 알아냈을 때만 true.
/// </param>
public sealed record SongInfo(string Path, string Title, string? Artist, TimeSpan Duration, long Size, DateTime Modified,
    string? Album = null, string? AlbumArtist = null, uint Disc = 0, uint? Number = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Counted = false)
{
    /// <summary>
    /// 태그를 읽는다. 태그를 읽을 수 없어도 재생할 수 있는 파일이면 파일 이름과 길이만 담는다.
    /// 재생할 수 없는 파일이거나, 다른 프로그램이 쓰고 있어 지금은 읽을 수 없으면 null.
    /// </summary>
    public static SongInfo? Read(string path) => Read(path, out _);

    /// <summary>목록에 새로 넣을 곡을 읽는다. 다른 프로그램이 쓰고 있는 파일도 일단 넣고, 다 쓴 다음 새로 읽게 한다 (<see cref="IsStale"/>).</summary>
    public static SongInfo? ReadNew(string path) =>
        Read(path, out bool busy) ?? (busy ? Unread(path) with { Duration = SoundFile.Length(path) ?? TimeSpan.Zero } : null);

    /// <param name="busy">다른 프로그램이 파일을 쓰고 있어 읽지 못했는지</param>
    private static SongInfo? Read(string path, out bool busy)
    {
        busy = false;
        try
        {
            var now = new FileInfo(path);
            using var file = TagFile.Open(path);
            var tag = file.Tag;
            return new(
                path,
                string.IsNullOrWhiteSpace(tag.Title) ? System.IO.Path.GetFileNameWithoutExtension(path) : TagText.Repair(tag.Title).Trim(),
                Text(tag.JoinedPerformers),
                Length(file.Properties.Duration, !file.Properties.Codecs.Any(HasLength)), now.Length, now.LastWriteTimeUtc,
                Text(tag.Album), Text(tag.JoinedAlbumArtists), tag.Disc, tag.Track, MayLackLength(path) || file.Properties.Duration <= TimeSpan.Zero);
        }
        catch (IOException e) when (IsInUse(e)) { busy = true; return null; }
        catch (Exception) { return ReadSound(path); }       // 깨진 파일 하나 때문에 함께 넣은 곡들까지 놓치지 않는다

        // .aac에는 길이가 적혀 있지 않아 written이 어림값이고, .mp3도 그럴 수 있다. 재생할 때와 같은 방법으로 센다
        TimeSpan Length(TimeSpan written, bool isEstimated) =>
            AdtsStream.IsAac(path) ? AdtsFile.Measure(path) ?? SoundFile.Length(path) ?? written
            : isEstimated && Mp3Stream.IsMp3(path) && Mp3File.Measure(path) is { } counted ? counted
            : written > TimeSpan.Zero ? written : SoundFile.Length(path) ?? TimeSpan.Zero;

        static bool HasLength(TagLib.ICodec codec) => codec is TagLib.Mpeg.AudioHeader { XingHeader.Present: true } or TagLib.Mpeg.AudioHeader { VBRIHeader.Present: true };

        static string? Text(string? written) => string.IsNullOrWhiteSpace(written) ? null : TagText.Repair(written).Trim();
    }

    // 확장자와 내용이 다르거나 태그가 깨졌어도 소리는 날 수 있다. 다 읽은 것으로 적어 두어(Number, Counted) 켤 때마다 다시 읽지 않게 한다
    private static SongInfo? ReadSound(string path)
    {
        try
        {
            var now = new FileInfo(path);
            return SoundFile.Length(path) is { } length
                ? Unread(path) with { Duration = length, Size = now.Length, Modified = now.LastWriteTimeUtc, Number = 0, Counted = MayLackLength(path) || length == TimeSpan.Zero } : null;
        }
        catch (Exception) { return null; }      // 그사이 파일이 없어졌다
    }

    /// <summary>파일이 없거나 읽지 못한 곡. 파일 이름만 보여주고, 읽을 수 있게 되면 새로 읽는다 (<see cref="IsStale"/>).</summary>
    public static SongInfo Unread(string path) => new(path, System.IO.Path.GetFileNameWithoutExtension(path), null, TimeSpan.Zero, 0, default);

    /// <summary>덜 읽는 옛 버전이 저장한 정보인지. 뒤에서 한 번만 새로 읽어 채운다.</summary>
    [JsonIgnore]
    public bool IsPartial => Number is null || !Counted && (Duration == TimeSpan.Zero || MayLackLength(Path) && !IsWholeFrames);

    private static bool MayLackLength(string path) => AdtsStream.IsAac(path) || Mp3Stream.IsMp3(path);

    // MP3의 머리말에 적혀 있던 길이인지. 그러면 프레임(1152/44100초)의 정수배이고, 파일 크기로 어림한 길이는 그렇게 떨어지지 않는다.
    // 다른 샘플레이트에서는 이렇게 가릴 수 없어 false이고, 한 번 더 읽게 된다
    private bool IsWholeFrames
    {
        get
        {
            const double frame = TimeSpan.TicksPerSecond * 1152.0 / 44100;
            return Mp3Stream.IsMp3(Path) && Duration > TimeSpan.Zero && Math.Abs(Math.Round(Duration.Ticks / frame) * frame - Duration.Ticks) <= 1;
        }
    }

    /// <summary>파일이 있고, 읽은 뒤로 바뀌었거나 덜 읽었으면 true.</summary>
    public bool IsStale
    {
        get
        {
            try { return new FileInfo(Path) is { Exists: true } now && (IsPartial || now.Length != Size || now.LastWriteTimeUtc != Modified); }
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
        catch (IOException e) when (IsInUse(e)) { return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool IsInUse(IOException e) => (uint)e.HResult is 0x80070020 or 0x80070021;

    /// <summary>파일에서 읽은 적이 있는지. <see cref="Unread"/>면 false.</summary>
    [JsonIgnore]
    public bool IsRead => Modified != default;

    /// <summary>같은 내용의 파일에서 읽은 정보인지.</summary>
    public bool IsSameFile(SongInfo other) => (Size, Modified) == (other.Size, other.Modified);
}
