using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Library;
using MusicPlayer.Playback;
using MusicPlayer.Settings;

namespace MusicPlayer.Tests;

/// <summary>목록을 바꾸는 계산. 파일도 소리도 필요 없다.</summary>
[TestClass]
public class ListTests
{
    private static Player With(string names)
    {
        var player = Ui.NewPlayer();
        player.Insert(0, names.Split(' ').Select(n => Songs.Make($@"C:\없음\{n}.mp3")).ToList());
        return player;
    }

    private static List<Track> Pick(Player player, string names) => [.. names.Split(' ').Select(n => player.Tracks.Single(t => t.Title == n))];

    [TestMethod, Feature("목록-6")]
    [DataRow("a", 2, "b a c d e")]
    [DataRow("a", 0, "a b c d e")]
    [DataRow("a", 1, "a b c d e")]
    [DataRow("e", 0, "e a b c d")]
    [DataRow("a c", 4, "b d a c e")]
    [DataRow("a e", 3, "b c a e d")]
    [DataRow("b d", 0, "b d a c e")]
    [DataRow("b d", 5, "a c e b d")]
    [DataRow("d b", 5, "a c e b d")]
    [DataRow("a b c d e", 3, "a b c d e")]
    public Task 여러_곡을_고른_자리로_옮긴다(string moved, int gap, string expected) => Ui.Run(() =>
    {
        var player = With("a b c d e");
        var current = player.Current;
        player.Move(Pick(player, moved), gap);
        Assert.AreEqual(expected, player.Tracks.Names());
        Assert.AreEqual(current, player.Current, "옮기기만 했는데 지금 곡이 바뀜");
    });

    [TestMethod, Feature("목록-6")]
    public Task 아무렇게나_골라_옮겨도_쉬운_계산과_같다() => Ui.Run(() =>
    {
        var random = new Random(20261231);
        for (int round = 0; round < 500; round++)
        {
            var player = With("a b c d e f g h");
            var before = player.Tracks.ToList();
            var picked = before.Where(_ => random.Next(3) == 0).ToList();
            int gap = random.Next(before.Count + 1);
            // 쉬운 계산: 고른 곡을 빼고, gap 앞에 남은 곡들 바로 뒤에 넣는다
            var expected = before.Except(picked).ToList();
            expected.InsertRange(before.Take(gap).Except(picked).Count(), picked);
            player.Move(picked, gap);
            Assert.AreEqual(expected.Names(), player.Tracks.Names(), $"{picked.Names()} → {gap}");
        }
    });

    [TestMethod, Feature("목록-5")]
    public Task 지운_곡만_빠지고_지금_곡은_이어진다() => Ui.Run(() =>
    {
        var player = With("a b c d e");
        player.Select(2);
        player.Remove(Pick(player, "a d"));
        Assert.AreEqual("b c e", player.Tracks.Names());
        Assert.AreEqual("c", player.Current!.Title);
        player.Remove(Pick(player, "c"));
        Assert.AreEqual("e", player.Current!.Title, "지금 곡을 지우면 그다음 곡");
        player.Remove(Pick(player, "e"));
        Assert.AreEqual("b", player.Current!.Title, "맨 끝이었으면 첫 곡");
        player.Remove([.. player.Tracks]);
        Assert.IsNull(player.Current);
        Assert.AreEqual(-1, player.Index);
    });

    [TestMethod, Feature("목록-1")]
    public Task 넣어도_지금_곡은_그대로다() => Ui.Run(() =>
    {
        var player = With("b d");
        var current = player.Current!;
        player.Insert(0, [Songs.Make(@"C:\없음\a.mp3")]);
        player.Surround(current, [], [Songs.Make(@"C:\없음\c.mp3")]);
        Assert.AreEqual("a b c d", player.Tracks.Names());
        Assert.AreEqual(current, player.Current);
        Track e = Songs.Make(@"C:\없음\e.mp3"), bb = Songs.Make(@"C:\없음\bb.mp3");
        player.Merge([player.Tracks[0], player.Tracks[1], bb, player.Tracks[2], player.Tracks[3], e]);
        Assert.AreEqual("a b bb c d e", player.Tracks.Names());
        Assert.AreEqual(1, player.Index);
    });

