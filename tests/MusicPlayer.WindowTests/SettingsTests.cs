using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Tests;
using Windows.Win32.UI.Accessibility;

namespace MusicPlayer.WindowTests;

[WindowTestClass]
public class SettingsTests : WindowTest
{
    private static readonly string[] s_pages = ["모양", "재생", "재생목록", "단축키", "창", "프로그램"];

    [TestMethod, Feature("설정-1")]
    public void 여섯_화면이_모두_열리고_Esc로_닫힌다()
    {
        var app = Start(new { Files = Folder.Silents("가") });
        app.Click("SettingsButton");
        app.Same(string.Join(" ", s_pages), () => string.Join(" ", app.Get("PageList").Items.Select(p => p.Name)), "화면 목록");
        foreach (string page in s_pages) app.OpenPage(page);
        app.Get(System.Diagnostics.FileVersionInfo.GetVersionInfo(app.Process.MainModule!.FileName).ProductVersion!.Split('+')[0]);     // 정보에 나오는 버전
        app.Key(0x1B, app.Windows().First(w => Native.TitleOf(w) == "설정"));
        app.Until(() => !app.Has("PageList"), "Esc로 닫기");
        app.Click("SettingsButton");
        app.Get("PageList");
    }

    // 화면에 나오는 항목을 스스로 찾아 바꿔 본다. 설정이 늘어도 고칠 것이 없다.
    // 소리 장치는 이 PC의 것을 바꾸므로, 시작 프로그램과 파일 연결은 Windows의 설정이라 뺀다. 단축키는 ShortcutTests에서 본다
    [TestMethod, Feature("설정-1", "저장-1")]
    [DataRow("모양"), DataRow("재생"), DataRow("재생목록"), DataRow("창")]
    public void 바꾼_설정이_저장되고_다시_켜도_그대로다(string page)
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        app.Same(true, () => app.Saved("LyricsSize") is not null, "처음 저장");
        app.Click("SettingsButton");
        app.OpenPage(page);
        var items = app.Get("PageScroll").Find(UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId).Where(b => b.CanToggle)
            .Concat(app.Get("PageScroll").Find(UIA_CONTROLTYPE_ID.UIA_SliderControlTypeId))
            .Concat(app.Get("PageScroll").Find(UIA_CONTROLTYPE_ID.UIA_ComboBoxControlTypeId)).Where(i => i.Name != "출력 장치").Select(i => (i.Name, i.Type)).ToList();
        Assert.IsTrue(items.Count >= 2, "설정을 찾지 못함");
        var changed = new HashSet<string>();
        foreach (var (name, type) in items)
        {
            var before = app.SavedSettings();
            Element Item() => app.All(name).First(i => i.Type == type);
            if (type == UIA_CONTROLTYPE_ID.UIA_SliderControlTypeId) Item().Value = Item().Value > 50 ? 12 : 88;
            else if (type == UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId) Item().Click();
            else Item().ChooseOther();
            string[] Different() => [.. app.SavedSettings().Where(p => before.GetValueOrDefault(p.Key) != p.Value).Select(p => p.Key)];
            app.Until(() => Different().Length > 0, $"'{name}' 저장");
            Assert.AreEqual(1, Different().Length, $"'{name}' 하나를 바꿨는데 함께 바뀜: {string.Join(", ", Different())}");
            Assert.IsTrue(changed.Add(Different()[0]), $"'{name}'이(가) 다른 항목과 같은 설정을 바꿈: {Different()[0]}");
        }
        var saved = app.SavedSettings();
        string shown = Shown();
        app.Restart();
        app.Click("SettingsButton");
        app.OpenPage(page);
        Assert.AreEqual(shown, Shown(), "다시 켜니 화면의 값이 다름");
        app.Close();
        CollectionAssert.AreEquivalent(saved.ToList(), app.SavedSettings().ToList(), "다시 켜니 저장된 값이 다름");

