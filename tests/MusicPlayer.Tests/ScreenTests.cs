using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Appearance;
using MusicPlayer.Localization;
using MusicPlayer.Playback;

namespace MusicPlayer.Tests;

[TestClass]
public class LanguageTests
{
    [TestCleanup] public void Back() => Languages.Use(Languages.Korean.Id);

    // 화면에 나오는 모든 글자. 값을 받는 것은 하나일 때와 여럿일 때를 모두 본다
    private static List<(string Name, string Text)> AllTexts()
    {
        var texts = new List<(string, string)>();
        foreach (var property in typeof(Strings).GetProperties(BindingFlags.Public | BindingFlags.Static))
            texts.Add((property.Name, (string)property.GetValue(null)!));
        foreach (var method in typeof(Strings).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => !m.IsSpecialName))
            foreach (int count in new[] { 0, 1, 2 })
            {
                object[] values = [.. method.GetParameters().Select(p =>
                    p.ParameterType == typeof(int) ? (object)count : p.ParameterType == typeof(uint) ? (uint)count : p.ParameterType == typeof(string) ? "Xx" : throw new AssertFailedException($"{method.Name}: {p.ParameterType.Name}을(를) 넣는 방법을 여기에 더하세요."))];
                string text = (string)method.Invoke(null, values)!;
                if (values.Contains("Xx")) StringAssert.Contains(text, "Xx", method.Name);
                texts.Add(($"{method.Name}({string.Join(", ", values)})", text));
            }
        return texts;
    }

    private static readonly Regex s_hangul = new("[가-힣]"), s_kana = new("[ぁ-んァ-ヶ]"), s_han = new("[一-龥]");

    [TestMethod, Feature("화면-8")]
    public void 세_언어의_문구가_비지_않고_다른_언어가_섞이지_않는다()
    {
        var wrong = new List<string>();
        foreach (var language in Languages.All)
        {
            Languages.Use(language.Id);
            var texts = AllTexts();
            Assert.IsTrue(texts.Count > 150, $"문구를 {texts.Count}개만 찾음");
            foreach (var (name, text) in texts)
            {
                bool bad = string.IsNullOrWhiteSpace(text) || text != text.Trim() || text.Contains("  ")
                    || language != Languages.Korean && s_hangul.IsMatch(text)
                    || language != Languages.Japanese && s_kana.IsMatch(text)
                    || language == Languages.English && s_han.IsMatch(text);
                if (bad) wrong.Add($"{language.Tag} {name}: '{text}'");
            }
        }
        Assert.AreEqual("", string.Join("\n", wrong));
    }

    [TestMethod, Feature("화면-8")]
    public void 언어마다_다르게_적혀_있다()
    {
        // 한국어 문구를 다른 언어 자리에 그대로 둔 것은 위에서 찾는다. 여기서는 영어를 일본어 자리에 둔 것을 찾는다
        Languages.Use(Languages.English.Id);
        var english = AllTexts();
        Languages.Use(Languages.Japanese.Id);
        var same = english.Zip(AllTexts()).Where(p => p.First.Text == p.Second.Text && p.First.Text.Count(char.IsAsciiLetter) > 6 && p.First.Text.Contains(' ')).Select(p => $"{p.First.Name}: {p.First.Text}");
        Assert.AreEqual("", string.Join("\n", same));
    }

    [TestMethod, Feature("화면-8")]
    public void 재생목록을_플레이리스트라고_부르지_않는다()
    {
        Languages.Use(Languages.Korean.Id);
        foreach (var (name, text) in AllTexts()) Assert.IsFalse(text.Contains("플레이리스트"), $"{name}: {text}");
        Languages.Use(Languages.Japanese.Id);
        foreach (var (name, text) in AllTexts()) Assert.IsFalse(text.Contains("プレイリスト"), $"{name}: {text}");
    }

    [TestMethod, Feature("화면-8")]
    public void 언어를_바꾸면_알리고_없는_언어면_윈도우를_따른다()
    {
        int told = 0;
        Action count = () => told++;
        Languages.Changed += count;
        try
        {
            Languages.Use(Languages.English.Id);
            Assert.AreEqual(("Playlist", 1), (Strings.Playlist, told));
            Languages.Use(Languages.English.Id);
            Assert.AreEqual(1, told, "그대로인데 알림");
            Languages.Use(Languages.Japanese.Id);
            Assert.AreEqual(("再生リスト", 2), (Strings.Playlist, told));
            Languages.Use(Languages.System);
            var system = Languages.Current;
            Languages.Use(999);
            Assert.AreEqual(system, Languages.Current);
        }
        finally { Languages.Changed -= count; }
    }

    [TestMethod, Feature("화면-8")]
    public void 가사_글자_크기는_순서대로_커지고_없는_값이면_보통이다()
    {
        CollectionAssert.AllItemsAreUnique(LyricsSizes.All.Select(s => s.Id).ToList());
        CollectionAssert.AreEqual(LyricsSizes.All.OrderBy(s => s.Font).ToList(), LyricsSizes.All);
        foreach (var size in LyricsSizes.All) Assert.IsTrue(size.Line > size.Font * 1.3, "줄이 겹침");
        Assert.AreEqual(LyricsSizes.Normal, LyricsSizes.Get(999).Id);
    }
}

