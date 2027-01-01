using System.Reflection;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using MusicPlayer.Settings;
using Windows.System;

namespace MusicPlayer.Tests;

/// <summary>테스트마다 빈 설정 폴더에서 시작한다.</summary>
public abstract class CleanData
{
    protected static readonly string Main = AppSettings.FilePath, Copy = AppSettings.CopyPath, Old = AppSettings.PathOf("settings.json", "MusicPlayerPC");

    [TestInitialize]
    public void Clear()
    {
        AppSettings.FinishCopy();
        Setup.DeleteData();
    }

    protected static void Put(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    protected static AppSettings With(params string[] files) => new() { Files = [.. files] };
    protected static string Json(object value) => JsonSerializer.Serialize(value, value.GetType());
}

[TestClass]
public class SettingsTests : CleanData
{
    /// <summary>모든 속성을 기본값과 다르게 채운다. 새 설정을 더하면 저절로 함께 시험한다.</summary>
    internal static AppSettings Changed()
    {
        var settings = new AppSettings();
        int n = 1;
        foreach (var property in typeof(AppSettings).GetProperties().Where(p => p.CanWrite))
        {
            object? now = property.GetValue(settings);
            property.SetValue(settings, now switch
            {
                bool on => !on,
                double value => value > 50 ? value - ++n % 40 : value + ++n % 40,
                int value => value + 1,
                Shortcut => new Shortcut((VirtualKey)(0x70 + n++ % 20), VirtualKeyModifiers.Control),
                RepeatMode => RepeatMode.One,
                List<string> => new List<string> { $@"C:\음악\{property.Name} 'é'.mp3", @"D:\b.flac" },
                null when property.PropertyType == typeof(string) => $"값 {property.Name}",
                null when property.PropertyType == typeof(OutputDevice) => new OutputDevice("{id}", "스피커"),
                null when property.PropertyType == typeof(WindowPlacement) => new WindowPlacement(1, 2, 3, 4, true, new(5, 6, 7, 8), new(9, 10, 11, 12)),
                _ => throw new NotSupportedException($"{property.Name}: 이 형식의 설정을 시험하는 방법을 여기에 더하세요."),
            });
        }
        return settings;
    }

    [TestMethod, Feature("저장-1")]
    public void 모든_설정이_저장했다가_읽어도_그대로다()
    {
        var saved = Changed();
        Assert.IsTrue(saved.Save());
        var read = AppSettings.Load();
        foreach (var property in typeof(AppSettings).GetProperties().Where(p => p.CanWrite))
        {
            Assert.AreNotEqual(JsonSerializer.Serialize(property.GetValue(new AppSettings())), JsonSerializer.Serialize(property.GetValue(saved)), $"{property.Name}: 기본값과 다르게 채우지 못함");
            Assert.AreEqual(JsonSerializer.Serialize(property.GetValue(saved)), JsonSerializer.Serialize(property.GetValue(read)), property.Name);
        }
    }

    [TestMethod, Feature("저장-1")]
    public void 처음_켜면_기본값이고_파일을_만들지_않는다()
    {
        Assert.AreEqual(Json(new AppSettings()), Json(AppSettings.Load()));
        Assert.IsFalse(File.Exists(Main));
    }

    [TestMethod, Feature("저장-1")]
    public void 값이_바뀔_때만_알린다()
    {
        var settings = new AppSettings();
        var told = new List<string?>();
        settings.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        settings.Volume = 100;
        settings.Volume = 40;
        settings.Volume = 40;
        CollectionAssert.AreEqual(new[] { "Volume" }, told);
    }

