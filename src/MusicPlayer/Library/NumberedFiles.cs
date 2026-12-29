using System.Text.RegularExpressions;

namespace MusicPlayer.Library;

/// <summary>
/// 같은 폴더에서 파일 이름의 번호가 이어지는 곡을 찾는다. 하위 폴더는 보지 않는다.
/// 번호 앞의 글자는 같아야 하고, 뒤는 같거나(1화, 2화) 번호가 따로 떨어져 있어야 한다(01 - 봄, 02 - 여름).
/// 번호가 비거나 같은 번호가 여럿이면 거기서 멈춘다. 관계없는 곡을 넣는 것보다 덜 넣는 편이 낫다.
/// </summary>
public static partial class NumberedFiles
{
    private const int MaxDigits = 18;       // long에 들어가는 자릿수
    private static readonly EnumerationOptions ThisFolder = new() { IgnoreInaccessible = true };

    /// <summary>이 파일의 앞 번호와 뒤 번호로 이어지는 음악 파일들. 번호 순서대로이며 이 파일은 들어 있지 않다. 없으면 비어 있다.</summary>
    public static (string[] Before, string[] After) Around(string file)
    {
        try
        {
            if (Path.GetDirectoryName(file) is not { } folder) return ([], []);
            string[] names = [.. Directory.EnumerateFiles(folder, "*", ThisFolder).Where(Track.IsMusic).Select(f => Path.GetFileName(f)!)];
            var (before, after) = Around(Path.GetFileName(file), names);
            return ([.. before.Select(Full)], [.. after.Select(Full)]);

            string Full(string name) => Path.Combine(folder, name);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ([], []); }
    }

    /// <summary>이름만으로 찾는다.</summary>
    /// <param name="names">폴더에 있는 음악 파일의 이름</param>
    public static (List<string> Before, List<string> After) Around(string name, IReadOnlyCollection<string> names)
    {
        (List<string> Before, List<string> After) best = ([], []);
        // 이름에 숫자가 여럿이면(1-03, 2024-01-03) 이어지는 곡이 있는 가장 뒤쪽 숫자가 곡 번호다.
        // 앞쪽부터 보면 '1주차 - 01' 다음에 '1주차 - 02'가 아니라 '2주차 - 01'을 찾는다
        foreach (Match digits in Digits().Matches(Path.GetFileNameWithoutExtension(name)).Reverse())
        {
            if (best.Before.Count + best.After.Count > 0) break;
            if (digits.Length > MaxDigits) continue;
            var mine = Split(name, digits.Index)!;
            var others = names.Where(n => string.Compare(n, 0, name, 0, digits.Index, StringComparison.OrdinalIgnoreCase) == 0)
                .Select(n => Split(n, digits.Index)).OfType<Numbered>().ToList();
            Try(mine, others.Where(o => o.Rest.Equals(mine.Rest, StringComparison.OrdinalIgnoreCase)), false);
            if (IsApart(mine.Rest)) Try(mine, others.Where(o => IsApart(o.Rest)), true);
        }
        return best;

        void Try(Numbered mine, IEnumerable<Numbered> others, bool titled)
        {
            var places = others.GroupBy(o => o.Number).ToDictionary(g => g.Key, g => Only(g, mine.Extension));
            if (places.GetValueOrDefault(mine.Number)?.Name.Equals(mine.Name, StringComparison.OrdinalIgnoreCase) != true) return;     // 같은 번호가 또 있으면 곡 번호가 아니다
            List<Numbered> before = [], after = [];
            for (long i = mine.Number - 1; places.GetValueOrDefault(i) is { } found; i--) before.Insert(0, found);
            for (long i = mine.Number + 1; places.GetValueOrDefault(i) is { } found; i++) after.Add(found);
            if (before.Count + after.Count == 0 || before.Count + after.Count <= best.Before.Count + best.After.Count) return;
            // '7 rings', '8 Letters'처럼 숫자로 시작하는 제목과 가린다. 곡 번호라면 1번부터 있거나 01처럼 자리를 맞춰 적는다
            if (titled && StartsTitle(mine.Rest) && (before.FirstOrDefault() ?? mine).Number > 1 && !places.Values.Any(p => p is { Padded: true })) return;
            best = ([.. before.Select(f => f.Name)], [.. after.Select(f => f.Name)]);
        }
    }

    /// <param name="Rest">번호 뒤에서 확장자 앞까지.</param>
    /// <param name="Padded">01처럼 앞을 0으로 채웠는지.</param>
    private sealed record Numbered(string Name, long Number, string Rest, string Extension, bool Padded);

    // at 자리에 번호가 없으면 null
    private static Numbered? Split(string name, int at)
    {
        string stem = Path.GetFileNameWithoutExtension(name);
        int end = at;
        while (end < stem.Length && char.IsAsciiDigit(stem[end])) end++;
        if (end <= at || end - at > MaxDigits) return null;
        return new(name, long.Parse(stem.AsSpan(at, end - at)), stem[end..], Path.GetExtension(name), end - at > 1 && stem[at] == '0');
    }

    // 같은 곡을 다른 형식으로도 둔 폴더에서는 고른 파일과 같은 형식을 쓴다. 하나로 정할 수 없으면 null
    private static Numbered? Only(IEnumerable<Numbered> files, string extension)
    {
        var same = files.Where(f => f.Extension.Equals(extension, StringComparison.OrdinalIgnoreCase)).ToList();
        if (same.Count == 0) same = [.. files];
        return same.Count == 1 ? same[0] : null;
    }

    // 번호가 제목에 붙은 글자(2NE1, 10cm)가 아니라 따로 떨어져 있는지
    private static bool IsApart(string rest) => rest.Length == 0 || !char.IsLetterOrDigit(rest[0]);

    // 점이나 줄표 없이 띄어쓰기만 하고 제목이 이어지는지
    private static bool StartsTitle(string rest) => rest.Length > 0 && char.IsWhiteSpace(rest[0]) && rest.TrimStart() is [var first, ..] && char.IsLetterOrDigit(first);

    [GeneratedRegex("[0-9]+")] private static partial Regex Digits();
}