[TestClass]
public class LightTests
{
    private const int Rate = 48000;

    private static float[] Bars(SpectrumAnalyzer analyzer, Func<double, double> sound, int count = 100)
    {
        for (int i = 0; i < analyzer.Window.Length; i++) analyzer.Window[i] = (float)sound(i / (double)Rate);
        var bars = new float[count];
        analyzer.Analyze(bars);
        return bars;
    }

    private static Func<double, double> Tone(double hz, double size = 0.4) => t => size * Math.Sin(2 * Math.PI * hz * t);
    private static int Highest(float[] bars) => Array.IndexOf(bars, bars.Max());

    [TestMethod, Feature("소리-8")]
    public void 낮은_음은_왼쪽에_높은_음은_오른쪽에_나온다()
    {
        int[] at = [.. new[] { 50.0, 200, 1000, 4000, 10000 }.Select(hz => Highest(Bars(new(Rate), Tone(hz))))];
        CollectionAssert.AreEqual(at.Order().Distinct().ToArray(), at, string.Join(" ", at));
        Assert.IsTrue(at[0] < 15 && at[^1] > 80, string.Join(" ", at));
        // 샘플레이트가 달라도 같은 음은 같은 자리
        var other = new SpectrumAnalyzer(96000);
        for (int i = 0; i < other.Window.Length; i++) other.Window[i] = (float)(0.4 * Math.Sin(2 * Math.PI * 1000 * i / 96000));
        var bars = new float[100];
        other.Analyze(bars);
        Assert.AreEqual(at[2], Highest(bars), 1);
    }

    [TestMethod, Feature("소리-8")]
    public void 음이_있는_자리만_솟고_높이는_0과_1_사이다()
    {
        // 음악처럼 아주 작은 소리를 깔아 둔다. 완전히 조용한 바탕에서는 계산 오차까지 뾰족하게 솟는다
        var random = new Random(1);
        var bars = Bars(new(Rate), t => Tone(1000, 0.9)(t) + (random.NextDouble() - 0.5) * 0.004);
        int top = Highest(bars);
        Assert.IsTrue(bars[top] > 0.6, $"가장 큰 막대가 {bars[top]}");
        for (int i = 0; i < bars.Length; i++)
        {
            Assert.IsTrue(bars[i] is >= 0 and <= 1, $"{i}: {bars[i]}");
            if (Math.Abs(i - top) > 10) Assert.IsTrue(bars[i] < 0.15, $"소리가 없는 자리 {i}가 {bars[i]}");
        }
    }

    [TestMethod, Feature("소리-8")]
    public void 소리가_없거나_아주_작으면_솟지_않는다()
    {
        Assert.AreEqual(0, Bars(new(Rate), _ => 0).Max());
        var random = new Random(1);
        Assert.IsTrue(Bars(new(Rate), _ => (random.NextDouble() - 0.5) * 0.0001).Max() < 0.1, "잡음에 막대가 솟음");
        new SpectrumAnalyzer(Rate).Analyze([]);
    }

    [TestMethod, Feature("소리-8")]
    public async Task 좌우_등은_소리가_난_쪽만_켜진다()
    {
        foreach (bool left in new[] { true, false })
        {
            var meter = new ChannelMeter();
            for (int i = 0; i < 10; i++) { Assert.AreEqual((0, 0), meter.Measure(0, 0)); await Task.Delay(20); }
            var (l, r) = left ? meter.Measure(0.1, 0) : meter.Measure(0, 0.1);
            Assert.IsTrue((left ? l : r) > 0.8, $"소리가 난 쪽이 {(left ? l : r)}");
            Assert.AreEqual(0, left ? r : l);
        }
    }

