using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Tests;

[assembly: DoNotParallelize]        // 창을 한 번에 하나씩 켠다

namespace MusicPlayer.WindowTests;

[TestClass]
public static class Setup
{
    [AssemblyInitialize] public static void Start(TestContext _) => DeleteLeftovers();
    [AssemblyCleanup] public static void End() => TempFolder.DeleteAll();

    // 도중에 죽은 실행이 남긴 설정 폴더. 이름에 적힌 프로세스가 없을 때만 지운다
    private static void DeleteLeftovers()
    {
        var running = Process.GetProcesses().Select(p => p.Id).ToHashSet();
        string parent = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach (string folder in Directory.GetDirectories(parent, "CMP-window*"))
            if (Regex.Match(folder, @"CMP-window(\d+)n\d+$") is { Success: true } match && !running.Contains(int.Parse(match.Groups[1].Value))) Directory.Delete(folder, true);
    }
}

/// <summary>창 시험을 모은 클래스에 붙인다. 시험하는 동안 사람의 입력이 시험 창에 닿았을 수 있으면, 실패는 믿을 수 없으므로 그 시험을 다시 한다.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class WindowTestClassAttribute : TestClassAttribute
{
    private const int Tries = 3;

    public override TestMethodAttribute GetTestMethodAttribute(TestMethodAttribute? method) => new Again(method!);

    private sealed class Again(TestMethodAttribute method) : TestMethodAttribute
    {
        public override TestResult[] Execute(ITestMethod test)
        {
            for (int i = 1; ; i++)
            {
                var results = method.Execute(test);
                if (i == Tries || !Focus.Touched || !results.Any(r => r.Outcome == UnitTestOutcome.Failed)) return results;
            }
        }
    }
}

/// <summary>한 테스트가 켠 플레이어와 곡을 정리한다. 실패하면 그때 화면에 있던 것을 결과에 적는다.</summary>
public abstract class WindowTest
{
    private readonly List<App> _apps = [];
    internal TempFolder Folder { get; } = new();
    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Begin() => Focus.Touched = false;

    internal App Start(object? settings = null, params string[] args)
    {
        var app = App.Start(settings, args);
        _apps.Add(app);
        return app;
    }

    [TestCleanup]
    public void CleanUp()
    {
        if (TestContext.CurrentTestOutcome == UnitTestOutcome.Failed && Focus.Touched)
            TestContext.WriteLine("시험 창이 앞에 있는 사이에 누군가 키보드나 마우스를 썼습니다. 그 입력이 시험 창으로 갔을 수 있습니다.");
        foreach (var app in _apps)
        {
            if (TestContext.CurrentTestOutcome != UnitTestOutcome.Passed && !app.Process.HasExited)
                try { TestContext.WriteLine(app.Dump()); }
                catch (Exception) { }       // 화면을 적지 못해도 진짜 실패를 가리지 않는다
            app.Dispose();
        }
    }
}
