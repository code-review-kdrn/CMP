using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Appearance;
using MusicPlayer.Library;
using TagLib;
using Color = Windows.UI.Color;

namespace MusicPlayer.Tests;

/// <summary>재생 화면과 '파일 정보'에 나오는 형식과 음질.</summary>
[TestClass]
public class TrackInfoTests
{
    private static TrackInfo Read(string path) => TrackInfo.Read(path, SongInfo.Read(path)!.Duration) ?? throw new AssertFailedException($"{path}: 읽지 못함");

    private static int Kbps(string path) => int.Parse(Read(path).Bitrate.Split(' ')[0]);

    [TestMethod, Feature("정보-3")]
    [DataRow("sweep.flac", "FLAC", "무손실 · 44.1 kHz · 16비트 · 모노", "FLAC · 16bit · 44.1 kHz")]
    [DataRow("sweep-96k24.flac", "FLAC", "무손실 · 96 kHz · 24비트 · 스테레오", "FLAC · 24bit · 96 kHz")]
    [DataRow("sweep-alac.m4a", "M4A (ALAC)", "무손실 · 44.1 kHz · 16비트 · 모노", "ALAC · 16bit · 44.1 kHz")]
    [DataRow("sweep-96k24-alac.m4a", "M4A (ALAC)", "무손실 · 96 kHz · 24비트 · 스테레오", "ALAC · 24bit · 96 kHz")]
    [DataRow("sweep.wav", "WAV", "무손실 · 44.1 kHz · 16비트 · 모노", "WAV · 16bit · 44.1 kHz")]
    [DataRow("sweep-aac.m4a", "M4A (AAC)", "손실 압축 · 48 kHz · 모노", "AAC · 96 kbps · 48 kHz")]
    [DataRow("sweep-cbr.mp3", "MP3", "손실 압축 · 44.1 kHz · 모노", "MP3 · 128 kbps · 44.1 kHz")]
    [DataRow("sweep-vorbis.ogg", "OGG (Vorbis)", "손실 압축 · 48 kHz · 모노", "Vorbis · 35 kbps · 48 kHz")]
    [DataRow("sweep-opus.ogg", "OGG (Opus)", "손실 압축 · 48 kHz · 모노", "Opus · 80 kbps · 48 kHz")]
    [DataRow("sweep.opus", "OPUS", "손실 압축 · 48 kHz · 모노", "OPUS · 80 kbps · 48 kHz")]
    [DataRow("sweep.wma", "WMA", "손실 압축 · 44.1 kHz · 모노", "WMA · 96 kbps · 44.1 kHz")]
    [DataRow("six.flac", "FLAC", "무손실 · 48 kHz · 16비트 · 6채널", "FLAC · 16bit · 48 kHz")]
    [DataRow("six.m4a", "M4A (AAC)", "손실 압축 · 48 kHz · 6채널", "AAC · 384 kbps · 48 kHz")]
    public void 형식과_음질이_맞게_나온다(string name, string format, string quality, string summary)
    {
        var info = Read(Repository.Audio(name));
        Assert.AreEqual(format, info.Format);
        Assert.AreEqual(quality, info.Quality);
        Assert.AreEqual(summary, info.Summary);
    }

    // TagLib이 길이를 틀리게 아는 형식. 직접 센 길이로 나눈다
    [TestMethod, Feature("정보-3")]
    [DataRow("sweep.aac", 9.96), DataRow("sweep-nolength.mp3", 10.0), DataRow("sweep-vbr-long.mp3", 120.0)]
    public void 길이를_센_파일의_비트레이트는_크기와_길이에서_나온다(string name, double seconds)
    {
        string path = Repository.Audio(name);
        double expected = new FileInfo(path).Length * 8 / 1000.0 / seconds, shown = Kbps(path);
        Assert.AreEqual(expected, shown, expected * 0.02);
    }

