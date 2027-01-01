using System.IO.Pipes;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Tests;
using Windows.Win32.UI.Accessibility;

namespace MusicPlayer.WindowTests;

/// <summary>재생목록 화면.</summary>
[WindowTestClass]
public class ListTests : WindowTest
{
    private const int Delete = 0x2E, Enter = 0x0D, Escape = 0x1B, Menu = 0x5D;

    // 우클릭 메뉴의 '재생목록에 추가'가 켜진 플레이어에 넘기는 것과 같다
    private static void Add(App app, params string[] files)
    {
        using var pipe = new NamedPipeClientStream(".", $"{App.Id}-{app.Profile}.{app.Process.SessionId}", PipeDirection.Out);
        pipe.Connect(3000);
        JsonSerializer.Serialize(pipe, new { Files = files, Add = true });
    }

    // 목록에 포커스를 준다. 돋보기로 검색창을 열었다가 Esc로 닫으면 앱이 목록으로 옮긴다
    private static void FocusList(App app)
    {
        app.Click("FindButton");
        app.Get("SearchBox");
        app.Key(Escape);
        app.Until(() => app.Has("FindButton"), "검색창 닫기");
    }

    private static void Select(App app, string title) => app.Row(title).Select();

    [TestMethod, Feature("목록-1", "화면-7")]
    public void 곡을_추가하면_듣던_곡은_그대로고_몇_곡인지_알린다()
    {
        var app = Start(new { Files = Folder.Silents("나 라") });
        string[] more = Folder.Silents("가 다");
        Add(app, more);
        app.Same("2곡을 추가했습니다", () => app.Name("NoticeText"), "알림");
        app.Same("가 나 다 라", app.Rows, "순서에 맞는 자리에");
        Assert.AreEqual(("총 4곡", "나", false), (app.Name("CountText"), app.Now, app.Playing));
        Add(app, more[0]);
        app.Same("이미 재생목록에 있는 곡입니다", () => app.Name("NoticeText"), "있는 곡");
        app.Same("가 나 다 라", app.Rows, "두 번 들어감");
        File.WriteAllText(Folder["글.txt"], "글");
        Add(app, Folder["글.txt"]);
        app.Same("새로 추가할 음악 파일이 없습니다", () => app.Name("NoticeText"), "음악이 아닌 파일");
    }

    [TestMethod, Feature("목록-4", "연동-2")]
    public void 파일을_열면_더하거나_새_재생목록을_만든다()
    {
        string one = Folder.Silent("하나"), two = Folder.Silent("둘");
        var app = Start(new { Files = Folder.Silents("가 나") });
        Assert.AreEqual(0, Exit(app.Run(one)));
        app.Until(() => app.Now == "하나" && app.Playing, "연 곡 재생");
        Assert.AreEqual("총 3곡", app.Name("CountText"));

        app.Click("SettingsButton");
        app.OpenPage("재생목록");
        app.Click("파일을 열 때 재생목록 새로 만들기");
        app.Click("Close");
        Assert.AreEqual(0, Exit(app.Run(two)));
        app.Until(() => app.Now == "둘" && app.Playing, "연 곡 재생");
        app.Same("둘", app.Rows, "새 재생목록");
        app.Same("둘", () => app.SavedFiles, "저장");
    }

    private static int Exit(System.Diagnostics.Process process)
    {
        Assert.IsTrue(process.WaitForExit(8000), "나중에 켠 것이 끝나지 않음");
        return process.ExitCode;
    }

