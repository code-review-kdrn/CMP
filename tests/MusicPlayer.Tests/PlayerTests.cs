using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using NAudio.Wave;

namespace MusicPlayer.Tests;

/// <summary>곡을 고르는 순서. 멈춘 채로 곡만 넘기므로 소리 장치가 없어도 된다.</summary>
[TestClass]
public class PlayOrderTests
{
    private readonly TempFolder _folder = new();

    // 넘길 때 파일이 있는지 보므로 빈 파일이라도 있어야 한다
    private Player With(string names)
    {
        var player = Ui.NewPlayer();
        player.Insert(0, names.Split(' ').Select(n =>
        {
            File.WriteAllBytes(_folder[n + ".mp3"], []);
            return Songs.Make(_folder[n + ".mp3"]);
        }).ToList());
        return player;
    }

    private static string Now(Player player) => Path.GetFileNameWithoutExtension(player.Current?.FilePath) ?? "";
    private static string Step(Player player, int times, Action step) => string.Join(" ", Enumerable.Range(0, times).Select(_ => { step(); return Now(player); }));

    [TestMethod, Feature("재생-3")]
    public Task 다음과_이전은_목록_순서대로_가고_끝에서_돈다() => Ui.Run(() =>
    {
        var player = With("a b c");
        Assert.AreEqual("a", Now(player), "처음 넣은 곡이 골라진다");
        Assert.AreEqual("b c a", Step(player, 3, player.Next));
        Assert.AreEqual("c b a", Step(player, 3, player.SkipBack));
        Assert.IsFalse(player.IsPlaying, "멈춰 있었는데 재생됨");
    });

    [TestMethod, Feature("재생-3", "재생-9")]
    public Task 없는_파일은_앞으로도_뒤로도_건너뛴다() => Ui.Run(() =>
    {
        var player = With("a b c d");
        File.Delete(_folder["b.mp3"]);
        File.Delete(_folder["c.mp3"]);
        Assert.AreEqual("d a", Step(player, 2, player.Next));
        Assert.AreEqual("d a", Step(player, 2, player.SkipBack));
        Assert.IsTrue(player.Tracks[1].IsMissing && player.Tracks[2].IsMissing);
        foreach (string file in Directory.GetFiles(_folder.FullPath)) File.Delete(file);
        player.Next();      // 모두 없어도 끝없이 찾지 않는다
    });

    [TestMethod, Feature("재생-3")]
    public Task 빈_목록에서는_아무_일도_없다() => Ui.Run(() =>
    {
        var player = Ui.NewPlayer();
        player.Next(); player.Previous(); player.SkipBack(); player.Toggle(); player.Stop(); player.Seek(TimeSpan.FromSeconds(1));
        Assert.IsNull(player.Current);
        Assert.IsNull(player.Peek(false));
        Assert.IsFalse(player.IsPlaying);
    });

    [TestMethod, Feature("재생-4")]
    public Task 셔플은_한_바퀴에_모든_곡을_한_번씩_고른다() => Ui.Run(() =>
    {
        for (int round = 0; round < 20; round++)
        {
            var player = With("a b c d e f");
            player.Shuffle = true;
            string first = Now(player) + " " + Step(player, 5, player.Next);
            Assert.AreEqual("a b c d e f", string.Join(" ", first.Split(' ').Order()), first);
            string last = Now(player);
            player.Next();
            Assert.AreNotEqual(last, Now(player), "바퀴가 바뀔 때 같은 곡이 이어짐");
        }
    });

    [TestMethod, Feature("재생-4")]
    public Task 셔플에서_들은_순서를_되짚고_다시_따라온다() => Ui.Run(() =>
    {
        for (int round = 0; round < 20; round++)
        {
            var player = With("a b c d e f");
            player.Shuffle = true;
            string[] heard = [Now(player), .. Step(player, 4, player.Next).Split(' ')];
            Assert.AreEqual(string.Join(" ", heard.Reverse().Skip(1)), Step(player, 4, player.SkipBack));
            Assert.AreEqual(string.Join(" ", heard.Skip(1)), Step(player, 4, player.Next));
        }
    });