    [TestMethod, Feature("소리-8")]
    public async Task 고르게_이어지는_소리에서는_등이_어둡고_튀어_오르면_켜진다()
    {
        var meter = new ChannelMeter();
        (double Left, double Right) now = default;
        for (int i = 0; i < 20; i++) { now = meter.Measure(0.0001, 0.0001); await Task.Delay(20); }
        Assert.IsTrue(now.Left < 0.2, $"계속 켜져 있음: {now.Left}");
        Assert.AreEqual(now.Left, now.Right, 1e-9);
        Assert.IsTrue(meter.Measure(0.1, 0.1).Left > 0.8, "박자에 켜지지 않음");
    }
}

[TestClass]
public class UpdateTests
{
    private sealed class Web(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Asked.Add(request);
            return Task.FromResult(answer(request));
        }
    }

    private static readonly PropertyInfo s_newer = typeof(Updates).GetProperty(nameof(Updates.Newer))!;

    private static HttpResponseMessage To(string? location)
    {
        var response = new HttpResponseMessage(location is null ? HttpStatusCode.NotFound : HttpStatusCode.Found);
        if (location is not null) response.Headers.Location = new(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    // 물어본 뒤에 새 버전으로 알게 된 것. 알림이 왔는지도 본다
    private static async Task<string?> Check(Web web)
    {
        s_newer.SetValue(null, null);
        int told = 0;
        Action count = () => told++;
        Updates.Found += count;
        try
        {
            await Updates.CheckAsync(web);
            Assert.AreEqual(Updates.Newer is null ? 0 : 1, told, "알린 횟수");
            return Updates.Newer;
        }
        finally { Updates.Found -= count; s_newer.SetValue(null, null); }
    }

    private static Version Now => Updates.Current;

    [TestMethod, Feature("연동-7")]
    public async Task 더_새로운_버전만_알린다()
    {
        const string tags = "https://github.com/code-review-kdrn/CMP/releases/tag/";
        string next = $"{Now.Major}.{Now.Minor}.{Now.Build + 1}", bigger = $"{Now.Major}.{Now.Minor + 1}.0";
        Assert.AreEqual(next, await Check(new(_ => To($"{tags}v{next}"))));
        Assert.AreEqual(bigger, await Check(new(_ => To($"{tags}{bigger}"))), "v가 없는 태그");
        Assert.IsNull(await Check(new(_ => To($"{tags}v{Now.ToString(3)}"))), "같은 버전");
        Assert.IsNull(await Check(new(_ => To($"{tags}v0.9.99"))), "옛 버전");
    }

    [TestMethod, Feature("연동-7")]
    public async Task 알아내지_못하면_조용히_넘어간다()
    {
        Assert.IsNull(await Check(new(_ => throw new HttpRequestException("인터넷 없음"))));
        Assert.IsNull(await Check(new(_ => throw new TaskCanceledException("시간 초과"))));
        Assert.IsNull(await Check(new(_ => To(null))));
        foreach (string odd in new[] { "https://example.com/login", "https://github.com/code-review-kdrn/CMP/releases", "/", "https://github.com/x/releases/tag/vNext" })
            Assert.IsNull(await Check(new(_ => To(odd))), odd);
    }

    [TestMethod, Feature("연동-7")]
    public async Task 내용은_받지_않고_매번_다른_주소로_묻는다()
    {
        var web = new Web(_ => To(null));
        await Check(web);
        var again = new Web(_ => To(null));
        await Task.Delay(20);
        await Check(again);
        Assert.AreEqual((1, 1), (web.Asked.Count, again.Asked.Count));
        Assert.AreEqual(HttpMethod.Head, web.Asked[0].Method);
        Assert.AreNotEqual(web.Asked[0].RequestUri, again.Asked[0].RequestUri, "저장해 둔 옛 답을 받을 수 있다");
        Assert.AreEqual("https://github.com/code-review-kdrn/CMP/releases/latest", web.Asked[0].RequestUri!.GetLeftPart(UriPartial.Path));
    }

    [TestMethod, Feature("연동-7")]
    public async Task 시험용_프로필에서는_접속하지_않는다()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await Updates.CheckAsync();
        Assert.IsTrue(clock.Elapsed.TotalSeconds < 1);
    }
}