    // 그림을 뺀 크기로 구하는 형식. OGG와 Opus에는 그림이 글자로 바뀌어 3분의 1 크게 들어 있다
    [TestMethod, Feature("정보-3")]
    [DataRow("a.mp3", "sweep-nolength.mp3"), DataRow("a.ogg", "sweep-vorbis.ogg"), DataRow("a.ogg", "sweep-opus.ogg"), DataRow("a.opus", "sweep.opus")]
    public void 앨범아트는_비트레이트에_넣지_않는다(string name, string from)
    {
        var folder = new TempFolder();
        string path = folder.Copy(name, from: from);
        int before = Kbps(path);
        Art.Put(path, Art.Make(300, 300, (_, _) => Art.Red));       // 10초짜리에 270KB. 넣어서 세면 200kbps 넘게 늘어난다
        Assert.AreEqual(before, Kbps(path), 3);
    }

    [TestMethod, Feature("정보-3")]
    public void 읽을_수_없는_파일은_정보가_없다()
    {
        var folder = new TempFolder();
        System.IO.File.WriteAllBytes(folder["a.mp3"], new byte[3000]);
        Assert.IsNull(TrackInfo.Read(folder["a.mp3"], TimeSpan.Zero));
        Assert.IsNull(TrackInfo.Read(folder["없음.flac"], TimeSpan.Zero));
        Assert.IsNull(AlacFormat.Read(Repository.Audio("sweep-aac.m4a")), "AAC인데 ALAC으로 읽음");
        // 상자의 크기가 엉터리여도 멈추거나 오류가 나지 않아야 한다
        byte[] data = System.IO.File.ReadAllBytes(Repository.Audio("sweep-alac.m4a"));
        for (int cut = 8; cut < 2000; cut += 97) System.IO.File.WriteAllBytes(folder["b.m4a"], data[..cut]);
        AlacFormat.Read(folder["b.m4a"]);
    }
}

/// <summary>시험용 앨범아트. 무압축 BMP라 색이 그대로 남는다.</summary>
internal static class Art
{
    public static readonly Color Red = Color.FromArgb(255, 210, 30, 40), Green = Color.FromArgb(255, 30, 170, 60), Blue = Color.FromArgb(255, 30, 60, 210);

    public static byte[] Make(int width, int height, Func<int, int, Color> color)
    {
        int row = (width * 3 + 3) / 4 * 4;
        var file = new byte[54 + row * height];
        var write = new BinaryWriter(new MemoryStream(file));
        write.Write("BM"u8); write.Write(file.Length); write.Write(0); write.Write(54);
        write.Write(40); write.Write(width); write.Write(height); write.Write((short)1); write.Write((short)24); write.Write(new byte[24]);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var c = color(x, y);
                int at = 54 + (height - 1 - y) * row + x * 3;       // 아랫줄부터 적는다
                (file[at], file[at + 1], file[at + 2]) = (c.B, c.G, c.R);
            }
        return file;
    }

    public static void Put(string path, params byte[][] pictures)
    {
        using var file = TagLib.File.Create(path);
        file.Tag.Pictures = [.. pictures.Select(p => new Picture(new ByteVector(p)))];
        file.Save();
    }

    public static Track Song(TempFolder folder, string name, byte[]? picture)
    {
        string path = folder.Copy(name);
        if (picture is not null) Put(path, picture);
        return new(SongInfo.Read(path)!);
    }

    /// <summary>빨강이 가장 세면 R처럼, 무슨 색으로 보이는지.</summary>
    public static char Hue(int r, int g, int b) => r > g && r > b ? 'R' : g > b ? 'G' : 'B';
}

[TestClass]
public class ArtTests
{
    private readonly TempFolder _folder = new();

    [TestMethod, Feature("정보-4")]
    [DataRow("a.flac", "blip.flac"), DataRow("a.mp3", "sweep-cbr.mp3"), DataRow("a.m4a", "sweep-aac.m4a"), DataRow("a.ogg", "blip.ogg"), DataRow("a.opus", "sweep.opus"), DataRow("a.wma", "sweep.wma")]
    public async Task 형식마다_들어_있는_첫_그림을_읽는다(string name, string from)
    {
        string path = _folder.Copy(name, from: from);
        byte[] first = Art.Make(20, 20, (_, _) => Art.Red), second = Art.Make(20, 20, (_, _) => Art.Blue);
        Art.Put(path, first, second);
        CollectionAssert.AreEqual(first, await new Track(SongInfo.Read(path)!).ReadArtAsync());
    }

