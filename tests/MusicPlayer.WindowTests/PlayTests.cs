using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Tests;

namespace MusicPlayer.WindowTests;

/// <summary>재생 화면의 버튼과 막대.</summary>
[WindowTestClass]
public class PlayTests : WindowTest
{
    private double Seconds(App app) => TimeSpan.Parse("0:" + app.Name("ElapsedButton").TrimStart('-')).TotalSeconds;

    [TestMethod, Feature("재생-1")]
    public void 재생_버튼으로_켜고_멈춘다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        Assert.IsFalse(app.Playing, "켜자마자 재생됨");
        app.Click("PlayButton");
        app.Until(() => app.Playing && Seconds(app) >= 1, "재생되어 시간이 흐르기");
        app.Click("PlayButton");
        app.Until(() => !app.Playing, "멈추기");
        double stopped = Seconds(app);
        Thread.Sleep(1200);
        Assert.AreEqual(stopped, Seconds(app), "멈췄는데 시간이 흐름");
        app.Click("PlayButton");
        app.Until(() => app.Playing && Seconds(app) > stopped, "멈춘 자리에서 이어지기");
        Assert.IsTrue(Seconds(app) < stopped + 4, "이어지지 않고 다른 자리에서 재생됨");
    }

    [TestMethod, Feature("재생-3")]
    public void 이전과_다음_버튼으로_곡을_넘기고_끝나면_이어진다()
    {
        string[] files = [Folder.Silent("가"), Folder.Silent("나", seconds: 2), Folder.Silent("다")];
        var app = Start(new { Files = files });
        Assert.AreEqual("가", app.Now);
        app.Click("이전 곡");
        app.Same("다", () => app.Now, "맨 앞에서 이전 곡");
        app.Click("다음 곡"); app.Same("가", () => app.Now, "맨 뒤에서 다음 곡");
        app.Click("PlayButton");
        app.Click("다음 곡"); app.Same("나", () => app.Now, "다음 곡");
        Assert.IsTrue(app.Playing, "넘겼더니 멈춤");
        app.Same("다", () => app.Now, "끝나고 저절로 다음 곡", 8);
        Assert.IsTrue(app.Playing);
    }

    // 메모리를 아주 자주 정리하게 해서 켠다. 그림을 기다리던 것이 정리에 쓸려 가면 앞 곡의 이름과 그림이 남는다 (1.0.66)
    [TestMethod, Feature("화면-5", "정보-4")]
    public void 곡을_계속_넘겨도_보이는_이름과_그림이_지금_곡의_것이다()
    {
        string[] titles = ["가", "나", "다", "라", "마"];
        string[] files = [.. titles.Select((t, i) => Folder.Silent(t, artist: "가수" + t, art: ((byte)(40 * i + 40), 90, (byte)(220 - 40 * i)), artSide: 1200))];
        var app = Start(new { Files = files });
        app.Close();
        app.Variables["DOTNET_GCgen0size"] = "10000";        // 16진수 바이트. 64KB를 쓸 때마다 정리한다
        app.Restart();
        for (int i = 1; i <= 60; i++)
        {
            bool quick = i % 10 == 0;
            for (int k = 0; k < (quick ? 4 : 1); k++) app.Click("다음 곡");      // 열 번에 한 번은 앞 곡을 다 읽기 전에 연달아 넘긴다
            Thread.Sleep(quick ? 300 : 30);
            app.Until(() => app.Shows(app.Now) && app.Shows("가수" + app.Now), $"{i}번째로 넘긴 곡의 이름이 나오기");
        }
        string now = app.Now;
        app.Until(() => !titles.Any(t => t != now && app.Shows(t)), "앞 곡의 이름이 사라지기");
    }

    [TestMethod, Feature("재생-2")]
    public void 막대로_재생_위치를_옮긴다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        app.Get("SeekSlider").Value = 0.5;
        app.Same(30, () => Seconds(app), "멈춘 채로 가운데로");
        app.Click("PlayButton");
        app.Until(() => Seconds(app) is > 30 and < 34, "옮긴 자리부터 재생");
        app.Get("SeekSlider").Value = 0.1;
        app.Until(() => Seconds(app) is >= 6 and < 9, "재생하면서 옮기기");
        Assert.AreEqual("가", app.Now);
    }

    [TestMethod, Feature("재생-10")]
    public void 지난_시간과_남은_시간을_바꿔_보여준다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        Assert.AreEqual("1:00", app.Name("TotalText"));
        app.Get("SeekSlider").Value = 0.25;
        app.Same("0:15", () => app.Name("ElapsedButton"), "지난 시간");
        app.Click("ElapsedButton");
        app.Same("-0:45", () => app.Name("ElapsedButton"), "남은 시간");
        app.Restart();
        app.Same("-1:00", () => app.Name("ElapsedButton"), "다시 켠 뒤에도 남은 시간");
        app.Click("ElapsedButton");
        app.Same("0:00", () => app.Name("ElapsedButton"), "다시 지난 시간");
    }

    [TestMethod, Feature("재생-8")]
    public void 음량을_바꾸고_음소거했다가_되돌린다()
    {
        var app = Start(new { Files = Folder.Silents("가"), Volume = 40 });
        Assert.AreEqual("음소거", app.Name("VolumeButton"));
        app.Get("VolumeSlider").Value = 70;
        app.Same(70.0, () => app.Get("VolumeSlider").Value, "막대로 바꾸기");
        app.Click("VolumeButton");
        app.Same(0.0, () => app.Get("VolumeSlider").Value, "음소거");
        Assert.AreEqual("음소거 해제", app.Name("VolumeButton"));
        app.Restart();
        Assert.AreEqual(0, app.Get("VolumeSlider").Value, "음소거한 채로 껐는데 소리가 켜짐");
        app.Click("VolumeButton");
        app.Same(70.0, () => app.Get("VolumeSlider").Value, "음소거를 풀면 전의 음량");
    }

    [TestMethod, Feature("화면-7")]
    public void 알림이_나왔다가_저절로_사라진다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        Assert.IsNull(app.Find("NoticeText"));
        app.Click("ShuffleButton");
        app.Same("셔플 켜짐", () => app.Name("NoticeText"), "알림");
        app.Click("RepeatButton");
        app.Same("전체 반복", () => app.Name("NoticeText"), "바뀐 알림");
        var bounds = app.Get("NoticeText").Bounds;
        app.Until(() => app.Find("NoticeText") is null, "알림이 사라지기", 6);
        Native.GetWindowRect(app.Window, out var window);
        Assert.IsTrue(bounds.Left > window.Left && bounds.Right < window.Right && bounds.Top < window.Top + 120, $"알림이 창 위쪽에 있지 않음: {bounds}");
    }

    [TestMethod, Feature("정보-5")]
    public void 가사를_열고_닫고_곡을_따라_넘긴다()
    {
        string lyrics = string.Join("\n", Enumerable.Range(1, 60).Select(i => $"가사 {i}번째 줄"));
        string[] files = [Folder.Silent("가", lyrics: lyrics), Folder.Silent("나")];
        var app = Start(new { Files = files });
        app.Same("가사 보기", () => app.Name("LyricsButton"), "가사가 있는 곡");
        Assert.IsNull(app.Find("LyricsText"));
        app.Click("LyricsButton");
        app.Until(() => app.Find("LyricsText")?.Name.Contains("가사 60번째 줄") == true, "가사 열기");
        app.Same("가사 닫기", () => app.Name("LyricsButton"), "버튼 이름");

        double Scrolled() => app.Get("Scroller").Scrolled;
        app.Click("자동 스크롤");
        app.Until(() => app.Get("자동 스크롤").IsOn, "자동 스크롤 켜기");
        app.Click("PlayButton");
        app.Get("SeekSlider").Value = 0.5;
        app.Until(() => Scrolled() is > 40 and < 65, "곡을 따라 가사가 넘어가기");
        app.Click("자동 스크롤");
        app.Get("SeekSlider").Value = 0.9;
        Thread.Sleep(700);
        Assert.IsTrue(Scrolled() < 65, "꺼도 저절로 넘어감");
        app.Click("자동 스크롤");

        app.Click("다음 곡");
        app.Until(() => app.Find("LyricsText") is null && !app.Get("LyricsButton").Enabled, "가사가 없는 곡에서는 닫힘");
        app.Click("이전 곡");
        app.Until(() => app.Find("LyricsText") is not null, "있는 곡으로 돌아오면 다시 열림");
        app.Click("LyricsButton");
        app.Until(() => app.Find("LyricsText") is null, "닫기");
    }
}