    [TestMethod, Feature("저장-2")]
    [DataRow("", DisplayName = "빈 파일")]
    [DataRow("{\"Files\":[\"C:\\\\a.mp3\"", DisplayName = "쓰다가 끊긴 파일")]
    [DataRow("\0\0\0\0\0\0\0\0", DisplayName = "정전으로 0만 남은 파일")]
    [DataRow("null", DisplayName = "null")]
    [DataRow("[1,2]", DisplayName = "다른 내용")]
    [DataRow("{\"Files\":null}", DisplayName = "재생목록이 null")]
    [DataRow("{\"Files\":[null,\"\"]}", DisplayName = "재생목록을 하나도 읽을 수 없음")]
    [DataRow("{\"Volume\":\"크게\"}", DisplayName = "형식이 다른 값")]
    public void 손상되면_사본에서_되살리고_손상된_파일도_남긴다(string broken)
    {
        With(@"C:\a.mp3", @"C:\b.mp3").Save();
        AppSettings.FinishCopy();
        File.WriteAllText(Main, broken);

        var read = AppSettings.Load();
        CollectionAssert.AreEqual(new[] { @"C:\a.mp3", @"C:\b.mp3" }, read.Files);
        Assert.AreEqual(broken, File.ReadAllText(Main), "읽기만 했는데 파일이 바뀜");

        Assert.IsTrue(read.Save());
        Assert.AreEqual(broken, File.ReadAllText(Main + ".bad"));
        Assert.AreEqual(2, AppSettings.Load().Files.Count);
    }

    [TestMethod, Feature("저장-2")]
    public void 사본까지_손상되면_기본값으로_켜지고_다시_저장된다()
    {
        Put(Main, "{");
        Put(Copy, "{");
        var read = AppSettings.Load();
        Assert.AreEqual(Json(new AppSettings()), Json(read));
        Assert.IsTrue(read.Save());
        Assert.AreEqual("{", File.ReadAllText(Main + ".bad"));
        Assert.AreEqual(Json(read), File.ReadAllText(Main));
    }

    [TestMethod, Feature("저장-2")]
    public void 설정_파일만_없어지면_사본을_쓴다()
    {
        Put(Copy, Json(With(@"C:\a.mp3")));
        Assert.AreEqual(1, AppSettings.Load().Files.Count);
    }

    [TestMethod, Feature("저장-2")]
    public void 저장하면_사본도_같아진다()
    {
        With(@"C:\a.mp3").Save();
        Assert.IsTrue(AppSettings.FinishCopy(5000));
        Assert.AreEqual(File.ReadAllText(Main), File.ReadAllText(Copy));
        Assert.IsFalse(File.Exists(Main + ".tmp") || File.Exists(Copy + ".tmp"));
    }

    [TestMethod, Feature("저장-2")]
    public void 쓸_수_없는_값만_바로잡고_나머지는_지킨다()
    {
        Put(Main, """
            {"Volume":500,"UnmutedVolume":-3,"Transparency":101,"TintStrength":-1,"Dim":1e9,"Rim":-0.5,"ListShare":1000,
             "Files":["C:\\a.mp3",null,"  ","C:\\b.mp3"],"KeptMissing":null,"OutputDevice":{"Id":null,"Name":"x"},"Shuffle":true,"모르는 설정":1}
            """);
        var read = AppSettings.Load();
        CollectionAssert.AreEqual(new[] { @"C:\a.mp3", @"C:\b.mp3" }, read.Files);
        CollectionAssert.AreEqual(new double[] { 100, 0, 100, 0, 100, 0, 100 },
            new[] { read.Volume, read.UnmutedVolume, read.Transparency, read.TintStrength, read.Dim, read.Rim, read.ListShare });
        Assert.AreEqual(0, read.KeptMissing.Count);
        Assert.IsNull(read.OutputDevice);
        Assert.IsTrue(read.Shuffle);
    }

