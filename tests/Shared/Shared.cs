using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MusicPlayer.Tests;

/// <summary>기능 표(docs/test-plan.md)의 번호. 하나만 돌리려면 --filter "TestCategory=저장-1".</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class FeatureAttribute(params string[] ids) : TestCategoryBaseAttribute
{
    public override IList<string> TestCategories => ids;
}

/// <summary>한 테스트가 쓰는 빈 폴더.</summary>
internal sealed class TempFolder
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), $"cmp-test-{Environment.ProcessId}");
    private static int s_count;

    public string FullPath { get; } = Path.Combine(Root, $"{++s_count}");

    public TempFolder() => Directory.CreateDirectory(FullPath);

    public string this[string name] => Path.Combine(FullPath, name);

    public static void DeleteAll()
    {
        // 재생하던 파일을 뒤에서 놓는 중일 수 있다
        for (int i = 0; i < 20 && Directory.Exists(Root); i++)
            try { Directory.Delete(Root, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
    }
}

/// <summary>저장소 안의 파일.</summary>
internal static class Repository
{
    public static string Root { get; } = Find();
    public static string Audio(string name) => Path.Combine(Root, "tests", "audio", name);
    public static string Text(string path) => File.ReadAllText(Path.Combine(Root, path));

    private static string Find()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
            if (File.Exists(Path.Combine(at.FullName, "docs", "test-plan.md"))) return at.FullName;
        throw new DirectoryNotFoundException("docs/test-plan.md가 있는 폴더를 찾지 못했습니다.");
    }
}