    [TestMethod, Feature("목록-5")]
    public void 고른_곡만_지우고_비우기는_물어본다()
    {
        var app = Start(new { Files = Folder.Silents("가 나 다 라 마"), ListShare = 20 });
        FocusList(app);
        Select(app, "나");
        app.Key(Delete);
        app.Same("가 다 라 마", app.Rows, "하나 지우기");
        app.Row("가").Select();
        app.Row("라").AlsoSelect();
        app.Key(Delete);
        app.Same("다 마", app.Rows, "떨어진 두 곡 지우기");
        app.Click("ClearButton");
        app.Get("재생목록을 비울까요?");
        Assert.AreEqual("총 2곡", app.Name("CountText"), "묻기만 했는데 비워짐");
        app.Click("비우기");
        app.Same("총 0곡", () => app.Name("CountText"), "비우기");
        app.Get("재생할 곡이 없습니다");
        app.Same("", () => app.SavedFiles, "저장");
        Assert.AreEqual(5, Directory.GetFiles(Folder.FullPath).Length, "음악 파일이 지워짐");
        app.Click("PlayButton"); app.Click("다음 곡");      // 빈 목록에서 눌러도 괜찮다
        app.Close();
    }

    [TestMethod, Feature("목록-8")]
    public void 검색하면_찾은_곡만_보이고_지우면_돌아온다()
    {
        string[] files = [Folder.Silent("봄노래", "김가수"), Folder.Silent("여름", "이가수"), Folder.Silent("Winter", "박가수")];
        var app = Start(new { Files = files });
        foreach (var (word, found) in new[] { ("여름", "여름"), ("wint", "Winter"), ("김가수", "봄노래"), ("보", "봄노래") })
        {
            app.Get("SearchBox").Text = word;
            app.Same(found, app.Rows, word);
        }
        app.Get("SearchBox").Text = "없는 곡";
        app.Until(() => app.Has("찾는 곡이 없습니다"), "못 찾았다는 안내");
        Assert.AreEqual("총 3곡", app.Name("CountText"));
        app.Get("SearchBox").Text = "";
        app.Same(3, () => app.Rows().Split(' ').Length, "모두 보이기");
    }

    [TestMethod, Feature("재생-6", "목록-12")]
    public void 메뉴로_다음_곡을_예약하고_취소한다()
    {
        var app = Start(new { Files = Folder.Silents("가 나 다 라"), ListShare = 20 });
        FocusList(app);
        // 메뉴 키는 포커스가 있는 줄(지금 곡)에서 메뉴를 연다
        app.Key(Menu);
        foreach (string item in new[] { "재생", "다음 재생곡으로 예약", "목록에서 삭제" }) app.Until(() => app.All(item).Any(e => e.Type == UIA_CONTROLTYPE_ID.UIA_MenuItemControlTypeId), $"메뉴의 '{item}'");
        app.All("다음 재생곡으로 예약").First(e => e.Type == UIA_CONTROLTYPE_ID.UIA_MenuItemControlTypeId).Click();
        app.Same("가", () => app.Name("ReservedTitle"), "예약 표시");
        app.Click("다음 곡"); app.Same("가", () => app.Now, "예약한 곡");
        app.Until(() => app.Find("ReservedTitle") is null, "예약이 풀리기");
    }

    [TestMethod, Feature("목록-9")]
    public void 재생목록을_저장하고_불러오고_바꾸고_지운다()
    {
        var app = Start(new { Files = Folder.Silents("가 나 다") });
        app.Click("SavedButton");
        app.Get("저장된 재생목록이 없습니다");
        Assert.IsFalse(app.Get("SaveButton").Enabled, "이름 없이 저장할 수 있음");
        app.Get("NameBox").Text = "내 목록";
        app.Until(() => app.Get("SaveButton").Enabled, "저장 버튼 켜기");
        app.Click("SaveButton");
        app.Until(() => app.Find("NoticeText")?.Name.Contains("내 목록") == true, "저장했다는 알림");
        app.Until(() => app.Find("NameBox") is null, "창 닫히기");

        // 다른 목록을 듣다가 불러온다. 지금 목록은 저장되어 있지 않으므로 묻는다
        Add(app, Folder.Silent("라"));
        app.Same("총 4곡", () => app.Name("CountText"), "한 곡 추가");
        app.Click("SavedButton");
        app.Click("내 목록");
        app.Get("'내 목록' 재생목록을 불러올까요?");
        app.Click("CancelButton");
        app.Until(() => app.Has("NameBox"), "취소하면 목록으로");
        app.Click("내 목록");
        app.Click("AnswerButton");
        app.Same("총 3곡", () => app.Name("CountText"), "불러오기");
        app.Same("가 나 다", app.Rows, "불러온 곡");

        app.Restart();
        app.Click("SavedButton");
        app.Get("내 목록");
        app.Click("재생목록 삭제");
        app.Get("'내 목록' 재생목록을 삭제할까요?");
        app.Click("AnswerButton");
        app.Until(() => app.Find("AnswerButton") is null, "창 닫히기");
        app.Click("SavedButton");
        app.Get("저장된 재생목록이 없습니다");
        Assert.AreEqual("총 3곡", app.Name("CountText"), "저장된 것을 지웠는데 지금 목록이 바뀜");
    }