    [TestMethod, Feature("재생-4")]
    public Task 미리_보여준_곡이_실제로_나온다() => Ui.Run(() =>
    {
        foreach (bool shuffle in new[] { false, true })
        {
            var player = With("a b c d e");
            player.Shuffle = shuffle;
            for (int i = 0; i < 30; i++)
            {
                bool back = i % 3 == 2;
                var expected = player.Peek(back);
                if (back) player.SkipBack(); else player.Next();
                if (expected is not null) Assert.AreEqual(expected, player.Current, $"셔플 {shuffle}, {i}번째");
            }
        }
    });

    [TestMethod, Feature("재생-6")]
    public Task 예약한_곡이_다음에_한_번만_나온다() => Ui.Run(() =>
    {
        foreach (bool shuffle in new[] { false, true })
        {
            var player = With("a b c d e");
            player.Shuffle = shuffle;
            var track = player.Tracks[3];
            player.Reserved = track;
            Assert.IsTrue(track.IsReserved);
            player.Next();
            Assert.AreEqual("d", Now(player));
            Assert.IsNull(player.Reserved);
            Assert.IsFalse(track.IsReserved);
            if (!shuffle) Assert.AreEqual("e", Step(player, 1, player.Next));
        }
    });

    [TestMethod, Feature("재생-6")]
    public Task 예약한_곡이_없어지면_예약을_푼다() => Ui.Run(() =>
    {
        var player = With("a b c d");
        player.Reserved = player.Tracks[2];
        player.Remove([player.Tracks[2]]);
        Assert.IsNull(player.Reserved);
        player.Reserved = player.Tracks[2];
        File.Delete(_folder["d.mp3"]);
        Assert.AreEqual("b", Step(player, 1, player.Next));
        Assert.IsNull(player.Reserved);
    });
}

/// <summary>실제로 재생한다. 사용자가 듣는 소리에 섞이지 않게 음량은 늘 0이다.</summary>
[TestClass]
public class PlaybackTests
{
    private readonly TempFolder _folder = new();

    private static Track Read(string path) => new(SongInfo.Read(path) ?? SongInfo.Unread(path));

    private static (Player Player, List<Exception> Errors) Start(bool fade, params string[] paths)
    {
        Wait.NeedsDevice();
        var player = Ui.NewPlayer(fade);
        var errors = new List<Exception>();
        player.Failed += errors.Add;
        player.Insert(0, paths.Select(Read).ToList());
        return (player, errors);
    }

    private static Task Sounding(Player player, double after = 0.15) =>
        Wait.Until(() => player.IsPlaying && player.Position.TotalSeconds >= after, $"{after}초까지 재생");

    [TestMethod, Feature("재생-1", "소리-5")]
    [DataRow(false)]
    [DataRow(true)]
    public Task 재생하고_멈추고_이어_듣고_정지한다(bool fade) => Ui.Run(async () =>
    {
        var (player, errors) = Start(fade, Repository.Audio("sweep.flac"));
        int changed = 0;
        player.StateChanged += () => changed++;
        player.Toggle();
        await Sounding(player);
        player.Toggle();
        Assert.IsFalse(player.IsPlaying);
        await Task.Delay(fade ? 800 : 200);
        var at = player.Position;
        await Task.Delay(300);
        Assert.AreEqual(at, player.Position, "멈췄는데 자리가 움직임");
        player.Toggle();
        await Sounding(player, at.TotalSeconds + 0.1);
        player.Stop();
        Assert.IsFalse(player.IsPlaying);
        Assert.AreEqual(TimeSpan.Zero, player.Position);
        Assert.AreEqual(3, changed - 1);       // 재생, 멈춤, 재생, 정지
        Assert.AreEqual(0, errors.Count);
    });