    [TestMethod, Feature("저장-3")]
    public void 저장하지_못하면_이유를_알리고_파일을_지킨다()
    {
        With(@"C:\a.mp3").Save();
        AppSettings.FinishCopy();
        string before = File.ReadAllText(Main);
        var settings = AppSettings.Load();
        Exception? error = null;
        settings.SaveFinished += e => error = e;
        settings.Files = [];
        using (File.Open(Main, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.IsFalse(settings.Save());
            Assert.IsNotNull(error);
            Assert.AreEqual(Strings.FileInUse, Reasons.Of(error));
        }
        Assert.AreEqual(before, File.ReadAllText(Main));
        Assert.IsTrue(settings.Save(), "풀린 뒤에도 저장되지 않음");
        Assert.IsNull(error);
        Assert.AreEqual(0, AppSettings.Load().Files.Count);
    }

    [TestMethod, Feature("저장-3")]
    public void 잠깐_잠긴_파일은_기다렸다가_읽는다()
    {
        With(@"C:\a.mp3").Save();
        var held = File.Open(Main, FileMode.Open, FileAccess.Read, FileShare.None);
        _ = Task.Delay(300).ContinueWith(_ => held.Dispose());
        Assert.AreEqual(1, AppSettings.Load().Files.Count);
    }

    [TestMethod, Feature("저장-3")]
    public void 끝내_열지_못한_파일을_옛_내용으로_덮어쓰지_않는다()
    {
        With(@"C:\옛.mp3").Save();
        AppSettings.FinishCopy();
        File.WriteAllText(Main, Json(With(@"C:\새.mp3", @"C:\새2.mp3")));      // 사본에는 아직 옛 내용이 있다
        AppSettings read;
        using (File.Open(Main, FileMode.Open, FileAccess.Read, FileShare.None)) read = AppSettings.Load();
        Assert.AreEqual(@"C:\옛.mp3", read.Files.Single());

        Exception? error = null;
        read.SaveFinished += e => error = e;
        Assert.IsFalse(read.Save());
        Assert.AreEqual(Strings.SettingsUnread, Reasons.Of(error!));
        Assert.AreEqual(2, AppSettings.Load().Files.Count);
    }

    [TestMethod, Feature("저장-4")]
    public void 옛_폴더의_설정을_읽고_새_폴더에_저장한다()
    {
        string old = Json(With(@"C:\a.mp3"));
        Put(Old, old);
        var read = AppSettings.Load();
        Assert.AreEqual(1, read.Files.Count);
        Assert.IsTrue(read.Save());
        Assert.IsTrue(File.Exists(Main));
        Assert.AreEqual(old, File.ReadAllText(Old), "옛 버전으로 돌아갈 수 있게 그대로 둔다");
    }

    [TestMethod, Feature("저장-4")]
    public void 새_폴더에_설정이_있으면_옛_폴더는_보지_않는다()
    {
        Put(Old, Json(With(@"C:\옛.mp3")));
        Put(Main, Json(With(@"C:\새.mp3")));
        Assert.AreEqual(@"C:\새.mp3", AppSettings.Load().Files.Single());
    }

    [TestMethod, Feature("저장-4")]
    public void 옛_버전이_저장하지_않던_설정은_기본값이다()
    {
        Put(Main, """{"Files":["C:\\a.mp3"],"Volume":30}""");
        var read = AppSettings.Load();
        var expected = With(@"C:\a.mp3");
        expected.Volume = 30;
        Assert.AreEqual(Json(expected), Json(read));
    }

    [TestMethod, Feature("재생-11")]
    public void 단축키_기본값은_서로_다르다()
    {
        var keys = typeof(AppSettings).GetProperties().Where(p => p.PropertyType == typeof(Shortcut)).Select(p => p.GetValue(new AppSettings())).ToList();
        Assert.AreEqual(13, keys.Count);
        CollectionAssert.AllItemsAreUnique(keys);
    }

    [TestMethod, Feature("재생-11")]
    public void 다른_동작이_쓰던_키를_지정하면_그쪽에서_뺀다()
    {
        var settings = new AppSettings();
        var next = new ShortcutSetting(settings, x => x.KeyNext) { Label = "" };
        next.Assign(settings.KeyMute);
        Assert.AreEqual(new Shortcut(VirtualKey.M), settings.KeyNext);
        Assert.AreEqual(default, settings.KeyMute);
    }

    [TestMethod, Feature("설정-1", "설정-2")]
    public void 화면을_기본값으로_되돌려도_정렬은_그대로다()
    {
        var settings = Changed();
        var pages = SettingsCatalog.Build(settings);
        Assert.AreEqual(6, pages.Length);
        foreach (var page in pages) page.Reset();
        var defaults = new AppSettings();
        Assert.AreNotEqual(defaults.SortBy, settings.SortBy);
        Assert.AreNotEqual(defaults.SortDirection, settings.SortDirection);
        foreach (string name in new[] { "Transparency", "Tone", "Blur", "SpectrumTone", "LyricsSize", "Fade", "ExclusiveMode", "OutputDevice", "OpenReplaces", "SmoothScroll", "KeyNext", "KeyLyrics", "AlwaysOnTop", "Language" })
        {
            var property = typeof(AppSettings).GetProperty(name)!;
            Assert.AreEqual(property.GetValue(defaults), property.GetValue(settings), name);
        }
        Assert.AreEqual(2, settings.Files.Count, "설정을 되돌렸는데 재생목록이 바뀜");
        foreach (var page in pages) page.Close();
    }
}

[TestClass]
public class SavedPlaylistsTests : CleanData
{
    private static readonly string Playlists = AppSettings.PathOf("playlists.json");

