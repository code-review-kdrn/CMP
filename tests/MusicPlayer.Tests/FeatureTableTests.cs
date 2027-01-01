using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using MusicPlayer.Settings;

namespace MusicPlayer.Tests;

/// <summary>기능 표(docs/test-plan.md)와 소스, 테스트, 설치 스크립트가 어긋나지 않았는지 본다. 실패하면 표나 테스트를 빠뜨린 것이다.</summary>
[TestClass]
public class FeatureTableTests
{
    private sealed record Row(string Id, string[] Files, string[] Ways, string Priority);

    private static readonly string s_plan = Repository.Text(@"docs\test-plan.md");
    private static readonly string s_setup = Repository.Text(@"tools\setup.iss");

    private static readonly List<Row> s_rows = [.. s_plan.Split('\n')
        .Where(line => Regex.IsMatch(line, @"^\| \S+-\d+ \|"))
        .Select(line => line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray())
        .Select(cells => cells.Length == 6 ? new Row(cells[0], Quoted(cells[2]), cells[4].Split(", "), cells[5]) : throw new FormatException($"칸이 여섯이 아님: {cells[0]}"))];

    // 3장의 '공용 파일' 줄
    private static readonly string[] s_shared = [.. Quoted(s_plan.Split('\n').Single(line => line.TrimStart().StartsWith("`App.xaml`"))).Where(f => !f.StartsWith('<'))];

    private static string[] Quoted(string text) => [.. Regex.Matches(text, "`([^`]+)`").Select(m => m.Groups[1].Value)];

    private static void AreSame(IEnumerable<string> expected, IEnumerable<string> actual, string missing, string extra)
    {
        string[] less = [.. expected.Except(actual).Order()], more = [.. actual.Except(expected).Order()];
        if (less.Length + more.Length > 0) Assert.Fail($"{missing}: {string.Join(" ", less)} / {extra}: {string.Join(" ", more)}");
    }

    [TestMethod]
    public void 표가_바르게_적혀_있다()
    {
        Assert.IsTrue(s_rows.Count >= 65, $"표에서 읽은 기능이 {s_rows.Count}개뿐");
        CollectionAssert.AllItemsAreUnique(s_rows.Select(r => r.Id).ToList());
        foreach (var row in s_rows)
        {
            Assert.IsTrue(row.Files.Length > 0, $"{row.Id}: 파일이 없음");
            Assert.IsTrue(row.Ways.All(w => w is "자동" or "창" or "직접"), $"{row.Id}: 방법");
            Assert.IsTrue(row.Priority is "높음" or "중간" or "낮음", $"{row.Id}: 우선");
        }
    }

    [TestMethod]
    public void 모든_소스_파일이_표에_있다()
    {
        string source = Path.Combine(Repository.Root, "src", "MusicPlayer");
        string[] kinds = [".cs", ".xaml", ".txt", ".manifest", ".csproj"], skip = ["bin", "obj", "Assets"];
        var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories)
            .Where(f => kinds.Contains(Path.GetExtension(f)) && !Path.GetRelativePath(source, f).Split('\\').Any(skip.Contains))
            .Select(f => Path.GetFileName(f)).ToList();
        CollectionAssert.AllItemsAreUnique(files, "표는 이름만 적으므로 이름이 같은 파일이 있으면 가릴 수 없다");