/// <summary>키를 창에만 보낸다. 함께 누르는 키(Ctrl 등)는 보낼 수 없어 자동 테스트에서 이름만 본다.</summary>
[WindowTestClass]
public class ShortcutTests : WindowTest
{
    private const int Enter = 0x0D, Escape = 0x1B, Space = 0x20, Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28, Comma = 0xBC, Period = 0xBE;

    [TestMethod, Feature("재생-11", "재생-2", "재생-8")]
    public void 기본_단축키가_모두_듣는다()
    {
        var app = Start(new { Files = new[] { Folder.Silent("가", lyrics: "가사"), Folder.Silent("나"), Folder.Silent("다") }, Volume = 50 });
        app.Until(() => app.Get("LyricsButton").Enabled, "가사 읽기");
        app.Key(Space); app.Until(() => app.Playing, "Space: 재생");
        app.Key(Space); app.Until(() => !app.Playing, "Space: 멈춤");
        app.Key(Right); app.Same("나", () => app.Now, "→");
        app.Key(Left); app.Same("가", () => app.Now, "←");
        app.Key(Period); app.Same("0:05", () => app.Name("ElapsedButton"), ". 앞으로");
        app.Key(Period); app.Same("0:10", () => app.Name("ElapsedButton"), ". 한 번 더");
        app.Key(Comma); app.Same("0:05", () => app.Name("ElapsedButton"), ", 뒤로");
        double volume = app.Get("VolumeSlider").Value;
        app.Key(Up); app.Until(() => app.Get("VolumeSlider").Value > volume, "↑");
        app.Key(Down); app.Same(volume, () => app.Get("VolumeSlider").Value, "↓");
        app.Key('M'); app.Same(0.0, () => app.Get("VolumeSlider").Value, "M");
        app.Key('M'); app.Same(volume, () => app.Get("VolumeSlider").Value, "M 한 번 더");
        app.Key('S'); app.Until(() => app.Get("ShuffleButton").IsOn, "S");
        app.Key('D'); app.Until(() => !app.Get("ShuffleButton").IsOn, "D");
        app.Key('R'); app.Same("전체 반복", () => app.Name("RepeatButton"), "R");
        app.Key('R'); app.Same("한 곡 반복", () => app.Name("RepeatButton"), "R 두 번");
        app.Key('R'); app.Same("반복 꺼짐", () => app.Name("RepeatButton"), "R 세 번");
        app.Key('L'); app.Same("가사 닫기", () => app.Name("LyricsButton"), "L");
        app.Row("다").Select();
        app.Key(Enter); app.Until(() => app.Now == "다" && app.Playing, "Enter: 고른 곡 재생");
    }