    [TestMethod, Feature("목록-9")]
    public void 저장한_재생목록을_그대로_읽는다()
    {
        Assert.AreEqual(0, SavedPlaylists.Load().Count);
        Assert.IsTrue(SavedPlaylists.Save([new("출근길", [@"C:\a.mp3", @"C:\b.mp3"]), new("빈 목록", [])]));
        var read = SavedPlaylists.Load();
        Assert.AreEqual("출근길|빈 목록", string.Join("|", read.Select(p => p.Name)));
        CollectionAssert.AreEqual(new[] { @"C:\a.mp3", @"C:\b.mp3" }, read[0].Files);
        Assert.AreEqual(0, read[1].Files.Count);
    }

    [TestMethod, Feature("목록-9", "저장-2")]
    public void 일부가_손상돼도_나머지를_읽고_손상된_파일을_남긴다()
    {
        string broken = """{"Playlists":[{"Name":"가","Files":["C:\\a.mp3",null]},null,{"Name":null,"Files":[]},{"Name":"나","Files":[""]},{"Name":"다","Files":["C:\\c.mp3"]}]}""";
        Put(Playlists, broken);
        var read = SavedPlaylists.Load();
        Assert.AreEqual("가|다", string.Join("|", read.Select(p => p.Name)));
        Assert.AreEqual(1, read[0].Files.Count);
        Assert.AreEqual(broken, File.ReadAllText(Playlists + ".bad"));
    }

    [TestMethod, Feature("목록-9", "저장-3")]
    public void 열_수_없으면_빈_목록이라고_하지_않는다()
    {
        SavedPlaylists.Save([new("가", [@"C:\a.mp3"])]);
        using (File.Open(Playlists, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsExactly<IOException>(() => SavedPlaylists.Load());
            Assert.IsFalse(SavedPlaylists.Save([]));
        }
        Assert.AreEqual(1, SavedPlaylists.Load().Count);
    }
}

[TestClass]
public class SongCacheTests : CleanData
{
    private static readonly string Cache = AppSettings.PathOf("songs.json");

    [TestMethod, Feature("저장-5")]
    public async Task 곡_정보를_그대로_읽는다()
    {
        var song = new SongInfo(@"C:\음악\a.mp3", "제목", "가수", TimeSpan.FromSeconds(123.456), 789, DateTime.UtcNow, "앨범", "앨범 가수", 2, 7, true);
        SongCache.Save([song, SongInfo.Unread(@"C:\b.flac")]);
        await Wait.Until(() => SongCache.Load().Count == 2, "songs.json 저장");
        Assert.AreEqual(song, SongCache.Load()[@"c:\음악\A.MP3"], "대소문자가 달라도 같은 파일이다");
    }

    [TestMethod, Feature("저장-2", "저장-5")]
    [DataRow("{")]
    [DataRow("""{"Version":999,"Songs":[]}""")]
    [DataRow("""{"Version":1,"Songs":null}""")]
    [DataRow("""{"Version":1,"Songs":[null]}""")]
    [DataRow("""{"Version":1,"Songs":[{"Path":null,"Title":"x"}]}""")]
    public void 손상되면_비우고_켜진다(string broken)
    {
        Put(Cache, broken);
        Assert.AreEqual(0, SongCache.Load().Count);
    }

