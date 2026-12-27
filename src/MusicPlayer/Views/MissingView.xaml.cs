using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MusicPlayer.Library;
using MusicPlayer.Localization;

namespace MusicPlayer.Views;

/// <summary>파일이 없어진 곡을 재생목록에서 지울지 묻는다. 답할 때까지 떠 있지만 재생과 조작은 막지 않는다.</summary>
public sealed partial class MissingView : UserControl
{
    private MusicLibrary _library = null!;
    private PlaylistView _list = null!;
    private List<Track> _missing = [];

    public MissingView() => InitializeComponent();

    public void Attach(MusicLibrary library, PlaylistView list)
    {
        _library = library;
        _list = list;
        library.MissingFound += Show;
        Languages.Changed += () => { Bindings.Update(); Show(_missing); };
    }

    private void Show(List<Track> missing)
    {
        _missing = missing;
        if (missing.Count == 0) { Box.Hide(); return; }
        Question.Text = Strings.MissingQuestion(missing.Count);
        Songs.Text = Strings.AndMore(missing[0].Title, missing.Count - 1);
        Box.Show();
    }

    private void Keep_Click(object sender, RoutedEventArgs e)
    {
        _library.KeepMissing(_missing);
        Show([]);
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        var missing = _missing;
        Show([]);
        _list.TakeOut(await MusicLibrary.StillMissingAsync(missing));
    }
}
