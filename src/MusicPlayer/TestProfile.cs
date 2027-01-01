namespace MusicPlayer;

/// <summary>
/// 환경 변수 CMP_PROFILE에 이름을 주고 켜면 설정 폴더와 '하나만 켜기'의 이름을 따로 쓴다.
/// 레지스트리의 자동 실행과 우클릭 메뉴도 바꾸지 않는다.
/// 배포할 실행 파일을 그대로 시험하면서 쓰고 있는 플레이어와 그 설정은 건드리지 않으려는 것이다. 보통 때는 아무것도 달라지지 않는다.
/// </summary>
internal static class TestProfile
{
    public const string Variable = "CMP_PROFILE";

    /// <summary>시험용 이름. 시험이 아니면 비어 있다.</summary>
    public static string Name { get; } = Environment.GetEnvironmentVariable(Variable) ?? "";
    public static bool IsOn => Name != "";

    /// <summary>폴더와 프로그램 이름 뒤에 붙인다. 폴더 이름으로 쓸 수 없는 글자는 뺀다. 다 빠져도 진짜 이름과는 다르다.</summary>
    public static string Suffix { get; } = IsOn ? "-" + string.Concat(Name.Where(char.IsAsciiLetterOrDigit)) : "";
}