    [TestMethod, Feature("저장-4", "저장-5")]
    public void 옛_버전이_덜_읽은_곡만_다시_읽게_한다()
    {
        // 1.0.59까지는 앨범을, 1.0.64까지는 센 길이를 저장하지 않았다
        Put(Cache, """
            {"Version":1,"Songs":[
             {"Path":"C:\\a.flac","Title":"a","Artist":null,"Duration":"00:03:00","Size":1,"Modified":"2026-01-01T00:00:00Z"},
             {"Path":"C:\\b.aac","Title":"b","Artist":null,"Duration":"00:03:00","Size":1,"Modified":"2026-01-01T00:00:00Z","Album":null,"AlbumArtist":null,"Disc":0,"Number":0},
             {"Path":"C:\\c.flac","Title":"c","Artist":null,"Duration":"00:03:00","Size":1,"Modified":"2026-01-01T00:00:00Z","Album":null,"AlbumArtist":null,"Disc":0,"Number":0}]}
            """);
        var songs = SongCache.Load();
        Assert.IsTrue(songs[@"C:\a.flac"].IsPartial);
        Assert.IsTrue(songs[@"C:\b.aac"].IsPartial);
        Assert.IsFalse(songs[@"C:\c.flac"].IsPartial);
    }
}

[TestClass]
public class BackupTests : CleanData
{
    private static readonly string Playlists = AppSettings.PathOf("playlists.json");
    private readonly TempFolder _folder = new();
    private Action _restart = null!;

    [TestInitialize]
    public void KeepRestart() => _restart = Backup.RestartApp;

    [TestCleanup]
    public void PutBackRestart() => Backup.RestartApp = _restart;

    [TestMethod, Feature("저장-6")]
    public async Task 내보낸_백업으로_모두_되돌린다()
    {
        var saved = SettingsTests.Changed();
        SavedPlaylists.Save([new("가", [@"C:\a.mp3"])]);
        string playlists = File.ReadAllText(Playlists), file = _folder["내 백업.cmpbackup"];
        Assert.IsNull(await Backup.ExportAsync(saved, file));

        With(@"C:\다른 곡.mp3").Save();
        SavedPlaylists.Save([]);
        string[]? swapped = null;
        Backup.RestartApp = () => swapped = [File.ReadAllText(Main), File.ReadAllText(Copy), File.ReadAllText(Playlists)];
        var backup = await Backup.ReadAsync(file);
        Assert.ThrowsExactly<ReasonException>(() => Backup.Restore(backup));     // 진짜라면 여기서 다시 켜져 돌아오지 않는다
        Assert.IsNotNull(swapped);
        Assert.AreEqual(Json(saved), swapped[0]);
        Assert.AreEqual(Json(saved), swapped[1], "사본이 옛 내용이면 손상됐을 때 옛것으로 돌아간다");
        Assert.AreEqual(playlists, swapped[2]);
    }

    [TestMethod, Feature("저장-6")]
    public async Task 다시_켤_수_없으면_지금_것을_모두_되돌려_놓는다()
    {
        string file = _folder["a.cmpbackup"];
        await Backup.ExportAsync(With(@"C:\백업.mp3"), file);
        With(@"C:\지금.mp3").Save();
        AppSettings.FinishCopy();
        SavedPlaylists.Save([new("지금", [@"C:\a.mp3"])]);
        string[] files = [Main, Copy, Playlists];
        var before = files.Select(File.ReadAllText).ToList();
        Backup.RestartApp = () => throw new InvalidOperationException();
        var backup = await Backup.ReadAsync(file);
        var error = Assert.ThrowsExactly<ReasonException>(() => Backup.Restore(backup));
        Assert.AreEqual(Strings.CannotRestart, error.Message);
        CollectionAssert.AreEqual(before, files.Select(File.ReadAllText).ToList());
        Assert.AreEqual(0, Directory.GetFiles(Setup.DataFolder, "*.new").Length);
    }