        var listed = s_rows.SelectMany(r => r.Files).Concat(s_shared).Distinct().ToList();
        var paths = listed.Where(f => f.Contains('/')).ToList();       // 프로젝트 밖의 것은 경로로 적는다
        AreSame(files, listed.Except(paths), "표에 없는 파일", "표에만 있는 파일");
        foreach (string path in paths) Assert.IsTrue(Path.Exists(Path.Combine(Repository.Root, path)), $"표에만 있는 파일: {path}");
    }

    [TestMethod]
    public void 자동으로_시험하는_기능마다_테스트가_있다()
    {
        var tagged = Assembly.GetExecutingAssembly().GetTypes().SelectMany(t => t.GetMethods().Cast<MemberInfo>().Append(t))
            .SelectMany(m => m.GetCustomAttributes<FeatureAttribute>()).SelectMany(f => f.TestCategories).Distinct();
        AreSame(s_rows.Where(r => r.Ways.Contains("자동")).Select(r => r.Id), tagged, "테스트가 없는 기능", "표에 자동으로 적혀 있지 않은데 테스트가 있는 기능");
    }

    // 창 시험은 다른 프로젝트라 소스에서 읽는다
    [TestMethod]
    public void 창에서_시험하는_기능마다_시험이_있다() =>
        AreSame(s_rows.Where(r => r.Ways.Contains("창")).Select(r => r.Id),
            Directory.GetFiles(Path.Combine(Repository.Root, @"tests\MusicPlayer.WindowTests"), "*.cs").SelectMany(f => Regex.Matches(File.ReadAllText(f), @"Feature\(([^)]+)\)"))
                .SelectMany(m => Regex.Matches(m.Groups[1].Value, @"""(\S+-\d+)""")).Select(m => m.Groups[1].Value).Distinct(),
            "창 시험이 없는 기능", "표에 창으로 적혀 있지 않은데 시험이 있는 기능");

    [TestMethod]
    public void 직접_확인하는_기능마다_확인_항목이_있다() =>
        AreSame(s_rows.Where(r => r.Ways.Contains("직접")).Select(r => r.Id), Regex.Matches(s_plan, @"- \[ \] \(([^)]+)\)").Select(m => m.Groups[1].Value).Distinct(),
            "6장에 항목이 없는 기능", "표에 직접으로 적혀 있지 않은 항목");

    // 범위를 잘못 고르면 시험이 조용히 빠지므로, 도구가 표를 읽고 쓰는 파일까지 넓히는지 본다
    [TestMethod]
    [DataRow("SpectrumBars.cs", "**일부**", "화면-4", "소리-")]
    [DataRow("AdtsFile.cs", "**일부**", "정보-1", "화면-")]       // 곡 정보를 읽는 SongInfo.cs가 쓴다
    [DataRow("Styles.xaml", "**전체**", "공용 파일", "")]
    [DataRow("Player.cs", "**전체**", "영역에 걸침", "")]
    [DataRow("표에없는파일.cs", "**전체**", "기능 표에 없는", "")]
    public void 범위_도구가_바뀐_파일로_기능을_고른다(string file, string scope, string has, string not)
    {
        var start = new System.Diagnostics.ProcessStartInfo("powershell") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        foreach (string arg in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", $"[Console]::OutputEncoding = [Text.Encoding]::UTF8; & '{Path.Combine(Repository.Root, @"tests\scope.ps1")}' -Changed '{file}'" }) start.ArgumentList.Add(arg);
        using var tool = System.Diagnostics.Process.Start(start)!;
        string shown = tool.StandardOutput.ReadToEnd();
        tool.WaitForExit();
        Assert.AreEqual(0, tool.ExitCode, shown);
        StringAssert.Contains(shown, scope);
        StringAssert.Contains(shown, has);
        if (not.Length > 0) Assert.IsFalse(shown.Contains("- " + not), shown);
    }

    [TestMethod, Feature("설정-1")]
    public void 설정_창에서_바꾼_것은_모두_저장된다()
    {
        var settings = new AppSettings();
        int tried = 0;
        foreach (var page in SettingsCatalog.Build(settings))
        {
            foreach (var item in page.Sections.SelectMany(s => s.Items))
            {
                string before = System.Text.Json.JsonSerializer.Serialize(settings);
                switch (item)
                {
                    case ToggleSetting toggle: toggle.Value = !toggle.Value; break;
                    case SliderSetting slider:
                        Assert.IsTrue(slider.Value >= slider.Min && slider.Value <= slider.Max, $"{item.Label}: 기본값이 범위 밖");
                        slider.Value = slider.Value == slider.Max ? slider.Min : slider.Max;
                        break;
                    case ChoiceSetting choice:
                        Assert.IsTrue(choice.Choices.Any(c => c.Id == choice.Value), $"{item.Label}: 기본값이 선택지에 없음");
                        CollectionAssert.AllItemsAreUnique(choice.Choices.Select(c => c.Id).ToList(), item.Label);
                        choice.SelectedIndex = (choice.SelectedIndex + 1) % choice.Choices.Length;
                        break;
                    case ShortcutSetting shortcut: shortcut.Assign(new((Windows.System.VirtualKey)(0x70 + tried % 20), Windows.System.VirtualKeyModifiers.Shift)); break;
                    case DeviceSetting device: device.Value = new OutputDevice("{시험}", "시험 장치"); break;
                    case LinkSetting or StartupSetting or InfoSetting or VersionSetting or BackupSetting: continue;     // 설정 파일에 적지 않는다
                    default: Assert.Fail($"{item.GetType().Name}: 이 종류의 설정을 시험하는 방법을 여기에 더하세요."); break;
                }
                tried++;
                string after = System.Text.Json.JsonSerializer.Serialize(settings);
                Assert.AreNotEqual(before, after, $"{page.Title} > {item.Label}: 바꿔도 저장할 내용이 그대로임");
                Assert.AreEqual(after, System.Text.Json.JsonSerializer.Serialize(AppSettings.FromJson(after)), $"{page.Title} > {item.Label}: 다시 읽으면 달라짐");
            }
            page.Close();
        }
        Assert.IsTrue(tried > 30, $"설정 창에서 찾은 항목이 {tried}개뿐");
    }

    // ------------------------------------------------------------ 설치 스크립트와 함께 쓰는 값

    private static string Defined(string name) => Regex.Match(s_setup, $@"^\s*#define {name} ""([^""]+)""", RegexOptions.Multiline).Groups[1].Value;

    [TestMethod, Feature("설치-2")]
    public void 설치_스크립트의_이름과_확장자가_코드와_같다()
    {
        Assert.AreEqual(FileLinks.AppId, Defined("Id"));
        Assert.AreEqual(typeof(ExplorerMenu).GetField("ClassId", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue(), Defined("MenuClass"));
        Assert.AreEqual(string.Concat(Library.Track.Formats.Select(f => f[1..] + ";").Order()), string.Concat(Defined("Exts").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(f => f + ";").Order()));
        // 켜져 있으면 닫으려고 찾는 이름. 배포본(Release)의 값이라 소스에서 읽는다
        Assert.IsTrue(Regex.IsMatch(Repository.Text(@"src\MusicPlayer\SingleInstance.cs"), $@"const string Id = ""{Defined("Id")}"";"));
    }

    [TestMethod, Feature("설치-3")]
    public void 제거할_때_코드가_만드는_데이터_파일을_모두_지운다()
    {
        string names = Regex.Match(s_setup, @"Names\.CommaText := (.+?);", RegexOptions.Singleline).Groups[1].Value;
        var deleted = Regex.Matches(names, @"[\w.]+\.json[\w.]*").Select(m => m.Value).ToHashSet();
        var data = Directory.GetFiles(Path.Combine(Repository.Root, "src", "MusicPlayer"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"""(\w+\.json)""")).Select(m => m.Groups[1].Value).ToHashSet();
        CollectionAssert.IsSubsetOf(new[] { "settings.json", "playlists.json", "songs.json" }, data.ToList());
        foreach (string file in data)
        {
            Assert.IsTrue(deleted.Contains(file), $"제거해도 남는 파일: {file}");
            Assert.IsTrue(deleted.Contains(file + ".tmp"), $"제거해도 남는 파일: {file}.tmp");
        }
        foreach (string file in new[] { "settings.json.bak", "settings.json.bad", "playlists.json.bad" }) Assert.IsTrue(deleted.Contains(file), $"제거해도 남는 파일: {file}");
    }
}
