using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Tests;

namespace MusicPlayer.WindowTests;

/// <summary>창의 배치와 모양.</summary>
[WindowTestClass]
public class ScreenTests : WindowTest
{
    private static readonly string[] s_always = ["SettingsButton", "MiniButton", "ListButton", "SeekSlider", "ElapsedButton", "VolumeButton", "VolumeSlider", "이전 곡", "PlayButton", "다음 곡", "ShuffleButton", "RepeatButton", "Minimize", "Maximize", "Close"];
    private static readonly string[] s_tall = [.. s_always, "LyricsButton"];

    // 있어야 할 것이 창 안에 온전한 크기로 있고 서로 겹치지 않는다
    private static void CheckLayout(App app, string size, string[] names)
    {
        Native.GetWindowRect(app.Window, out var window);
        var places = names.Select(n => (Name: n, At: app.Get(n).Bounds)).ToList();
        foreach (var (name, at) in places)
        {
            Assert.IsTrue(at.Left >= window.Left && at.Top >= window.Top && at.Right <= window.Right && at.Bottom <= window.Bottom, $"{size}: '{name}'이(가) 창 밖에 있음");
            Assert.IsTrue(at.Right - at.Left >= 28 && at.Bottom - at.Top >= 20, $"{size}: '{name}'이(가) 잘림: {at.Right - at.Left}x{at.Bottom - at.Top}");
        }
        for (int i = 0; i < places.Count; i++)
            for (int j = 0; j < i; j++)
            {
                var (a, b) = (places[i].At, places[j].At);
                int wide = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left), high = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
                // 막대는 잡기 쉽게 보이는 것보다 크게 잡혀 있어 지난 시간과 몇 점 겹친다
                bool slider = places[i].Name.EndsWith("Slider") || places[j].Name.EndsWith("Slider");
                Assert.IsFalse(wide > 0 && high > (slider ? 10 : 0), $"{size}: '{places[i].Name}'과(와) '{places[j].Name}'이(가) 겹침 ({wide}x{high})");
            }
    }

    [TestMethod, Feature("화면-1")]
    public void 어떤_크기에서도_버튼이_가려지거나_겹치지_않는다()
    {
        var app = Start(new { Files = new[] { Folder.Silent("가", lyrics: "가사"), Folder.Silent("나") } });
        foreach (var (width, height) in new[] { (1312, 784), (960, 530), (940, 784), (560, 784), (1600, 600), (1312, 470), (820, 206), (560, 206), (560, 470) })
        {
            app.Resize(width, height);
            bool list = width >= 960 && height >= 500;
            app.Until(() => app.Has("TrackList") == list, $"{width}x{height}: 재생목록이 {(list ? "보이기" : "숨기")}");
            CheckLayout(app, $"{width}x{height}", [.. height >= 500 ? s_tall : s_always, .. list ? new[] { "SortButton", "AddButton", "SavedButton", "ClearButton" } : []]);
        }
    }

    [TestMethod, Feature("화면-1")]
    public void 납작한_창으로_바꿨다가_돌아온다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        Native.GetWindowRect(app.Window, out var before);
        app.Click("납작한 창으로");
        app.Get("큰 창으로");
        app.Until(() => { Native.GetWindowRect(app.Window, out var now); return now.Bottom - now.Top < 260; }, "납작해지기");
        CheckLayout(app, "납작한 창", s_always);
        app.Click("PlayButton");
        app.Until(() => app.Playing, "납작한 창에서 재생");
        app.Restart();
        app.Get("큰 창으로");
        app.Click("MiniButton");
        app.Get("납작한 창으로");
        app.Same(before, () => { Native.GetWindowRect(app.Window, out var now); return now; }, "처음 크기와 자리");
    }

    [TestMethod, Feature("화면-1", "화면-2")]
    public void 재생목록을_숨기면_다음에도_숨겨져_있다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        app.Click("ListButton");
        app.Until(() => !app.Has("TrackList"), "숨기기");
        app.Restart();
        Assert.IsFalse(app.Has("TrackList"));
        app.Click("ListButton");
        app.Until(() => app.Has("TrackList"), "보이기");
    }

    [TestMethod, Feature("화면-2")]
    public void 창_자리와_크기와_최대화를_기억한다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        Native.SetWindowPos(app.Window, 0, 140, 90, 1100, 650, 0x0014);
        app.Restart();
        app.Same((140, 90, 1240, 740), Place, "옮긴 자리");
        Native.PostMessage(app.Window, 0x0112, 0xF030, 0);      // 최대화 버튼
        app.Until(() => Native.IsZoomed(app.Window), "최대화");
        app.Restart();
        app.Until(() => Native.IsZoomed(app.Window), "다시 켜도 최대화");
        Native.PostMessage(app.Window, 0x0112, 0xF120, 0);      // 되돌리기 버튼
        app.Same((140, 90, 1240, 740), Place, "최대화하기 전의 자리");

        (int, int, int, int) Place() { Native.GetWindowRect(app.Window, out var r); return (r.Left, r.Top, r.Right, r.Bottom); }
    }

    [TestMethod, Feature("화면-2")]
    public void 없어진_모니터에_있던_창은_보이는_곳에_뜬다()
    {
        var app = Start(new { Files = Folder.Silents("가"), Window = new { X = 30000, Y = 20000, Width = 1000, Height = 600, Maximized = false } });
        Native.GetWindowRect(app.Window, out var r);
        Assert.AreNotEqual(0, Native.MonitorFromPoint(new() { X = (r.Left + r.Right) / 2, Y = r.Top + 20 }, 0), $"창이 화면 밖에 있음: {r.Left},{r.Top}");
    }

    [TestMethod, Feature("화면-2")]
    public void 재생목록의_폭을_기억한다()
    {
        int Width(double share)
        {
            var app = Start(new { Files = Folder.Silents("가"), ListShare = share });
            var list = app.Get("TrackList").Bounds;
            app.Close();
            Assert.AreEqual(share, (double)app.Saved("ListShare")!, "켰다 끄기만 했는데 폭이 바뀜");
            return list.Right - list.Left;
        }
        int narrow = Width(30), wide = Width(60);
        Assert.IsTrue(wide > narrow * 1.6, $"폭이 달라지지 않음: {narrow}, {wide}");
    }

    [TestMethod, Feature("화면-6")]
    public void 긴_제목이_다른_것을_밀어내지_않는다()
    {
        string title = "아주긴제목" + new string('가', 80), artist = "긴가수" + new string('나', 80);
        var app = Start(new { Files = new[] { Folder.Silent(title, artist), Folder.Silent("나") } });
        foreach (var (width, height) in new[] { (1312, 784), (560, 784), (560, 206) })
        {
            app.Resize(width, height);
            CheckLayout(app, $"긴 제목 {width}x{height}", s_always);
            Native.GetWindowRect(app.Window, out var window);
            foreach (var text in app.All(title).Where(t => t.Visible)) Assert.IsTrue(text.Bounds.Left >= window.Left && text.Bounds.Right <= window.Right, $"{width}x{height}: 제목이 창 밖으로 나감");
        }
        app.Resize(1312, 784);
        app.Until(() => app.Has("TrackList"), "재생목록");
        var texts = app.Row(title).Find(Windows.Win32.UI.Accessibility.UIA_CONTROLTYPE_ID.UIA_TextControlTypeId).ToList();
        Assert.AreEqual("1:00", texts[^1].Name);
        Assert.IsTrue(texts[0].Bounds.Right <= texts[^1].Bounds.Left && texts[1].Bounds.Right <= texts[^1].Bounds.Left, "제목이 곡 길이를 덮음");
    }

    // ------------------------------------------------------------ 그림을 찍어서 본다

    private static bool Red((int R, int G, int B) p) => p.R > p.G + 60 && p.R > p.B + 60;
    private static bool Green((int R, int G, int B) p) => p.G > p.R + 60 && p.G > p.B + 60;

    // 뒤에 있는 바탕화면이 비치면 PC마다 결과가 다르므로 불투명한 유리로 켠다
    private App StartOpaque(params string[] files) => Start(new { Files = files, Transparency = 0, Tone = 0, TintStrength = 100, Dim = 0 });

    // 재생 화면에서 앨범아트와 스펙트럼이 있는 곳
    private static (int, int, int, int) Stage(App app) { var seek = app.Get("SeekSlider").Bounds; return (seek.Left, app.Get("SettingsButton").Bounds.Bottom, seek.Right, seek.Top - 70); }

    [TestMethod, Feature("정보-4", "목록-12")]
    public void 지금_곡과_각_줄에_제_앨범아트가_나온다()
    {
        Shot.SkipIfLocked();
        var app = StartOpaque(Folder.Silent("가", art: (230, 20, 20)), Folder.Silent("나", art: (20, 200, 20)));
        double Big(Func<(int, int, int), bool> color) => Shot.Of(app.Window).Share(Stage(app), color);
        double Small(string title, Func<(int, int, int), bool> color) { var r = app.Row(title).Bounds; return Shot.Of(app.Window).Share((r.Left, r.Top, r.Left + 90, r.Bottom), color); }
        app.Until(() => Big(Red) > 0.1, "빨간 앨범아트");
        app.Until(() => Small("가", Red) > 0.2 && Small("나", Green) > 0.2, "목록의 작은 그림");
        Assert.IsTrue(Small("가", Green) < 0.02 && Small("나", Red) < 0.02, "다른 곡의 그림이 섞임");
        app.Click("다음 곡");
        app.Until(() => Big(Green) > 0.1 && Big(Red) < 0.02, "초록 앨범아트로 바뀌기");
    }

    [TestMethod, Feature("화면-4")]
    public void 재생하면_스펙트럼과_등이_움직이고_멈추면_멈춘다()
    {
        Shot.SkipIfLocked();
        var app = StartOpaque(Folder.Silent("가", tone: true));      // 음량은 0
        // 재생하면 앨범아트도 움직이므로 가수 이름과 재생 막대 사이만 본다
        var seek = app.Get("SeekSlider").Bounds;
        var stage = (seek.Left, app.All("가수").Min(t => t.Bounds.Left < seek.Right ? t.Bounds.Bottom : int.MaxValue) + 4, seek.Right, seek.Top);
        int Moving() { var first = Shot.Of(app.Window); Thread.Sleep(250); return first.Changed(Shot.Of(app.Window), stage); }
        app.Until(() => Moving() == 0, "멈춰 있을 때는 그대로");
        app.Click("PlayButton");
        app.Until(() => Moving() > 300, "재생하면 움직이기");
        for (int i = 0; i < 4; i++) { Thread.Sleep(250); Assert.IsTrue(Moving() > 100, "재생하는데 스펙트럼이 멈춤"); }
        app.Click("PlayButton");
        app.Until(() => Moving() == 0, "멈추면 가라앉기", 10);
    }

    [TestMethod, Feature("화면-4")]
    public void 시각화를_바꾸면_바로_나오고_움직이며_멈추면_멈춘다()
    {
        Shot.SkipIfLocked();
        var app = StartOpaque(Folder.Silent("가", tone: true));
        var seek = app.Get("SeekSlider").Bounds;
        var stage = (seek.Left, app.All("가수").Min(t => t.Bounds.Left < seek.Right ? t.Bounds.Bottom : int.MaxValue) + 4, seek.Right, seek.Top);
        int Moving() { var first = Shot.Of(app.Window); Thread.Sleep(250); return first.Changed(Shot.Of(app.Window), stage); }
        app.Click("SettingsButton");
        app.OpenPage("모양");
        var before = Shot.Of(app.Window);
        foreach (string name in new[] { "오실로스코프", "아날로그 미터", "홀로그램 지형", "은하", "오로라", "스펙트럼" })
        {
            app.Choose("시각화 종류", name);
            app.Until(() => Shot.Of(app.Window).Changed(before, stage) > 300 && Moving() == 0, $"{name}: 멈춰 있을 때 그리고 쉬기");
            app.Click("PlayButton");
            app.Until(() => Moving() > 50, $"{name}: 재생하면 움직이기");
            app.Click("PlayButton");
            app.Until(() => Moving() == 0, $"{name}: 멈추면 쉬기", 10);
            before = Shot.Of(app.Window);
        }
        // 시각화의 왼쪽과 오른쪽 절반을 누르면 앞뒤로 바뀌고, 끝에서는 반대쪽 끝으로 이어진다. 열려 있는 설정 창도 따라온다
        var (left, right) = (app.Get("이전 시각화").Bounds, app.Get("다음 시각화").Bounds);
        Assert.IsTrue(left.Right <= right.Left + 1 && Math.Abs(left.Right - left.Left - (right.Right - right.Left)) <= 1, "왼쪽과 오른쪽이 절반씩이 아님");
        Assert.IsTrue(left.Top >= stage.Item2 - 4 && left.Bottom - left.Top > 60, "누르는 자리가 시각화와 다름");
        void Turn(string button, int id, string name)
        {
            app.Click(button);
            app.Same(id, () => (int?)app.Saved("Visualizer") ?? 0, $"{button}: 저장");
            app.Same(name, () => app.All("시각화 종류").First(e => e.Type == Windows.Win32.UI.Accessibility.UIA_CONTROLTYPE_ID.UIA_ComboBoxControlTypeId).State, $"{button}: 설정 창");
        }
        Turn("이전 시각화", 5, "오로라");
        Turn("이전 시각화", 4, "은하");
        Turn("다음 시각화", 5, "오로라");
        Turn("다음 시각화", 0, "스펙트럼");
        Turn("다음 시각화", 1, "오실로스코프");
    }

    [TestMethod, Feature("화면-3")]
    public void 유리의_어둡기와_색이_창에_나타난다()
    {
        Shot.SkipIfLocked();
        var app = StartOpaque(Folder.Silent("가"));
        app.Click("SettingsButton");
        app.OpenPage("모양");
        // 설정 창에 가려지지 않아도 찍히므로 빈 유리인 재생목록 아래쪽을 본다
        var list = app.Get("TrackList").Bounds;
        var glass = (list.Left + 40, list.Bottom - 200, list.Right - 40, list.Bottom - 40);
        double bright = Shot.Of(app.Window).Brightness(glass);
        Assert.IsTrue(bright > 5, "창이 검음");
        app.Get("배경 어둡게").Value = 100;
        app.Until(() => Shot.Of(app.Window).Brightness(glass) < bright - 5, "어둡게 하면 어두워지기");
        app.Get("배경 어둡게").Value = 0;
        app.Until(() => Math.Abs(Shot.Of(app.Window).Brightness(glass) - bright) < 3, "되돌리기");
        var before = Shot.Of(app.Window).Average(glass);
        app.Choose("유리 색", "숲");
        app.Until(() => { var now = Shot.Of(app.Window).Average(glass); return Math.Abs(now.R - before.R) + Math.Abs(now.G - before.G) + Math.Abs(now.B - before.B) > 8; }, "색 바뀌기");
    }
}