    [TestMethod, Feature("재생-1", "소리-1")]
    [DataRow("sweep.flac")]
    [DataRow("sweep-96k24.flac")]
    [DataRow("sweep-cbr.mp3")]
    [DataRow("sweep-nolength.mp3")]
    [DataRow("sweep-aac.m4a")]
    [DataRow("sweep-alac.m4a")]
    [DataRow("sweep.aac")]
    [DataRow("sweep.wav")]
    [DataRow("sweep.wma")]
    [DataRow("sweep-vorbis.ogg")]
    [DataRow("sweep-opus.ogg")]
    [DataRow("six.flac")]
    [DataRow("six.ogg")]
    [DataRow("eight.opus")]
    public Task 형식마다_공유_모드로_재생된다(string name) => Ui.Run(async () =>
    {
        var (player, errors) = Start(false, Repository.Audio(name));
        player.Play(0);
        await Sounding(player);
        Assert.AreEqual(0, errors.Count);
    });

    [TestMethod, Feature("재생-2")]
    public Task 옮긴_자리부터_재생하고_범위를_벗어나지_않는다() => Ui.Run(async () =>
    {
        var (player, _) = Start(false, Repository.Audio("sweep.flac"));
        player.Seek(TimeSpan.FromSeconds(4));       // 재생하기 전에 옮긴 자리도 지킨다
        Assert.AreEqual(4, player.Position.TotalSeconds, 0.01);
        player.Toggle();
        await Sounding(player, 4.1);
        Assert.IsTrue(player.Position.TotalSeconds < 6);
        player.SeekBy(-100);
        Assert.IsTrue(player.Position.TotalSeconds < 0.2);
        player.Seek(TimeSpan.FromSeconds(7));
        await Sounding(player, 7.1);
        player.SeekBy(-5);
        Assert.IsTrue(player.Position.TotalSeconds is > 1.9 and < 3, $"{player.Position}");
    });

    [TestMethod, Feature("재생-2", "재생-3")]
    public Task 이전은_3초가_지났으면_곡의_처음으로_간다() => Ui.Run(async () =>
    {
        var (player, _) = Start(false, _folder.Copy("a.flac"), Repository.Audio("sweep.flac"));
        player.Play(1);
        await Sounding(player);
        player.Seek(TimeSpan.FromSeconds(5));
        await Sounding(player, 5.05);
        player.Previous();
        Assert.AreEqual(1, player.Index);
        Assert.IsTrue(player.Position.TotalSeconds < 1);
        player.Previous();
        Assert.AreEqual(0, player.Index);
        Assert.IsTrue(player.IsPlaying);
    });

