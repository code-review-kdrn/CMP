using Windows.System;

namespace MusicPlayer;

/// <summary>
/// GitHub에 새 버전이 나왔는지 알아본다. 내려받거나 설치하지는 않는다. UI 스레드에서만 쓴다.
/// 인터넷이 없거나 막힌 PC에서도 쓰는 프로그램이므로, 알아내지 못하면 아무 표시 없이 넘어간다.
/// </summary>
public static class Updates
{
    private const string LatestPage = "https://github.com/code-review-kdrn/CMP/releases/latest";
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);      // 켜지면서 하는 일들을 먼저 끝내게 기다린다
    private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(15);

    public static Version Current { get; } = typeof(Updates).Assembly.GetName().Version!;

    /// <summary>지금보다 새로운 버전("1.0.52"). 없거나 아직 모르면 null.</summary>
    public static string? Newer { get; private set; }

    /// <summary>새 버전이 있는 것을 알게 됨.</summary>
    public static event Action? Found;

    public static async Task CheckAsync()
    {
        if (TestProfile.IsOn) return;       // 시험할 때마다 GitHub에 접속하지 않는다
        await Task.Delay(Settle);
        await CheckAsync(new HttpClientHandler { AllowAutoRedirect = false });
    }

    /// <param name="web">GitHub에 묻는 통로. 테스트가 바꿔 끼운다.</param>
    internal static async Task CheckAsync(HttpMessageHandler web)
    {
        if (await Task.Run(() => FindLatestAsync(web)) is not { } latest || latest <= Current) return;
        Newer = latest.ToString();
        Found?.Invoke();
    }

    /// <summary>최신 릴리스 페이지를 브라우저로 연다.</summary>
    public static void OpenPage() => _ = Launcher.LaunchUriAsync(new(LatestPage));

    // 최신 릴리스 주소가 '…/releases/tag/v1.0.52'로 넘겨주는 것만 읽는다. GitHub API는 같은 인터넷을 쓰는 PC들을 합쳐 횟수를 제한해서 쓰지 않는다
    private static async Task<Version?> FindLatestAsync(HttpMessageHandler web)
    {
        try
        {
            using var client = new HttpClient(web) { Timeout = GiveUp };
            // GitHub은 저장해 둔 옛 답을 먼저 줄 때가 있어, 새 버전이 나온 뒤 첫 실행에서 놓친다. 주소를 매번 다르게 해서 새로 답하게 한다
            using var request = new HttpRequestMessage(HttpMethod.Head, $"{LatestPage}?t={DateTime.UtcNow.Ticks}");
            using var response = await client.SendAsync(request);
            string tag = response.Headers.Location?.OriginalString.Split('/')[^1] ?? "";
            return Version.TryParse(tag.TrimStart('v'), out var version) ? version : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return null; }
    }
}
