using System.Text;

namespace MusicPlayer.Library;

/// <summary>태그에서 읽은 글자를 다듬는다.</summary>
public static class TagText
{
    private static readonly Encoding Korean = CodePagesEncodingProvider.Instance.GetEncoding(949, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;

    /// <summary>깨진 한글을 되돌린다. 옛 프로그램은 한글을 CP949로 적고 서유럽 글자라고 표시해 두어서 그대로 읽으면 깨진다.</summary>
    public static string Repair(string text)
    {
        int high = text.Count(c => c >= 0x80);
        if (high == 0 || text.Any(c => c > 0xFF)) return text;
        try
        {
            string korean = Korean.GetString(Encoding.Latin1.GetBytes(text));
            // 한글은 한 글자가 두 바이트다. 따옴표 하나를 한글로 잘못 바꾸는 일은 바이트 수로 가려낸다
            if (high < korean.Count(c => c >= 0x80) * 1.5) return text;
            // créée처럼 잇달아 나온 서유럽 글자는 한자로 읽힌다. 영문자가 섞여 있고 한글이나 가나가 없으면 그런 것으로 본다
            return korean.Any(IsHanja) && text.Any(char.IsAsciiLetter) && !korean.Any(c => IsHangul(c) || IsKana(c)) ? text : korean;
        }
        catch (DecoderFallbackException) { return text; }
    }

    private static bool IsHangul(char c) => c is >= '가' and <= '힣';
    private static bool IsKana(char c) => c is >= '\u3041' and <= '\u30FF';
    private static bool IsHanja(char c) => c is >= '\u4E00' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF';
}
