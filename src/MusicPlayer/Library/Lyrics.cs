using System.Text.RegularExpressions;
using TagLib;
using TagLib.Id3v2;

namespace MusicPlayer.Library;

/// <summary>음악 파일의 태그에 들어 있는 가사를 읽는다.</summary>
public static partial class Lyrics
{
    private static readonly string[] Names = ["LYRICS", "UNSYNCEDLYRICS", "SYNCEDLYRICS"];     // 프로그램마다 다르게 적는 이름

    /// <summary>화면에 보일 가사. 없거나, 태그만 있고 비어 있거나, 가사가 없다는 안내만 적혀 있으면 null.</summary>
    public static string? Read(TagLib.File file) =>
        Candidates(file).Select(t => string.IsNullOrWhiteSpace(t) ? "" : Clean(TagText.Repair(t))).FirstOrDefault(t => t.Length > 0 && !SaysNone(t));

    // 가사를 넣어 주는 프로그램은 가사가 없는 곡에 "가사가 없는 곡입니다."처럼 적어 둔다. 그 밑에 적은 사람의 별명 같은 것이 한두 줄 붙기도 한다
    private static bool SaysNone(string text)
    {
        string[] lines = [.. text.Split('\n').Select(l => NotLetter().Replace(l, "")).Where(l => l.Length > 0)];
        return lines.Length == 0 || lines.Length <= 3 && None().IsMatch(lines[0]);
    }

    private static IEnumerable<string?> Candidates(TagLib.File file)
    {
        yield return file.Tag.Lyrics;
        if (file.GetTag(TagTypes.Id3v2) is TagLib.Id3v2.Tag id3)
        {
            foreach (var frame in id3.GetFrames<UnsynchronisedLyricsFrame>()) yield return frame.Text;
            foreach (var frame in id3.GetFrames<SynchronisedLyricsFrame>()) yield return Join(frame.Text.OrderBy(t => t.Time).Select(t => t.Text));
            foreach (var frame in id3.GetFrames<UserTextInformationFrame>())
                if (Names.Contains(frame.Description, StringComparer.OrdinalIgnoreCase)) yield return string.Join('\n', frame.Text);
        }
        if (file.GetTag(TagTypes.Xiph) is TagLib.Ogg.XiphComment xiph)
            foreach (string name in Names) yield return string.Join('\n', xiph.GetField(name));
        if (file.GetTag(TagTypes.Ape) is TagLib.Ape.Tag ape)
            foreach (string name in Names) yield return ape.GetItem(name)?.ToString();
    }

    // 시간마다 적힌 조각이 글자 단위면 줄바꿈까지 조각 안에 들어 있고, 줄 단위면 줄바꿈이 없다
    private static string Join(IEnumerable<string?> parts)
    {
        string[] all = [.. parts.Select(p => p ?? "")];
        return string.Join(all.Any(p => p.Contains('\n')) ? "" : "\n", all);
    }

    // 줄바꿈을 맞추고, 노래방 가사(LRC)면 시간 표시를 걷어내 부르는 순서대로 늘어놓는다
    private static string Clean(string text)
    {
        string[] lines = text.Replace("\0", "").ReplaceLineEndings("\n").TrimEnd().Split('\n');
        if (lines.Any(l => Stamps().IsMatch(l)))
        {
            var timed = new List<(double Time, string Text)>();
            double last = 0;
            foreach (string line in lines)
            {
                if (Header().IsMatch(line)) continue;
                var stamps = Stamps().Match(line);
                string words = WordStamp().Replace(line[stamps.Length..], "").Trim();
                if (!stamps.Success) { timed.Add((last, words)); continue; }       // 시간이 없는 줄은 앞줄에 딸린 것이다
                foreach (Match s in Stamp().Matches(stamps.Value))                 // 되풀이되는 줄은 시간을 여러 개 적는다
                {
                    last = int.Parse(s.Groups[1].Value) * 60 + double.Parse(s.Groups[2].Value.Replace(':', '.'), System.Globalization.CultureInfo.InvariantCulture);
                    timed.Add((last, words));
                }
            }
            lines = [.. timed.OrderBy(t => t.Time).Select(t => t.Text)];
        }
        return string.Join('\n', lines.Select(l => l.TrimEnd())).Trim('\n');
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]")] private static partial Regex NotLetter();
    [GeneratedRegex("^(?:(?:이|본)?(?:곡|노래|음악)은)?(?:"
        + "(?:등록된|제공되는)?가사(?:정보)?[가는]?(?:없음|없습니다|없어요|없는(?:곡|노래|음악|연주곡)(?:입니다|이에요|임)?)|(?:연주곡|경음악)(?:입니다|이에요|임)?"
        + "|(?:thissonghas|thereare)?nolyrics(?:available|found)?|(?:thisisan)?instrumental(?:song|track|music)?"
        + "|歌詞(?:なし|[はが]?ありません|[はが]?ない曲です|のない曲です)|インスト(?:ゥルメンタル|ルメンタル)?(?:曲)?(?:です)?)$", RegexOptions.IgnoreCase)] private static partial Regex None();

    private const string Time = @"(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)";

    [GeneratedRegex(@"^\s*(?:\[" + Time + @"\]\s*)+")] private static partial Regex Stamps();
    [GeneratedRegex(@"\[" + Time + @"\]")] private static partial Regex Stamp();
    [GeneratedRegex("<" + Time + ">")] private static partial Regex WordStamp();
    [GeneratedRegex(@"^\s*\[(?:ar|ti|al|au|by|re|ve|la|id|tool|offset|length|#):.*\]\s*$", RegexOptions.IgnoreCase)] private static partial Regex Header();
}
