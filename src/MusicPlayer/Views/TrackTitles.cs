using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Controls;

namespace MusicPlayer.Views;

/// <summary>곡 이름과 가수. 앨범아트를 끌거나 넘기면 그만큼 제자리에서 다음 곡의 이름으로 겹쳐 바뀐다.</summary>
public sealed partial class TrackTitles : UserControl
{
    // 앨범아트의 두 그림과 하나씩 짝을 이룬다
    private readonly TextBlock[][] _names = [[Line(19, "TextStrong"), Line(13, "TextSoft")], [Line(19, "TextStrong"), Line(13, "TextSoft")]];
    private readonly Grid _area = new();

    public TrackTitles()
    {
        foreach (var lines in _names)
        {
            lines[0].FontWeight = FontWeights.SemiBold;
            _area.Children.Add(new StackPanel { Children = { lines[0], lines[1] } });
        }
        Content = _area;
        foreach (var line in Lines) line.SizeChanged += (_, _) => LineResized?.Invoke();
    }

    /// <summary>글자의 폭이 바뀌었다.</summary>
    public event Action? LineResized;

    public void Attach(ArtView art)
    {
        for (int i = 0; i < _names.Length; i++) art.FadeWith(_area.Children[i], i);
        art.Stopped += () => Set(1 - art.Front, "", "");        // 사라진 이름은 화면 낭독기에도 남지 않게 지운다
    }

    /// <param name="card">짝을 이룬 그림의 번호. <see cref="ArtView.Front"/>이면 지금 곡의 자리.</param>
    public void Set(int card, string title, string artist) => (_names[card][0].Text, _names[card][1].Text) = (title, artist);

    public void Align(HorizontalAlignment side, double titleInset)
    {
        foreach (var line in Lines) line.HorizontalAlignment = side;
        foreach (var lines in _names) lines[0].Margin = new Thickness(0, 0, titleInset, 0);
    }

    /// <param name="width">글자가 이보다 길면 줄인다</param>
    /// <param name="left">0이면 원래 정렬대로, 1이면 왼쪽 끝에 붙인다</param>
    public void Place(double width, double left)
    {
        foreach (var line in Lines)
        {
            line.MaxWidth = width;
            // 가운데에 놓인 글자를 왼쪽 끝까지 민다
            double push = left == 0 ? 0 : (ActualWidth - Math.Min(line.ActualWidth, width)) / 2 * left;
            line.Translation = new((float)-push, 0, 0);
        }
    }

    private IEnumerable<TextBlock> Lines => _names.SelectMany(lines => lines);

    private static TextBlock Line(double size, string brush) => new()
    {
        FontSize = size,
        TextTrimming = TextTrimming.CharacterEllipsis,
        Foreground = (Brush)Application.Current.Resources[brush],
    };
}