    // ------------------------------------------------------------ 정렬

    private static string Sorted(int by, int direction, params Track[] tracks)
    {
        // 처음 순서가 달라도 결과가 같아야 한다
        string sorted = PlaylistOrder.Sort(tracks, by, direction).Names();
        Assert.AreEqual(sorted, PlaylistOrder.Sort(tracks.Reverse(), by, direction).Names(), "처음 순서에 따라 결과가 다름");
        return sorted;
    }

    [TestMethod, Feature("목록-7")]
    public void 가수와_제목과_파일명_순서로_정렬한다()
    {
        Track[] tracks =
        [
            Songs.Make(@"C:\1\10.mp3", "나", "2번"), Songs.Make(@"C:\1\2.mp3", "가", "10번"), Songs.Make(@"C:\1\1.mp3", "가", "9번"),
            Songs.Make(@"C:\1\x.mp3", null, "1번"),
        ];
        Assert.AreEqual("1 2 10 x", Sorted(PlaylistOrder.ByArtist, PlaylistOrder.Ascending, tracks));
        Assert.AreEqual("10 1 2 x", Sorted(PlaylistOrder.ByArtist, PlaylistOrder.Descending, tracks), "가수를 모르는 곡은 언제나 맨 뒤");
        Assert.AreEqual("x 10 1 2", Sorted(PlaylistOrder.ByTitle, PlaylistOrder.Ascending, tracks));
        Assert.AreEqual("2 1 10 x", Sorted(PlaylistOrder.ByTitle, PlaylistOrder.Descending, tracks));
        Assert.AreEqual("1 2 10 x", Sorted(PlaylistOrder.ByFileName, PlaylistOrder.Ascending, tracks), "2가 10보다 앞");
        Assert.AreEqual("x 10 2 1", Sorted(PlaylistOrder.ByFileName, PlaylistOrder.Descending, tracks));
    }

    [TestMethod, Feature("목록-7")]
    public void 앨범_안은_늘_실린_순서다()
    {
        Track[] tracks =
        [
            Songs.Make(@"C:\1\b2.mp3", "가", album: "나앨범", number: 2), Songs.Make(@"C:\1\b10.mp3", "가", album: "나앨범", number: 10), Songs.Make(@"C:\1\b1.mp3", "가", album: "나앨범", number: 1),
            Songs.Make(@"C:\2\a2.mp3", "가", album: "가앨범", number: 1, disc: 2), Songs.Make(@"C:\2\a1.mp3", "가", album: "가앨범", number: 9, disc: 1),
            Songs.Make(@"C:\3\none.mp3", "가"), Songs.Make(@"C:\4\z.mp3", "하", album: "앨범", number: 1), Songs.Make(@"C:\5\unknown.mp3"),
        ];
        Assert.AreEqual("a1 a2 b1 b2 b10 none z unknown", Sorted(PlaylistOrder.ByAlbum, PlaylistOrder.Ascending, tracks));
        Assert.AreEqual("z a1 a2 b1 b2 b10 none unknown", Sorted(PlaylistOrder.ByAlbum, PlaylistOrder.Descending, tracks), "방향은 가수에만 적용된다");
    }

    // ------------------------------------------------------------ 번호가 이어지는 곡

    [TestMethod, Feature("목록-3")]
    [DataRow("02 - b.mp3", "01 - a.mp3|02 - b.mp3|03 - c.mp3|05 - e.mp3", "01 - a.mp3", "03 - c.mp3")]
    [DataRow("드라마 2화.mp3", "드라마 1화.mp3|드라마 2화.mp3|드라마 3화.mp3|다른 4화.mp3", "드라마 1화.mp3", "드라마 3화.mp3")]
    [DataRow("1-02.mp3", "1-01.mp3|1-02.mp3|2-02.mp3|2-03.mp3", "1-01.mp3", "")]
    [DataRow("7 rings.mp3", "7 rings.mp3|8 Letters.mp3", "", "")]
    [DataRow("2NE1.mp3", "2NE1.mp3|3NE1 아님.mp3", "", "")]
    [DataRow("노래.mp3", "노래.mp3|노래 2.mp3", "", "")]
    [DataRow("09.mp3", "08.mp3|09.mp3|10.mp3|11.mp3", "08.mp3", "10.mp3|11.mp3")]
    [DataRow("01 a.mp3", "01 a.mp3|02 b.mp3|02 b.flac|03 c.mp3", "", "02 b.mp3|03 c.mp3")]
    public void 번호가_이어지는_곡만_찾는다(string name, string folder, string before, string after)
    {
        var (front, back) = NumberedFiles.Around(name, folder.Split('|'));
        Assert.AreEqual(before, string.Join("|", front));
        Assert.AreEqual(after, string.Join("|", back));
    }