    [TestMethod, Feature("정보-4")]
    public async Task 그림이_없거나_깨졌으면_없는_것으로_한다()
    {
        var none = Art.Song(_folder, "none.flac", null);
        Assert.IsNull(await none.ReadArtAsync());
        Assert.IsNull(await none.GetArtColorsAsync());
        var broken = Art.Song(_folder, "broken.flac", [1, 2, 3, 4, 5]);
        Assert.IsNull(await broken.GetArtColorsAsync());
        await Ui.Run(async () => Assert.IsNull(await broken.LoadArtAsync()));
        System.IO.File.Delete(none.FilePath);
        Assert.IsNull(await none.ReadArtAsync(), "파일이 없어짐");
    }

    [TestMethod, Feature("정보-4")]
    public void 화면보다_큰_그림만_짧은_쪽을_화면에_맞춰_줄인다()
    {
        Assert.IsNull(Track.FitArt(1000, 1000, (1920, 1080)));
        Assert.IsNull(Track.FitArt(4000, 1080, (1920, 1080)), "긴 쪽은 카드 밖으로 잘린다");
        Assert.AreEqual(new Windows.Foundation.Size(1080, 1080), Track.FitArt(4000, 4000, (1920, 1080)));
        Assert.AreEqual(new Windows.Foundation.Size(2160, 1080), Track.FitArt(3000, 1500, (1920, 1080)));
        Assert.AreEqual(new Windows.Foundation.Size(1080, 2160), Track.FitArt(1500, 3000, (1080, 1920)));
    }

    [TestMethod, Feature("정보-4")]
    public Task 재생_화면의_그림은_비율을_지키고_작은_그림은_그대로_푼다() => Ui.Run(async () =>
    {
        using var small = (await Art.Song(_folder, "small.flac", Art.Make(300, 200, (_, _) => Art.Red)).LoadArtAsync())!;
        Assert.AreEqual(new Windows.Foundation.Size(300, 200), small.NaturalSize);
        Assert.AreEqual(1.5, small.DecodedPhysicalSize.Width / small.DecodedPhysicalSize.Height, 0.01);
        using var big = (await Art.Song(_folder, "big.flac", Art.Make(500, 9000, (_, _) => Art.Red)).LoadArtAsync())!;
        Assert.AreEqual(1 / 18.0, big.DecodedPhysicalSize.Width / big.DecodedPhysicalSize.Height, 0.001);
    });

    // 읽기를 기다리는 것이 메모리 정리에 쓸려 가면 영영 끝나지 않아, 화면에 앞 곡의 이름과 그림이 남는다 (1.0.66)
    [TestMethod, Feature("정보-4")]
    public async Task 그림을_읽는_사이에_메모리를_정리해도_끝까지_읽는다()
    {
        const int Rounds = 40, Together = 10;
        var track = Art.Song(_folder, "a.flac", Art.Make(1200, 1200, (x, y) => (x * 7 + y * 13) % 50 < 25 ? Art.Red : Art.Blue));
        int done = 0, read = 0;
        using var stop = new CancellationTokenSource();
        var cleaning = Task.Run(() => { for (int i = 0; !stop.IsCancellationRequested; i++) { GC.Collect(i % 3); Thread.Sleep(1); } });
        try
        {
            for (int i = 1; i <= Rounds; i++)
            {
                await Ui.Run(() => { for (int k = 0; k < Together; k++) Load(); });
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (Volatile.Read(ref done) < i * Together)
                {
                    if (clock.Elapsed.TotalSeconds > 5) Assert.Fail($"{i * Together}번 가운데 {i * Together - done}번이 끝나지 않음");
                    await Task.Delay(5);
                }
            }
        }
        finally { stop.Cancel(); await cleaning; }
        Assert.AreEqual(Rounds * Together, read, "끝났지만 그림이 없음");

        // 화면처럼 결과를 아무도 붙잡지 않아야 한다. Task를 모아 두고 기다리면 이 버그가 나타나지 않는다
        async void Load()
        {
            using var art = await track.LoadArtAsync();
            if (art is not null) read++;
            Interlocked.Increment(ref done);
        }
    }

