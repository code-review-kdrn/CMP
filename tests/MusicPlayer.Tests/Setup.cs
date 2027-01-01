using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using MusicPlayer.Settings;

[assembly: DoNotParallelize]        // 설정 파일과 언어를 함께 쓴다

namespace MusicPlayer.Tests;

[TestClass]
public static class Setup
{
    // 앱 코드가 하나라도 불리기 전에 시험용 폴더를 쓰게 한다. 두 번 동시에 돌려도 섞이지 않게 실행마다 다르다
    [ModuleInitializer]
    internal static void UseTestProfile() => Environment.SetEnvironmentVariable("CMP_PROFILE", $"autotest{Environment.ProcessId}");

    private static readonly string s_mark = $"-autotest{Environment.ProcessId}";

    public static string DataFolder { get; } = Path.GetDirectoryName(AppSettings.FilePath)!;
    public static string OldDataFolder { get; } = Path.GetDirectoryName(AppSettings.PathOf("x", "MusicPlayerPC"))!;

    [AssemblyInitialize]
    public static void Start(TestContext _)
    {
        CheckFolders();
        DeleteLeftovers();
        Languages.Use(Languages.Korean.Id);
    }

    [AssemblyCleanup]
    public static void End()
    {
        AppSettings.FinishCopy();
        DeleteData();
        TempFolder.DeleteAll();
    }

    /// <summary>시험용 설정 폴더를 지운다. 설정 폴더를 지우는 곳은 여기뿐이다.</summary>
    public static void DeleteData()
    {
        CheckFolders();
        foreach (string folder in new[] { DataFolder, OldDataFolder })
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    // 사용자의 설정과 재생목록을 건드릴 바에는 하나도 돌리지 않는다. CMP_PROFILE을 모르는 옛 소스와 함께 빌드하면 실제 폴더가 나온다
    private static void CheckFolders()
    {
        foreach (string folder in new[] { DataFolder, OldDataFolder })
            if (!folder.EndsWith(s_mark)) throw new InvalidOperationException($"시험용 폴더가 아닙니다: {folder}");
    }

    // 도중에 죽은 실행이 남긴 폴더
    private static void DeleteLeftovers()
    {
        var running = System.Diagnostics.Process.GetProcesses().Select(p => p.Id).ToHashSet();
        foreach (var (parent, name) in new[] { (Path.GetDirectoryName(DataFolder)!, "*-autotest*"), (Path.GetTempPath(), "cmp-test-*") })
            foreach (string folder in Directory.GetDirectories(parent, name))
                if (System.Text.RegularExpressions.Regex.Match(folder, @"(CMP-autotest|MusicPlayerPC-autotest|cmp-test-)(\d+)$") is { Success: true } match && !running.Contains(int.Parse(match.Groups[2].Value)))
                    Directory.Delete(folder, true);
    }
}

internal static class Songs
{
    /// <summary>파일은 없고 정보만 있는 곡.</summary>
    public static Track Make(string path, string? artist = null, string? title = null, string? album = null, uint number = 0, uint disc = 0, string? albumArtist = null) =>
        new(new SongInfo(path, title ?? Path.GetFileNameWithoutExtension(path), artist, TimeSpan.FromSeconds(10), 1, DateTime.UtcNow, album, albumArtist, disc, number));

    public static string Names(this IEnumerable<Track> tracks) => string.Join(" ", tracks.Select(t => Path.GetFileNameWithoutExtension(t.FilePath)));

    /// <summary>실제로 재생되는 짧은 곡을 만든다.</summary>
    public static string Copy(this TempFolder folder, string name, string? title = null, string? artist = null, string? album = null, uint number = 0, string from = "blip.flac")
    {
        string path = folder[name];
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Repository.Audio(from), path);
        if ((title ?? artist ?? album) is null && number == 0) return path;
        using var file = TagLib.File.Create(path);
        file.Tag.Title = title;
        file.Tag.Performers = artist is null ? [] : [artist];
        file.Tag.Album = album;
        file.Tag.Track = number;
        file.Save();
        return path;
    }
}

internal static class Wait
{
    /// <summary>참이 될 때까지 기다린다. 끝내 되지 않으면 실패한다.</summary>
    public static async Task Until(Func<bool> done, string what, double seconds = 5)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            if (clock.Elapsed.TotalSeconds > seconds) Assert.Fail($"{seconds}초를 기다려도 되지 않음: {what}");
            await Task.Delay(20);
        }
    }

    /// <summary>실제로 재생하는 테스트. 소리 장치가 없는 PC에서는 건너뛴다.</summary>
    public static void NeedsDevice()
    {
        if (OutputDevices.List().Count == 0) Assert.Inconclusive("소리 장치가 없어 재생을 시험하지 못했습니다.");
    }
}
