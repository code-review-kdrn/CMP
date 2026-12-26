using System.Globalization;
using System.Runtime.InteropServices;

namespace MusicPlayer.Localization;

/// <param name="Id">설정 파일에 저장되므로 바꾸거나 다시 쓰지 않는다.</param>
/// <param name="Tag">윈도우가 쓰는 언어 이름. 앞의 두 글자로 운영체제 언어와 견준다.</param>
/// <param name="Name">그 언어로 적은 이름. 어떤 언어로 보고 있어도 알아볼 수 있게 옮기지 않는다.</param>
public sealed record Language(int Id, string Tag, string Name);

/// <summary>화면에 쓸 언어를 정한다. 글자는 <see cref="Strings"/>에 있다.</summary>
public static class Languages
{
    /// <summary>운영체제 언어를 따르는 선택의 Id.</summary>
    public const int System = 0;

    public static readonly Language Korean = new(1, "ko-KR", "한국어");
    public static readonly Language English = new(2, "en-US", "English");
    public static readonly Language Japanese = new(3, "ja-JP", "日本語");

    public static readonly Language[] All = [Korean, English, Japanese];

    // 번역이 없는 언어의 윈도우에서는 영어로 나온다
    private static readonly Language s_system = All.FirstOrDefault(l => CultureInfo.CurrentUICulture.Name.StartsWith(l.Tag[..2], StringComparison.OrdinalIgnoreCase)) ?? English;

    public static Language Current { get; private set; } = s_system;

    /// <summary>언어가 바뀌었다. 이미 나와 있는 글자를 다시 써야 한다.</summary>
    public static event Action? Changed;

    /// <param name="id"><see cref="All"/>에 없는 Id면 운영체제 언어.</param>
    public static void Use(int id)
    {
        var language = All.FirstOrDefault(l => l.Id == id) ?? s_system;
        // 글자 칸의 잘라내기·붙여넣기 메뉴처럼 WinUI가 직접 쓰는 글자도 같은 언어로 나오게 한다
        SetProcessPreferredUILanguages(8, language.Tag + "\0\0", 0);        // 8: 언어를 이름으로 적는다
        if (language == Current) return;
        Current = language;
        Changed?.Invoke();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool SetProcessPreferredUILanguages(uint flags, string languages, nint count);
}