    [TestMethod, Feature("정보-4")]
    public async Task 그림을_한꺼번에_찾으면_파일을_한_번만_읽는다()
    {
        byte[] red = Art.Make(400, 400, (_, _) => Art.Red), blue = Art.Make(400, 400, (_, _) => Art.Blue);
        var track = Art.Song(_folder, "a.flac", red);
        var (first, second) = (track.ReadArtAsync(), track.ReadArtAsync());
        Assert.AreSame(await first, await second);
        CollectionAssert.AreEqual(red, await first);

        // 읽는 사이에 파일이 바뀌었으면 읽던 것을 나눠 주지 않는다
        Art.Put(track.FilePath, blue);
        var info = SongInfo.Read(track.FilePath)!;
        var old = track.ReadArtAsync();
        track.Renew(info, all: true);
        Assert.AreNotSame(await old, await track.ReadArtAsync());
        CollectionAssert.AreEqual(blue, await track.ReadArtAsync());
    }

    [TestMethod, Feature("정보-4")]
    public async Task 유리는_가장_넓은_색을_쓰고_글씨가_읽히게_어둡다()
    {
        foreach (var (wide, narrow, hue) in new[] { (Art.Red, Art.Blue, 'R'), (Art.Blue, Art.Green, 'B'), (Art.Green, Art.Red, 'G') })
        {
            var glass = (await ArtColor.PickAsync(Art.Make(100, 100, (x, _) => x < 75 ? wide : narrow))).Glass;
            Assert.AreEqual(hue, Art.Hue(glass.R, glass.G, glass.B), $"{glass}");
        }
        foreach (var bright in new[] { Color.FromArgb(255, 255, 255, 255), Color.FromArgb(255, 255, 240, 60) })
        {
            var glass = (await ArtColor.PickAsync(Art.Make(64, 64, (_, _) => bright))).Glass;
            Assert.IsTrue(0.299 * glass.R + 0.587 * glass.G + 0.114 * glass.B < 0.45 * 255, $"흰 글씨가 안 읽히는 밝기: {glass}");
        }
        var gray = (await ArtColor.PickAsync(Art.Make(64, 64, (_, _) => Color.FromArgb(255, 90, 90, 90)))).Glass;
        Assert.IsTrue(Math.Max(gray.R, Math.Max(gray.G, gray.B)) - Math.Min(gray.R, Math.Min(gray.G, gray.B)) < 6, $"회색 그림인데 색이 생김: {gray}");
    }

    [TestMethod, Feature("정보-4")]
    public async Task 스펙트럼은_그림에_있는_색을_밝게_쓴다()
    {
        var two = (await ArtColor.PickAsync(Art.Make(100, 100, (x, _) => x < 50 ? Art.Red : Art.Blue))).Spectrum;
        CollectionAssert.IsSubsetOf(new[] { 'R', 'B' }, two.Select(c => Art.Hue(c.R, c.G, c.B)).ToList());
        foreach (var picture in new[] { Art.Make(64, 64, (_, _) => Color.FromArgb(255, 0, 0, 0)), Art.Make(64, 64, (_, _) => Color.FromArgb(255, 10, 10, 40)) })
        {
            var dark = (await ArtColor.PickAsync(picture)).Spectrum;
            Assert.IsTrue(dark.Length >= 3 && dark.All(c => Math.Max(c.R, Math.Max(c.G, c.B)) > 120), "어두운 그림에서도 막대가 보여야 한다");
        }
    }