    // ------------------------------------------------------------ 검색

    [TestMethod, Feature("목록-8")]
    [DataRow("스텔라", true)]
    [DataRow("스테", true, DisplayName = "쓰는 중인 글자")]
    [DataRow("STELLA", true)]
    [DataRow("ｓｔｅ", true, DisplayName = "전각")]
    [DataRow("장 스텔", true, DisplayName = "두 낱말이 가수와 제목에 따로")]
    [DataRow("스텔라 없음", false)]
    public void 제목과_가수에서_찾는다(string typed, bool found)
    {
        var track = Songs.Make(@"C:\a.mp3", "스텔라 장", "Stella 노래");
        Assert.AreEqual(found, track.Matches([.. typed.Split(' ').Select(Track.Searchable)]));
    }
}

/// <summary>실제 파일을 넣고, 열고, 저장된 목록을 다시 불러온다.</summary>
[TestClass]
public class LibraryTests : CleanData
{
    private readonly TempFolder _folder = new();
    private Player _player = null!;
    private AppSettings _settings = null!;

    private async Task<MusicLibrary> OpenAsync(AppSettings? settings = null)
    {
        _player = Ui.NewPlayer();
        _settings = settings ?? new AppSettings { SortBy = PlaylistOrder.ByFileName };
        var library = new MusicLibrary(_player, _settings, SongCache.Load());
        await library.RestoreAsync();
        return library;
    }

    private string Names => _player.Tracks.Names();
    private string SavedNames => AppSettings.Load().Files.Select(f => Songs.Make(f)).Names();
    private string[] Add(params string[] names) => [.. names.Select(n => _folder.Copy(n))];

    [TestMethod, Feature("목록-1", "저장-1")]
    public Task 폴더를_넣으면_음악만_이름순으로_들어가고_저장된다() => Ui.Run(async () =>
    {
        Add("10.flac", "2.flac", @"안쪽\1.flac");
        File.WriteAllText(_folder["메모.txt"], "");
        File.WriteAllText(_folder["3.flac"], "음악이 아니다");
        var library = await OpenAsync();
        Assert.AreEqual((3, 0), await library.AddAsync([_folder.FullPath], false, false));
        Assert.AreEqual("2 10 1", Names, "깨진 파일 하나 때문에 다른 곡까지 빠지면 안 된다");
        Assert.AreEqual(Names, SavedNames);
        Assert.IsFalse(_player.IsPlaying);
    });

    [TestMethod, Feature("목록-1")]
    public Task 이미_있는_곡은_다시_넣지_않는다() => Ui.Run(async () =>
    {
        string[] files = Add("a.flac", "b.flac", "c.flac");
        var library = await OpenAsync();
        await library.AddAsync([files[0]], false, false);
        Assert.AreEqual((2, 1), await library.AddAsync([files[0].ToUpperInvariant(), files[1], files[2], files[2]], false, false));
        Assert.AreEqual("a b c", Names);
    });

    [TestMethod, Feature("목록-1")]
    public Task 정렬된_목록이면_순서에_맞는_자리에_넣는다() => Ui.Run(async () =>
    {
        string[] files = Add("a.flac", "b.flac", "c.flac", "d.flac", "0.flac");
        var library = await OpenAsync();
        await library.AddAsync([files[1], files[3]], false, true);
        await library.AddAsync([files[0], files[2]], false, true);
        Assert.AreEqual("a b c d", Names);
        library.Move([_player.Tracks[3]], 0);
        await library.AddAsync([files[4]], false, true);
        Assert.AreEqual("d a b c 0", Names, "순서를 직접 바꾼 목록이면 맨 끝");
    });