    [TestMethod, Feature("재생-11", "목록-8")]
    public void 검색어를_치는_동안에는_단축키가_듣지_않는다()
    {
        // 목록이 좁으면 돋보기를 눌러 검색창을 연다. 앱이 스스로 검색창에 포커스를 준다
        var app = Start(new { Files = Folder.Silents("가 나 다"), ListShare = 20 });
        app.Click("FindButton");
        app.Get("SearchBox");
        app.Key(Right); app.Key('S'); app.Key(Space);
        Thread.Sleep(500);
        Assert.AreEqual(("가", false, false), (app.Now, app.Playing, app.Get("ShuffleButton").IsOn));
        app.Get("SearchBox").Text = "다";
        app.Same("다", app.Rows, "검색");
        app.Key(Enter);
        app.Until(() => app.Now == "다" && app.Playing, "Enter로 찾은 첫 곡 재생");
        app.Key(Right);
        app.Same("가", () => app.Now, "찾은 뒤에는 단축키가 다시 들음");
    }

    [TestMethod, Feature("재생-11", "설정-1")]
    public void 설정에서_키를_바꾸고_겹치면_풀리고_없앨_수_있다()
    {
        var app = Start(new { Files = Folder.Silents("가 나 다") });
        app.Click("SettingsButton");
        app.OpenPage("단축키");
        var settings = app.Windows().First(w => Native.TitleOf(w) == "설정");
        app.Click("다음 곡: →");
        app.Get("다음 곡: 키를 누르세요…").Focus();
        app.Key(Space, settings);
        app.Get("다음 곡: Space");
        app.Get("재생 / 일시정지: 없음");
        app.Click("이전 곡 단축키 없애기");
        app.Get("이전 곡: 없음");
        app.Key(Space); app.Same("나", () => app.Now, "바꾼 키");
        Assert.IsFalse(app.Playing, "겹쳐서 풀린 단축키가 아직 들음");
        app.Key(Right); app.Key(Left);
        Thread.Sleep(400);
        Assert.AreEqual("나", app.Now, "바꾸거나 없앤 키가 아직 들음");
        app.Restart();
        app.Key(Space); app.Same("가 나 다".Split(' ')[2], () => app.Now, "다시 켠 뒤에도 바꾼 키");
    }
}