    // 그림을 물어볼 때마다 '스크롤이 멎기'를 다시 기다리므로, 자꾸 물어보지 않고 알림을 기다린다
    private static async Task Loaded(params Track[] tracks)
    {
        var left = tracks.ToHashSet();
        foreach (var track in tracks) track.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Track.Thumbnail)) left.Remove(track); };
        foreach (var track in tracks) _ = track.Thumbnail;
        await Wait.Until(() => left.Count == 0, "작은 그림 읽기");
    }

    [TestMethod, Feature("정보-4")]
    public Task 목록의_작은_그림은_저마다_제_것이고_가운데를_정사각형으로_자른다() => Ui.Run(async () =>
    {
        // 양옆은 파랑, 가운데 정사각형만 제 색
        Track Wide(string name, Color own) => Art.Song(_folder, name, Art.Make(300, 100, (x, _) => x is >= 100 and < 200 ? own : Art.Blue));
        Track red = Wide("red.flac", Art.Red), green = Wide("green.flac", Art.Green), none = Art.Song(_folder, "none.flac", null), hidden = Wide("hidden.flac", Art.Red);
        Thumbnails.Rows = () => [red, green, none];
        try
        {
            foreach (var track in new[] { red, green, none, hidden }) Assert.IsNull(track.Thumbnail);
            await Loaded(red, green);
            Assert.IsNull(none.Thumbnail);
            Assert.IsNull(hidden.Thumbnail, "화면에 없는 줄의 그림까지 읽음");
            foreach (var (track, hue) in new[] { (red, 'R'), (green, 'G') })
            {
                var image = (WriteableBitmap)track.Thumbnail!.Image;
                Assert.AreEqual((60, 60), (image.PixelWidth, image.PixelHeight));
                byte[] pixels = image.PixelBuffer.ToArray();
                foreach (var (x, y) in new[] { (3, 3), (56, 3), (30, 30), (3, 56), (56, 56) })
                    Assert.AreEqual(hue, Art.Hue(pixels[(y * 60 + x) * 4 + 2], pixels[(y * 60 + x) * 4 + 1], pixels[(y * 60 + x) * 4]), $"{track.Title} ({x}, {y})");
            }
        }
        finally { Thumbnails.Rows = null; }
    });

    [TestMethod, Feature("정보-4")]
    public Task 파일의_그림이_바뀌면_다시_읽는다() => Ui.Run(async () =>
    {
        var track = Art.Song(_folder, "a.flac", Art.Make(80, 80, (_, _) => Art.Red));
        char Now() => track.Thumbnail?.Image is WriteableBitmap { PixelBuffer: var b } && b.ToArray() is var p ? Art.Hue(p[2], p[1], p[0]) : ' ';
        Thumbnails.Rows = () => [track];
        try
        {
            await Loaded(track);
            Assert.AreEqual('R', Now());
            var before = (await track.GetArtColorsAsync())!.Glass;
            Art.Put(track.FilePath, Art.Make(80, 80, (_, _) => Art.Green));
            track.Renew(SongInfo.Read(track.FilePath)!);
            track.RenewThumbnail();
            await Loaded(track);
            Assert.AreEqual('G', Now());
            Assert.AreNotEqual(before, (await track.GetArtColorsAsync())!.Glass);
        }
        finally { Thumbnails.Rows = null; }
    });

    [TestMethod, Feature("정보-4")]
    public Task 그림을_끄면_읽지_않는다() => Ui.Run(async () =>
    {
        var track = Art.Song(_folder, "a.flac", Art.Make(80, 80, (_, _) => Art.Red));
        Thumbnails.Rows = () => [track];
        try
        {
            Thumbnails.Shown = false;
            Assert.IsNull(track.Thumbnail);
            await Task.Delay(400);
            Assert.IsNull(track.Thumbnail);
            Thumbnails.Shown = true;
            await Loaded(track);
            Assert.IsNotNull(track.Thumbnail);
        }
        finally { (Thumbnails.Rows, Thumbnails.Shown) = (null, true); }
    });
}

[TestClass]
public class LyricsTests
{
    private readonly TempFolder _folder = new();

    private async Task<string?> Read(string from, Action<TagLib.File> write)
    {
        string path = _folder.Copy("a" + Path.GetExtension(from), from: from);
        using (var file = TagLib.File.Create(path)) { write(file); file.Save(); }
        string? text = await new Track(SongInfo.Read(path)!).ReadLyricsAsync();
        System.IO.File.Delete(path);
        return text;
    }

    private Task<string?> Mp3(string lyrics) => Read("sweep-cbr.mp3", f => f.Tag.Lyrics = lyrics);