        string Shown() => string.Join(", ", items.Select(i => $"{i.Name}={app.All(i.Name).First(e => e.Type == i.Type).State}"));
    }

    [TestMethod, Feature("설정-1")]
    public void 바꾸면_바로_적용된다()
    {
        var app = Start(new { Files = new[] { Folder.Silent("가", "하"), Folder.Silent("나", "타") } });
        app.Same("가 나", app.Rows, "처음 순서");
        app.Click("SettingsButton");
        app.OpenPage("재생목록");
        app.Choose("정렬 기준", "곡명");
        app.Choose("정렬 방향", "내림차순");
        app.Same("나 가", app.Rows, "정렬");
        app.OpenPage("창");
        Assert.IsFalse(Native.IsTopmost(app.Window));
        app.Click("항상 위에 표시"); app.Until(() => Native.IsTopmost(app.Window), "항상 위");
        app.Click("항상 위에 표시"); app.Until(() => !Native.IsTopmost(app.Window), "항상 위 끄기");
        app.Click("작업 표시줄에 곡명 표시"); app.Same("CMP", () => Native.TitleOf(app.Window), "작업 표시줄의 이름");
        app.Click("작업 표시줄에 곡명 표시"); app.Same("CMP - 가", () => Native.TitleOf(app.Window), "작업 표시줄의 곡명");
    }

    [TestMethod, Feature("화면-8")]
    public void 언어를_바꾸면_켜진_채로_모두_바뀐다()
    {
        var app = Start(new { Files = Folder.Silents("가") });
        app.Click("SettingsButton");
        app.OpenPage("프로그램");
        app.Choose("표시 언어", "English");
        app.Same("Play", () => app.Name("PlayButton"), "영어");
        app.Same("1 song", () => app.Name("CountText"), "영어");
        app.Same("Program", () => app.Name("PageTitle"), "설정 창도 영어");
        app.Choose("Display language", "日本語");
        app.Same("再生", () => app.Name("PlayButton"), "일본어");
        app.Same("全1曲", () => app.Name("CountText"), "일본어");
        app.Restart();
        Assert.AreEqual("再生", app.Name("PlayButton"), "다시 켜니 언어가 바뀜");
    }

    // 창에 그려진 문구가 영어와 일본어에서 다른 버튼을 밀어내지 않는지
    [TestMethod, Feature("화면-8")]
    [DataRow(2, "Settings"), DataRow(3, "設定")]
    public void 다른_언어의_설정_화면도_모두_열린다(int language, string title)
    {
        var app = Start(new { Files = Folder.Silents("가"), Language = language });
        Assert.AreEqual(title, app.Name("SettingsButton"));
        app.Click("SettingsButton");
        foreach (var page in app.Get("PageList").Items.ToList())
        {
            app.OpenPage(page.Name);
            var area = app.Get("PageScroll").Bounds;
            foreach (var text in app.Get("PageScroll").Find(UIA_CONTROLTYPE_ID.UIA_TextControlTypeId).Where(t => t.Visible))
            {
                Assert.IsFalse(text.Name.Any(c => c is >= '가' and <= '힣') && text.Name != "한국어", $"한국어가 남음: {text.Name}");
                Assert.IsTrue(text.Bounds.Right <= area.Right, $"글자가 밖으로 나감: {text.Name}");
            }
        }
    }

    [TestMethod, Feature("화면-8")]
    public void 가사_글자_크기가_바뀐다()
    {
        var app = Start(new { Files = new[] { Folder.Silent("가", lyrics: "첫 줄\n둘째 줄\n셋째 줄") }, ShowLyrics = true });
        app.Until(() => app.Get("LyricsText").Height > 0, "가사 보이기");
        int medium = app.Get("LyricsText").Height;
        app.Click("SettingsButton");
        app.OpenPage("모양");
        app.Choose("글자 크기", "크게"); app.Until(() => app.Get("LyricsText").Height > medium, "크게");
        app.Choose("글자 크기", "작게"); app.Until(() => app.Get("LyricsText").Height < medium, "작게");
    }
}

[WindowTestClass]
public class StorageTests : WindowTest
{
    [TestMethod, Feature("저장-1")]
    public void 쓰던_상태_그대로_다시_켜진다()
    {
        var app = Start(new { Files = Folder.Silents("가 나 다") });
        app.Get("VolumeSlider").Value = 35;
        app.Click("ShuffleButton");
        app.Click("RepeatButton"); app.Click("RepeatButton");
        app.Get("SearchBox").Text = "다";
        app.Same("다", app.Rows, "검색");
        app.Row("다").Select();
        app.Key(0x0D);
        app.Until(() => app.Now == "다" && app.Playing, "'다' 재생");
        app.Restart();
        Assert.AreEqual(("다", false, 35.0, true, "한 곡 반복", "총 3곡"),
            (app.Now, app.Playing, app.Get("VolumeSlider").Value, app.Get("ShuffleButton").IsOn, app.Name("RepeatButton"), app.Name("CountText")));
    }

    [TestMethod, Feature("저장-1")]
    public void 갑자기_꺼져도_바꾼_것이_남는다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        app.Get("VolumeSlider").Value = 35;
        app.Same(35.0, () => (double?)app.Saved("Volume"), "바꾸고 잠시 뒤 저장");
        app.Process.Kill();
        app.Process.WaitForExit();
        app.Restart();
        Assert.AreEqual((35.0, "총 2곡"), (app.Get("VolumeSlider").Value, app.Name("CountText")));
    }

    [TestMethod, Feature("저장-3")]
    public void 저장하지_못하면_알리고_되면_저장한다()
    {
        var app = Start(new { Files = Folder.Silents("가 나") });
        app.Until(() => app.Saved("LyricsSize") is not null, "처음 저장");
        using (new FileStream(app.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.Read))      // 백신이나 백업 프로그램이 잡고 있는 것처럼
        {
            app.Get("VolumeSlider").Value = 35;
            app.Until(() => app.Find("NoticeText")?.Name.Contains("저장") == true, "알림", 12);
            StringAssert.Contains(app.Name("NoticeText"), "다른 프로그램", "이유");
            Assert.AreNotEqual(35.0, (double?)app.Saved("Volume"));
        }
        app.Same(35.0, () => (double?)app.Saved("Volume"), "놓아준 뒤 저장", 15);
    }
}