    [TestMethod, Feature("저장-6")]
    public async Task 바꾸다가_실패해도_지금_것이_그대로다()
    {
        string file = _folder["a.cmpbackup"];
        SavedPlaylists.Save([new("백업", [@"C:\b.mp3"])]);
        await Backup.ExportAsync(With(@"C:\백업.mp3"), file);
        With(@"C:\지금.mp3").Save();
        AppSettings.FinishCopy();
        SavedPlaylists.Save([new("지금", [@"C:\a.mp3"])]);
        string[] files = [Main, Copy, Playlists];
        var before = files.Select(File.ReadAllText).ToList();
        bool restarted = false;
        Backup.RestartApp = () => restarted = true;
        var backup = await Backup.ReadAsync(file);
        using (File.Open(Playlists, FileMode.Open, FileAccess.Read, FileShare.Read))      // 마지막에 바꾸는 파일을 다른 프로그램이 잡고 있다
            Assert.Throws<Exception>(() => Backup.Restore(backup));
        Assert.IsFalse(restarted);
        CollectionAssert.AreEqual(before, files.Select(File.ReadAllText).ToList());
    }

    [TestMethod, Feature("저장-6")]
    public async Task 재생목록이_없는_백업은_지금_재생목록을_지우지_않는다()
    {
        string file = _folder["a.cmpbackup"];
        await Backup.ExportAsync(With(@"C:\a.mp3"), file);
        SavedPlaylists.Save([new("지금", [@"C:\a.mp3"])]);
        int? left = null;
        Backup.RestartApp = () => left = SavedPlaylists.Load().Count;
        var backup = await Backup.ReadAsync(file);
        Assert.IsNull(backup.Playlists);
        Assert.ThrowsExactly<ReasonException>(() => Backup.Restore(backup));
        Assert.AreEqual(1, left);
    }

    [TestMethod, Feature("저장-6")]
    public async Task 손상된_재생목록은_읽을_수_있는_것만_내보낸다()
    {
        Put(Playlists, """{"Playlists":[{"Name":"가","Files":["C:\\a.mp3"]},null]}""");
        string file = _folder["a.cmpbackup"];
        Assert.AreEqual(1, await Backup.ExportAsync(With(), file));
        Assert.IsNotNull((await Backup.ReadAsync(file)).Playlists);
    }

    [TestMethod, Feature("저장-6")]
    public async Task 내보내지_못하면_지난_백업을_지킨다()
    {
        string file = _folder["a.cmpbackup"];
        await Backup.ExportAsync(With(@"C:\a.mp3"), file);
        byte[] before = File.ReadAllBytes(file);
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsAsync<Exception>(() => Backup.ExportAsync(With(), file));
        CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
        Assert.IsFalse(File.Exists(file + ".tmp"));
    }

    [TestMethod, Feature("저장-6")]
    public async Task 쓸_수_없는_백업은_이유를_말하고_아무것도_바꾸지_않는다()
    {
        string good = _folder["good.cmpbackup"];
        await Backup.ExportAsync(With(@"C:\a.mp3"), good);
        byte[] data = File.ReadAllBytes(good);
        File.WriteAllBytes(_folder["cut"], data[..(data.Length / 2)]);
        File.WriteAllText(_folder["text"], "백업이 아닌 파일");
        File.WriteAllBytes(_folder["empty"], []);
        Zip("other", """{"Kind":"다른 프로그램","Version":1}""");
        Zip("nosettings", """{"Kind":"CMP backup","Version":1,"Files":{}}""");
        Zip("badsettings", """{"Kind":"CMP backup","Version":1,"Files":{"settings.json":"e30x"}}""");
        Zip("newer", """{"Kind":"CMP backup","Version":2,"Files":"다른 형식"}""");
        foreach (string name in new[] { "cut", "text", "empty", "other", "nosettings", "badsettings" })
        {
            var error = await Assert.ThrowsExactlyAsync<ReasonException>(() => Backup.ReadAsync(_folder[name]), name);
            Assert.AreEqual(Strings.NotBackup, error.Message, name);
        }
        Assert.AreEqual(Strings.NewerBackup, (await Assert.ThrowsExactlyAsync<ReasonException>(() => Backup.ReadAsync(_folder["newer"]))).Message);
        Assert.IsFalse(File.Exists(Main));

        void Zip(string name, string json)
        {
            using var zip = new System.IO.Compression.GZipStream(File.Create(_folder[name]), System.IO.Compression.CompressionLevel.Fastest);
            zip.Write(System.Text.Encoding.UTF8.GetBytes(json));
        }
    }
}
