using System.Text;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace MusicPlayer.Localization;

/// <summary>한국어 단어가 줄 끝에서 둘로 나뉘지 않게 한다. WinUI는 한글을 글자마다 끊을 수 있다고 보고, WrapWholeWords로도 막을 수 없다.</summary>
public static class Words
{
    private const char Joiner = '\u2060';       // 폭이 없고, 이 자리에서 줄을 바꾸지 못하게 한다

    /// <summary>띄어 쓴 곳에서만 줄이 바뀌게 글을 보여준다. 한 줄보다 긴 단어는 그대로 나뉜다.</summary>
    public static void ShowWords(this TextBlock block, string text)
    {
        AutomationProperties.SetName(block, text);      // 화면 읽기 프로그램에는 끼워 넣은 글자가 없는 글을 준다
        block.Text = Keep(text);
    }

    private static string Keep(string text)
    {
        var kept = new StringBuilder(text.Length * 2);
        for (int i = 0; i < text.Length; i++)
        {
            if (i > 0 && (IsHangul(text[i - 1]) || IsHangul(text[i])) && !char.IsWhiteSpace(text[i - 1]) && !char.IsWhiteSpace(text[i])) kept.Append(Joiner);
            kept.Append(text[i]);
        }
        return kept.ToString();
    }

    private static bool IsHangul(char c) => c is >= '가' and <= '힣';
}
