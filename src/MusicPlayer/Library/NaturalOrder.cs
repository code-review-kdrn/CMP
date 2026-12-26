using System.Runtime.InteropServices;

namespace MusicPlayer.Library;

/// <summary>탐색기와 같은 파일 이름 순서 (2.mp3 다음에 10.mp3).</summary>
public sealed class NaturalOrder : IComparer<string?>
{
    public static readonly NaturalOrder Instance = new();

    public int Compare(string? a, string? b) => StrCmpLogicalW(a ?? "", b ?? "");

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] private static extern int StrCmpLogicalW(string a, string b);
}