    [TestMethod, Feature("정보-5")]
    [DataRow("sweep-cbr.mp3"), DataRow("blip.flac"), DataRow("sweep-aac.m4a"), DataRow("blip.ogg"), DataRow("sweep.opus"), DataRow("sweep.wma")]
    public async Task 형식마다_가사를_읽는다(string from) =>
        Assert.AreEqual("첫 줄\n둘째 줄\n\n넷째 줄", await Read(from, f => f.Tag.Lyrics = "첫 줄\r\n둘째 줄  \r\n\r\n넷째 줄\r\n"));

    [TestMethod, Feature("정보-5")]
    public async Task 프로그램마다_다른_자리에_적은_가사도_읽는다()
    {
        Assert.AreEqual("가\n나", await Read("blip.flac", f => ((TagLib.Ogg.XiphComment)f.GetTag(TagTypes.Xiph, true)).SetField("UNSYNCEDLYRICS", "가\n나")));
        Assert.AreEqual("가\n나", await Read("blip.ogg", f => ((TagLib.Ogg.XiphComment)f.GetTag(TagTypes.Xiph, true)).SetField("SYNCEDLYRICS", "[00:02.00]나\n[00:01.00]가")));
        Assert.AreEqual("가\n나", await Read("sweep-cbr.mp3", f => ((TagLib.Id3v2.Tag)f.GetTag(TagTypes.Id3v2, true)).AddFrame(
            new TagLib.Id3v2.UserTextInformationFrame("lyrics", StringType.UTF16) { Text = ["가\n나"] })));
        Assert.AreEqual("가\n나", await Read("sweep-cbr.mp3", f => ((TagLib.Id3v2.Tag)f.GetTag(TagTypes.Id3v2, true)).AddFrame(
            new TagLib.Id3v2.SynchronisedLyricsFrame("", "kor", TagLib.Id3v2.SynchedTextType.Lyrics, StringType.UTF16)
            {
                Format = TagLib.Id3v2.TimestampFormat.AbsoluteMilliseconds,
                Text = [new(2000, "나"), new(1000, "가")],
            })));
    }

    [TestMethod, Feature("정보-5")]
    public async Task 노래방_가사는_시간_표시를_지우고_부르는_순서로_늘어놓는다()
    {
        Assert.AreEqual("하나\n후렴\n둘\n딸린 줄\n후렴\n셋", await Mp3("[ar:가수]\n[ti:제목]\n[offset:0]\n[00:01.00]하나\n[00:02.50][01:10.00]후렴\n[00:30.00]둘\n딸린 줄\n[02:00:00]셋"));
        Assert.AreEqual("한 글자씩", await Mp3("[00:01.00]<00:01.00>한 <00:01.50>글자<00:02.00>씩"));
        Assert.AreEqual("[Verse 1]\n대괄호가 있는 가사", await Mp3("[Verse 1]\n대괄호가 있는 가사"), "시간이 아닌 대괄호까지 지움");
    }

    [TestMethod, Feature("정보-5")]
    [DataRow("가사가 없는 곡입니다."), DataRow("가사 없음"), DataRow("연주곡입니다"), DataRow("Instrumental"), DataRow("No lyrics available"), DataRow("歌詞なし"), DataRow("  \n \n"), DataRow("[00:00.00]\n[00:05.00]"), DataRow("♪♪♪")]
    public async Task 가사가_없다는_안내는_가사로_치지_않는다(string text) => Assert.IsNull(await Mp3(text));

    [TestMethod, Feature("정보-5")]
    [DataRow("가사 없는 노래를 부르네"), DataRow("Instrumental love"), DataRow("연주곡\n첫 줄\n둘째 줄\n셋째 줄")]
    public async Task 비슷해_보여도_가사는_그대로_보여준다(string text) => Assert.AreEqual(text, await Mp3(text));

    [TestMethod, Feature("정보-5")]
    public async Task 가사가_없는_곡은_없다고_한다()
    {
        Assert.IsNull(await Read("blip.flac", f => f.Tag.Title = "제목"));
        Assert.IsNull(await Songs.Make(_folder["없는 파일.mp3"]).ReadLyricsAsync());
    }
}
