using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Tests;
using Windows.Media.Control;

namespace MusicPlayer.WindowTests;

/// <summary>Windows와 이어지는 곳.</summary>
[WindowTestClass]
public class WindowsTests : WindowTest
{
    [TestMethod, Feature("연동-1")]
    public void 창에_온_미디어_키를_처리한다()
    {
        var app = Start(new { Files = Folder.Silents("가 나 다") });
        nint Press(int command) => Native.SendMessage(app.Window, 0x0319, app.Window, command << 16);        // WM_APPCOMMAND
        const int next = 11, previous = 12, stop = 13, toggle = 14, play = 46, pause = 47;
        Assert.AreEqual(1, Press(toggle), "처리했다고 답하지 않으면 다른 앱도 키를 받음");
        app.Until(() => app.Playing, "재생/일시정지");
        Press(next); app.Same("나", () => app.Now, "다음");
        Press(previous); app.Same("가", () => app.Now, "이전");
        Press(pause); app.Until(() => !app.Playing, "일시정지");
        Press(pause); Thread.Sleep(300); Assert.IsFalse(app.Playing, "일시정지를 두 번 눌렀더니 재생됨");
        Press(play); app.Until(() => app.Playing, "재생");
        app.Get("SeekSlider").Value = 0.5;
        Press(stop); app.Until(() => !app.Playing && app.Name("ElapsedButton") == "0:00", "정지하면 처음으로");
    }

    [TestMethod, Feature("연동-1")]
    public async Task Windows의_재생_표시에_곡이_나오고_조작된다()
    {
        string name = $"시험{Guid.NewGuid():N}";
        var app = Start(new { Files = new[] { Folder.Silent(name + "1", "가수A"), Folder.Silent(name + "2", null) } });
        app.Click("PlayButton");
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        GlobalSystemMediaTransportControlsSession? mine = null;
        async Task<(string, string)> Shown(GlobalSystemMediaTransportControlsSession s) { var p = await s.TryGetMediaPropertiesAsync(); return (p.Title, p.Artist); }
        app.Until(() => (mine = manager.GetSessions().FirstOrDefault(s =>
        {
            try { return Shown(s).Result.Item1 == name + "1"; }
            catch (Exception) { return false; }        // 다른 앱의 표시는 읽지 못할 수 있다
        })) is not null, "재생 표시에 나오기", 8);
        Assert.AreEqual((name + "1", "가수A"), await Shown(mine!));
        app.Same(GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, () => mine!.GetPlaybackInfo().PlaybackStatus, "재생 중 표시");
        await mine!.TrySkipNextAsync();
        app.Same(name + "2", () => app.Now, "다음 곡 버튼");
        app.Same((name + "2", "알 수 없는 아티스트"), () => Shown(mine).Result, "바뀐 곡 표시");
        await mine.TryPauseAsync();
        app.Until(() => !app.Playing, "일시정지 버튼");
        app.Same(GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused, () => mine.GetPlaybackInfo().PlaybackStatus, "멈춤 표시");
    }

    [TestMethod, Feature("연동-2")]
    public void 또_실행해도_창은_하나다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        app.Click("다음 곡");
        app.Same("나", () => app.Now, "다음 곡");
        Native.PostMessage(app.Window, 0x0112, 0xF020, 0);      // 최소화
        app.Until(() => Native.IsIconic(app.Window), "최소화");
        var second = app.Run();
        Assert.IsTrue(second.WaitForExit(8000), "두 번째가 끝나지 않음");
        Assert.AreEqual(0, second.ExitCode);
        app.Until(() => !Native.IsIconic(app.Window), "최소화한 창이 다시 나오기");
        Assert.AreEqual(("나", false, "총 2곡"), (app.Now, app.Playing, app.Name("CountText")));
    }

    [TestMethod, Feature("연동-2")]
    public void 여러_파일을_한꺼번에_열어도_모두_들어온다()
    {
        string[] files = Folder.Silents("하나 둘 셋 넷");
        var app = Start(new { Files = Folder.Silents("가") });
        // 탐색기는 고른 파일마다 하나씩 거의 동시에 실행한다
        var runs = files.Select(f => app.Run(f)).ToList();
        foreach (var run in runs) Assert.IsTrue(run.WaitForExit(10_000) && run.ExitCode == 0, "나중에 켠 것이 끝나지 않음");
        app.Same("총 5곡", () => app.Name("CountText"), "모두 들어오기", 8);
        app.Until(() => app.Playing && files.Any(f => f.Contains(app.Now)), "연 곡 재생");
    }

    [TestMethod, Feature("연동-2", "목록-4")]
    public void 파일을_열면서_켜면_그_곡부터_재생된다()
    {
        string file = Folder.Silent("하나");
        var app = Start(new { Files = Folder.Silents("가 나") }, file);
        app.Until(() => app.Now == "하나" && app.Playing, "연 곡 재생");
        Assert.AreEqual("총 3곡", app.Name("CountText"));
    }

    [TestMethod, Feature("연동-8")]
    public void 켜고_끄기를_되풀이해도_오류가_없다()
    {
        var app = Start(new { Files = Folder.Silents("가 나 다") });
        app.Restart();                                                  // 켜자마자 끄기
        app.Click("PlayButton"); app.Until(() => app.Playing, "재생");
        app.Restart();                                                  // 재생하면서 끄기
        app.Click("SettingsButton"); app.Get("PageList");
        app.Restart();                                                  // 설정 창을 연 채로 끄기
        for (int i = 0; i < 12; i++) app.Click("다음 곡");
        app.Restart();                                                  // 곡을 읽는 도중에 끄기
        app.Close();                                                    // Close와 Restart는 오류 없이 끝났는지 본다
    }
}
