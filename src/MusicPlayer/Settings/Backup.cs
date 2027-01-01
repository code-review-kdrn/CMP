using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Windows.AppLifecycle;
using MusicPlayer.Library;
using MusicPlayer.Localization;

namespace MusicPlayer.Settings;

/// <summary>
/// 설정과 재생목록을 파일 하나로 내보내고, 그 파일로 되돌린다. 윈도우를 다시 설치하거나 PC를 옮길 때 쓴다.
/// 음악 파일에서 다시 만들어지는 곡 정보(songs.json)는 넣지 않는다.
/// 백업 파일은 JSON을 gzip으로 묶은 것이라, 파일이 깨졌으면 풀면서 드러난다.
/// </summary>
public static class Backup
{
    public const string Extension = ".cmpbackup";
    private const string Kind = "CMP backup";
    private const int Version = 1;      // 이 버전의 프로그램이 읽을 수 없게 형식을 바꾸면 올린다
    private const string SettingsFile = "settings.json", PlaylistsFile = "playlists.json";

    private sealed record Header(string? Kind, int Version);
    private sealed record Content(string Kind, int Version, Dictionary<string, byte[]?>? Files);

    /// <summary>읽어서 확인까지 마친 백업.</summary>
    /// <param name="Playlists">내보낼 때 저장한 재생목록이 없었으면 null.</param>
    public sealed record Saved(byte[] Settings, byte[]? Playlists);

    // ------------------------------------------------------------ 내보내기

    /// <summary>
    /// 지금 설정과 저장된 재생목록을 파일로 만든다. UI 스레드에서 부른다.
    /// 저장된 재생목록 파일이 손상됐으면, 가져올 수 없는 백업이 되지 않게 읽을 수 있는 재생목록만 넣고 몇 개인지 돌려준다. 온전하면 null.
    /// </summary>
    public static Task<int?> ExportAsync(AppSettings settings, string path)
    {
        var files = new Dictionary<string, byte[]?> { [SettingsFile] = JsonSerializer.SerializeToUtf8Bytes(settings) };
        return Task.Run(() =>
        {
            string playlists = AppSettings.PathOf(PlaylistsFile);
            int? left = null;
            if (File.Exists(playlists))
            {
                byte[] data = File.ReadAllBytes(playlists);
                var usable = SavedPlaylists.FromJson(Text(data), out bool damaged);
                if (damaged) left = usable.Count;
                // 하나도 없으면 넣지 않는다. 그러면 가져오는 쪽의 재생목록을 지우지 않는다
                if (left != 0) files[PlaylistsFile] = damaged ? Encoding.UTF8.GetBytes(SavedPlaylists.ToJson(usable)) : data;
            }
            // 쓰다가 실패해도 같은 이름의 지난 백업을 잃지 않게, 다 쓴 다음 바꿔치기한다
            string temp = path + ".tmp";
            try
            {
                using (var zip = new GZipStream(File.Create(temp), CompressionLevel.Optimal))
                    JsonSerializer.Serialize(zip, new Content(Kind, Version, files));
                File.Move(temp, path, true);
                return left;
            }
            catch
            {
                Try(() => File.Delete(temp));
                throw;
            }
        });
    }

    // ------------------------------------------------------------ 가져오기

    /// <summary>백업 파일을 읽고, 쓸 수 있는 것인지 확인한다. 아무것도 바꾸지 않는다. 쓸 수 없으면 까닭을 던진다.</summary>
    public static Task<Saved> ReadAsync(string path) => Task.Run(() =>
    {
        try
        {
            using var data = new MemoryStream();
            using (var zip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress)) zip.CopyTo(data);
            byte[] json = data.ToArray();
            // 더 새로운 형식은 나머지를 읽을 수 없을지도 모르므로 앞부분만 먼저 본다
            var header = JsonSerializer.Deserialize<Header>(json);
            if (header?.Kind != Kind) throw new InvalidDataException();
            if (header.Version > Version) throw new ReasonException(() => Strings.NewerBackup);
            // 정해진 이름만 꺼내므로 다른 곳에 파일이 풀리지 않는다
            var files = JsonSerializer.Deserialize<Content>(json)?.Files;
            if (files?.GetValueOrDefault(SettingsFile) is not { } settings || AppSettings.FromJson(Text(settings)) is null)
                throw new InvalidDataException();
            var playlists = files.GetValueOrDefault(PlaylistsFile);
            if (playlists is not null)
            {
                SavedPlaylists.FromJson(Text(playlists), out bool damaged);
                if (damaged) throw new InvalidDataException();
            }
            return new Saved(settings, playlists);
        }
        catch (Exception e) when (e is InvalidDataException or JsonException) { throw new ReasonException(() => Strings.NotBackup, e); }
    });

    /// <summary>
    /// 저장된 파일들을 백업의 것으로 바꾸고 프로그램을 다시 켠다. 잘되면 여기서 프로그램이 끝나 돌아오지 않는다.
    /// 바꾸지 못했거나 다시 켤 수 없으면 모두 원래대로 돌려놓고 까닭을 던진다.
    /// 켜져 있는 프로그램이 지금 설정을 다시 저장할 틈이 없게, UI 스레드에서 한 번에 한다.
    /// </summary>
    public static void Restore(Saved saved)
    {
        // 쓰고 있던 옛 사본이 가져온 것을 덮지 않게 먼저 기다리고, 사본도 함께 바꾼다
        AppSettings.FinishCopy();
        List<(string Path, byte[] Data)> files = [(AppSettings.FilePath, saved.Settings), (AppSettings.CopyPath, saved.Settings)];
        // 백업에 재생목록이 없으면 지금 있는 것을 지우지 않고 둔다
        if (saved.Playlists is { } playlists) files.Add((AppSettings.PathOf(PlaylistsFile), playlists));
        var undo = new Stack<Action>();
        try
        {
            // 디스크가 모자라는 것처럼 실패할 만한 일은 먼저 해서, 그때는 아직 아무것도 바뀌지 않게 한다
            foreach (var (path, data) in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                AppSettings.WriteBytes(path + ".new", data, true);
                if (File.Exists(path)) File.Copy(path, path + ".old", true);      // 잘된 뒤에도 남겨 둔다. 다음에 가져올 때 덮어쓴다
                else File.Delete(path + ".old");
            }
            foreach (var (path, _) in files)
            {
                File.Move(path + ".new", path, true);
                undo.Push(() => { if (File.Exists(path + ".old")) File.Move(path + ".old", path, true); else File.Delete(path); });
            }
            Restart();
        }
        catch
        {
            while (undo.TryPop(out var back)) Try(back);
            foreach (var (path, _) in files) Try(() => File.Delete(path + ".new"));
            throw;
        }
    }

    /// <summary>프로그램을 다시 켠다. 자동 테스트가 바꿔 끼운다.</summary>
    internal static Action RestartApp { get; set; } = () => AppInstance.Restart("");

    // 돌아왔거나 오류가 났으면 다시 켜지 못한 것이다
    private static void Restart()
    {
        Exception? error = null;
        try { RestartApp(); }
        catch (Exception e) { error = e; }
        throw new ReasonException(() => Strings.CannotRestart, error);
    }

    // 저장된 파일을 읽을 때(File.ReadAllText)와 똑같이 글자로 바꾼다
    private static string Text(byte[] data)
    {
        using var reader = new StreamReader(new MemoryStream(data));
        return reader.ReadToEnd();
    }

    private static void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