    [TestMethod, Feature("재생-3", "소리-1")]
    public Task 끝나면_형식이_다른_다음_곡으로_이어지고_마지막에서_멈춘다() => Ui.Run(async () =>
    {
        var (player, errors) = Start(true, Repository.Audio("blip.flac"), Repository.Audio("blip.ogg"), _folder.Copy("c.flac"));
        var heard = new List<int>();
        player.TrackChanged += () => heard.Add(player.Index);
        player.Play(0);
        await Wait.Until(() => !player.IsPlaying, "마지막 곡까지 재생", 10);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 2 }, heard, "재생한 순서: " + string.Join(" ", heard));
        Assert.AreEqual(TimeSpan.Zero, player.Position);
        Assert.AreEqual(0, errors.Count);
    });

    [TestMethod, Feature("재생-5")]
    public Task 반복은_끝에서_처음으로_가거나_같은_곡을_되풀이한다() => Ui.Run(async () =>
    {
        var (player, _) = Start(false, Repository.Audio("blip.flac"), Repository.Audio("blip.ogg"));
        var heard = new List<int>();
        player.TrackChanged += () => heard.Add(player.Index);
        player.Repeat = RepeatMode.All;
        player.Play(1);
        await Wait.Until(() => heard.Count >= 3, "전체 반복", 8);
        CollectionAssert.AreEqual(new[] { 1, 0, 1 }, heard[..3]);

        player.Repeat = RepeatMode.One;
        heard.Clear();
        player.Play(0);
        await Wait.Until(() => heard.Count >= 3, "한 곡 반복", 8);
        CollectionAssert.AreEqual(new[] { 0, 0, 0 }, heard[..3]);
        Assert.IsTrue(player.IsPlaying);

        player.Reserved = player.Tracks[1];     // 한 곡 반복이어도 예약한 곡이 먼저다
        heard.Clear();
        await Wait.Until(() => heard.Count >= 1, "예약한 곡", 5);
        Assert.AreEqual(1, heard[0]);
    });

    [TestMethod, Feature("재생-3", "재생-7")]
    public Task 페이드하며_빨리_넘겨도_마지막에_고른_곡이_나온다() => Ui.Run(async () =>
    {
        var (player, errors) = Start(true, Repository.Audio("sweep.flac"), Repository.Audio("sweep-vorbis.ogg"), Repository.Audio("sweep.aac"), Repository.Audio("sweep-cbr.mp3"));
        player.Play(0);
        for (int i = 0; i < 11; i++) { player.Next(); await Task.Delay(i * 15); }
        Assert.AreEqual(3, player.Index);
        await Sounding(player);
        Assert.AreEqual(0, errors.Count);
    });

    [TestMethod, Feature("재생-9")]
    public Task 열_수_없는_곡은_이유를_알리고_멈춘다() => Ui.Run(async () =>
    {
        string broken = _folder["깨짐.flac"];
        File.WriteAllText(broken, "음악이 아니다");
        var (player, errors) = Start(false, broken, Path.Combine(_folder.FullPath, "없음.mp3"), Repository.Audio("blip.flac"));
        player.Play(0);
        await Wait.Until(() => errors.Count == 1, "깨진 파일의 오류");
        Assert.AreEqual(Strings.UnsupportedFile, Reasons.Of(errors[0]));
        Assert.IsFalse(player.IsPlaying);
        player.Play(1);
        await Wait.Until(() => errors.Count == 2, "없는 파일의 오류");
        Assert.AreEqual(Strings.FileMissing, Reasons.Of(errors[1]));
        Assert.IsTrue(player.Current!.IsMissing);
        player.Play(2);
        await Sounding(player);
    });

    [TestMethod, Feature("재생-9")]
    public Task 없던_파일이_돌아오면_표시를_지우고_알린다() => Ui.Run(async () =>
    {
        string path = _folder["a.flac"];
        var (player, _) = Start(false, path);
        player.Tracks[0].IsMissing = true;
        int returned = 0;
        player.Returned += () => returned++;
        _folder.Copy("a.flac");
        player.Play(0);
        await Wait.Until(() => returned == 1, "돌아온 파일 알림");
        Assert.IsFalse(player.Current!.IsMissing);
    });

    [TestMethod, Feature("재생-8")]
    public async Task 음량은_제곱으로_적용되고_0이면_소리가_없다()
    {
        Wait.NeedsDevice();
        using var engine = await AudioEngine.OpenAsync(Repository.Audio("sweep.wav"), default, Task.CompletedTask, default);
        var source = (ISampleProvider)engine;       // 장치가 소리를 가져가는 곳에서 직접 꺼내 본다
        float[] buffer = new float[4410];
        double Loud(double volume)
        {
            engine.Volume = volume;
            Assert.AreEqual(buffer.Length, source.Read(buffer, 0, buffer.Length));
            return Math.Sqrt(buffer.Average(v => v * v));
        }
        double full = Loud(1);
        Assert.IsTrue(full > 0.2);
        Assert.AreEqual(0.25, Loud(0.5) / full, 0.02);
        Assert.AreEqual(0, Loud(0));
    }
}