    [TestMethod, Feature("목록-1")]
    public Task 놓은_자리에_넣는다() => Ui.Run(async () =>
    {
        string[] files = Add("a.flac", "b.flac", "x.flac", "y.flac");
        var library = await OpenAsync();
        await library.AddAsync([files[0], files[1]], false, false);
        await library.AddAsync([files[2], files[3]], false, false, _player.Tracks[1]);
        Assert.AreEqual("a x y b", Names);
        Assert.AreEqual(Names, SavedNames);
    });

    [TestMethod, Feature("목록-1", "정보-6")]
    public Task 내려받는_중인_파일도_넣는다() => Ui.Run(async () =>
    {
        string[] files = Add("a.flac", "b.flac");
        var library = await OpenAsync();
        using (File.Open(files[1], FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) await library.AddAsync(files, false, false);
        Assert.AreEqual("a b", Names);
        Assert.IsTrue(_player.Tracks[1].Info.IsStale, "다 받은 뒤 다시 읽어야 한다");
    });

    [TestMethod, Feature("목록-3")]
    public Task 한_곡을_넣으면_번호가_이어지는_곡도_넣는다() => Ui.Run(async () =>
    {
        string[] files = Add("01 - 가.flac", "02 - 나.flac", "03 - 다.flac", "05 - 마.flac");
        var library = await OpenAsync();
        _settings.AddNumbered = true;
        Assert.AreEqual((3, 0), await library.AddAsync([files[1]], false, false));
        Assert.AreEqual(3, _player.Tracks.Count);
        CollectionAssert.AreEqual(files[..3], _player.Tracks.Select(t => t.FilePath).ToArray());
    });

    [TestMethod, Feature("목록-4")]
    public Task 새로_만들기로_열면_목록을_바꾸고_재생한다() => Ui.Run(async () =>
    {
        Wait.NeedsDevice();
        string[] files = Add("a.flac", "b.flac", "c.flac");
        var library = await OpenAsync();
        await library.AddAsync([files[0]], false, false);
        Assert.AreEqual(2, await library.OpenAsync([files[1], files[2]], true, change => change()));
        Assert.AreEqual("b c", Names);
        Assert.IsTrue(_player.IsPlaying);
        Assert.AreEqual(0, _player.Index);
        Assert.AreEqual("b c", SavedNames);
    });

    [TestMethod, Feature("목록-4")]
    public Task 재생할_수_없는_파일을_열면_듣던_목록을_지킨다() => Ui.Run(async () =>
    {
        string good = _folder.Copy("a.flac"), bad = _folder["bad.flac"];
        File.WriteAllText(bad, "음악이 아니다");
        var library = await OpenAsync();
        await library.AddAsync([good], false, false);
        Assert.AreEqual(0, await library.OpenAsync([bad], true, change => change()));
        Assert.AreEqual("a", Names);
        Assert.AreEqual("a", SavedNames);
    });

    [TestMethod, Feature("목록-4")]
    public Task 듣던_곡이_든_여러_곡을_열면_끊지_않는다() => Ui.Run(async () =>
    {
        Wait.NeedsDevice();
        string[] files = [_folder.Copy("a.flac"), _folder.Copy("b.flac", from: "sweep.flac"), _folder.Copy("c.flac")];
        var library = await OpenAsync();
        await library.AddAsync([files[1]], true, false);
        await Wait.Until(() => _player.Position.TotalSeconds > 0.3, "재생");
        var playing = _player.Current;
        await library.OpenAsync(files, true, change => change());
        Assert.AreEqual("a b c", Names);
        Assert.AreEqual(playing, _player.Current);
        Assert.IsTrue(_player.IsPlaying && _player.Position.TotalSeconds >= 0.3, "듣던 곡이 처음으로 돌아감");
    });

    [TestMethod, Feature("목록-5", "목록-6", "저장-1")]
    public Task 지우고_옮긴_목록이_다시_켜도_그대로다() => Ui.Run(async () =>
    {
        string[] files = Add("a.flac", "b.flac", "c.flac", "d.flac");
        var library = await OpenAsync();
        await library.AddAsync(files, false, false);
        library.Remove([_player.Tracks[1]]);
        library.Move([_player.Tracks[0]], 3);
        _player.Select(1);
        library.RememberCurrent();
        _settings.Save();
        Assert.AreEqual("c d a", Names);
        Assert.IsTrue(files.All(File.Exists), "목록에서만 빼야 하는데 파일이 지워짐");

        await OpenAsync(AppSettings.Load());
        Assert.AreEqual("c d a", Names);
        Assert.AreEqual("d", _player.Current!.Title);
        Assert.IsFalse(_player.IsPlaying);
    });

    [TestMethod, Feature("목록-10", "저장-1")]
    public Task 다시_켤_때_없는_파일도_목록에_남기고_묻는다() => Ui.Run(async () =>
    {
        string[] files = Add("a.flac", "b.flac", "c.flac");
        var library = await OpenAsync();
        await library.AddAsync(files, false, false);
        File.Delete(files[1]);

        library = await OpenAsync(AppSettings.Load());
        List<Track>? asked = null;
        library.MissingFound += tracks => asked = tracks;
        await library.CheckAsync();
        Assert.AreEqual("a b c", Names);
        Assert.AreEqual("b", asked!.Names());
        library.KeepMissing(asked!);
        await library.CheckAsync();
        Assert.AreEqual(0, asked!.Count, "그대로 두기로 했으면 다시 묻지 않는다");

        _folder.Copy("b.flac");
        await library.CheckAsync();
        Assert.IsFalse(_player.Tracks[1].IsMissing);
        Assert.AreEqual(0, _settings.KeptMissing.Count);
    });

    [TestMethod, Feature("목록-1", "저장-1")]
    public Task 불러오기_전에는_지난_목록을_지우지_않는다() => Ui.Run(() =>
    {
        string[] files = Add("a.flac", "b.flac");
        new AppSettings { Files = [.. files] }.Save();
        _player = Ui.NewPlayer();
        _settings = AppSettings.Load();
        var library = new MusicLibrary(_player, _settings, SongCache.Load());
        library.Save();
        library.Sort();
        library.RememberCurrent();
        Assert.AreEqual("a b", SavedNames);
    });

    [TestMethod, Feature("목록-7", "정보-1")]
    public Task 태그를_읽어_앨범_순서로_넣는다() => Ui.Run(async () =>
    {
        string[] files =
        [
            _folder.Copy("x.flac", "셋째", "가수", "앨범", 3), _folder.Copy("y.flac", "첫째", "가수", "앨범", 1), _folder.Copy("z.flac", "둘째", "가수", "앨범", 2),
        ];
        var library = await OpenAsync(new AppSettings { SortBy = PlaylistOrder.ByAlbum });
        await library.AddAsync(files, false, false);
        Assert.AreEqual("첫째 둘째 셋째", string.Join(" ", _player.Tracks.Select(t => t.Title)));
        Assert.AreEqual("가수", _player.Tracks[0].Artist);
    });

    [TestMethod, Feature("정보-6", "정보-1")]
    public Task 밖에서_고친_태그를_다시_읽는다() => Ui.Run(async () =>
    {
        string path = _folder.Copy("a.flac", "옛 제목", "가수");
        var library = await OpenAsync();
        await library.AddAsync([path], false, false);
        using (var file = TagLib.File.Create(path)) { file.Tag.Title = "새 제목"; file.Save(); }
        await library.CheckAsync();
        Assert.AreEqual("새 제목", _player.Tracks[0].Title);
    });
}

[TestClass]
public class TagTextTests
{
    [TestMethod, Feature("정보-2")]
    [DataRow("아이유")]
    [DataRow("좋은 날 (Good Day)")]
    [DataRow("가")]
    public void 깨진_한글을_되돌린다(string text) =>
        Assert.AreEqual(text, TagText.Repair(System.Text.Encoding.Latin1.GetString(System.Text.CodePagesEncodingProvider.Instance.GetEncoding(949)!.GetBytes(text))));

    [TestMethod, Feature("정보-2")]
    [DataRow("Beyoncé")]
    [DataRow("créée")]
    [DataRow("Sigur Rós – Ágætis byrjun")]
    [DataRow("Don’t")]
    [DataRow("아이유")]
    [DataRow("米津玄師")]
    [DataRow("")]
    public void 멀쩡한_글자는_건드리지_않는다(string text) => Assert.AreEqual(text, TagText.Repair(text));
}