    [TestMethod, Feature("목록-10")]
    public void 없어진_파일은_묻고_지운다()
    {
        string[] files = Folder.Silents("가 나 다");
        File.Delete(files[1]);
        var app = Start(new { Files = files });
        app.Until(() => app.Has("1곡의 파일이 기존 경로에 없습니다. 재생목록에서 삭제할까요?"), "질문", 8);
        Assert.AreEqual("총 3곡", app.Name("CountText"), "묻기도 전에 지움");
        app.All("삭제").First(e => e.IsButton).Click();
        app.Same("가 다", app.Rows, "없는 곡만 지우기");
    }

    [TestMethod, Feature("목록-10", "재생-3")]
    public void 그대로_두기로_한_곡은_다시_묻지_않고_돌아오면_재생된다()
    {
        string[] files = Folder.Silents("가 나 다");
        byte[] kept = File.ReadAllBytes(files[1]);
        File.Delete(files[1]);
        var app = Start(new { Files = files });
        app.Get("그대로 두기", 8).Click();
        app.Until(() => !app.Has("그대로 두기"), "질문 닫히기");
        app.Click("다음 곡"); app.Same("다", () => app.Now, "없는 곡 건너뛰기");
        app.Restart();
        Thread.Sleep(2500);
        Assert.IsFalse(app.Has("그대로 두기"), "다시 물음");
        Assert.AreEqual("총 3곡", app.Name("CountText"));
        app.Close();
        File.WriteAllBytes(files[1], kept);
        app.Restart();
        app.Same("가 나 다", app.Rows, "돌아온 곡");
        app.Click("이전 곡"); app.Same("나", () => app.Now, "돌아온 곡으로 넘기기");
    }

    [TestMethod, Feature("목록-11")]
    public void 지금_곡이_목록_가운데에_온다()
    {
        string[] files = [.. Enumerable.Range(1, 60).Select(i => Folder.Silent($"곡{i:00}", seconds: 1))];
        var app = Start(new { Files = files, CurrentFile = files[29] });
        void InMiddle(string title) => app.Until(() =>
        {
            var (list, row) = (app.Get("TrackList"), app.Row(title));
            return row.Visible && Math.Abs(row.Middle - list.Middle) < row.Height;
        }, $"{title}이(가) 가운데");
        app.Same("곡30", () => app.Now, "지난번에 듣던 곡");
        InMiddle("곡30");
        for (int i = 0; i < 8; i++) app.Click("다음 곡");
        app.Same("곡38", () => app.Now, "여덟 곡 뒤");
        InMiddle("곡38");
    }

    [TestMethod, Feature("목록-12")]
    public void 넓으면_시간까지_좁으면_간소하게_보여준다()
    {
        var app = Start(new { Files = new[] { Folder.Silent("가", "가수A"), Folder.Silent("나", null) } });
        string Texts(string title) => string.Join("|", app.Row(title).Texts);
        Assert.AreEqual("가|가수A|1:00", Texts("가"));
        Assert.AreEqual("나|알 수 없는 아티스트|1:00", Texts("나"));
        double high = app.Row("가").Height;
        app.Resize(700, 784);
        app.Until(() => app.Find("TrackList") is null, "좁은 창에서는 목록이 숨기");
        app.Click("ListButton");
        app.Until(() => app.Has("TrackList"), "버튼에 붙어 열리기");
        app.Until(() => Texts("가") == "가|가수A" && app.Row("가").Height < high, "간소한 줄");
    }
}
