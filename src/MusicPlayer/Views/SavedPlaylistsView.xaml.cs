using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using Windows.System;

namespace MusicPlayer.Views;

/// <summary>저장된 재생목록 한 줄.</summary>
/// <param name="IsNow">지금 재생목록과 곡과 순서가 같은지.</param>
/// <param name="CanReplace">지금 재생목록으로 바꿔 저장할 것이 있는지.</param>
public sealed record SavedRow(SavedPlaylist Saved, bool IsNow, bool CanReplace)
{
    public string Count => Strings.SongCount(Saved.Files.Count);
}

/// <summary>저장된 재생목록 버튼을 누르면 뜨는 창의 내용. 지금 재생목록을 새 이름으로 저장하고, 저장된 재생목록을 불러오거나 바꾸거나 지운다.</summary>
public sealed partial class SavedPlaylistsView : UserControl
{
    private Player _player = null!;
    private List<SavedPlaylist> _saved = [];
    private List<string> _now = [];         // 지금 재생목록의 파일
    private Action? _answer;                // 물어본 일. 그러겠다고 하면 한다

    public SavedPlaylistsView()
    {
        InitializeComponent();
        Languages.Changed += Bindings.Update;
    }

    /// <summary>이 저장된 재생목록으로 지금 재생목록을 바꾸라고 했다.</summary>
    public event Action<SavedPlaylist>? LoadRequested;
    /// <summary>잠깐 띄워 알릴 말.</summary>
    public event Action<string>? Noticed;
    /// <summary>할 일을 마쳐 창을 닫아도 된다.</summary>
    public event Action? Finished;

    public void Attach(Player player) => _player = player;

    /// <summary>띄우기 전에 저장된 것을 새로 읽는다. 읽을 수 없으면 알리고 false.</summary>
    public bool Open()
    {
        try { _saved = SavedPlaylists.Load(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Noticed?.Invoke(Strings.CannotOpenPlaylists(Reasons.Of(e)));
            return false;
        }
        NameBox.Text = "";
        ShowList();
        return true;
    }

    private void ShowList()
    {
        _now = [.. _player.Tracks.Select(t => t.FilePath)];
        List<SavedRow> rows = [.. _saved.OrderBy(p => p.Name, NaturalOrder.Instance)
            .Select(p => new SavedRow(p, _now.SequenceEqual(p.Files, StringComparer.OrdinalIgnoreCase), _now.Count > 0))];
        Rows.ItemsSource = rows;
        RowScroll.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NothingHint.Visibility = rows.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        SaveHint.Text = _now.Count > 0 ? Strings.SavesNow(_now.Count) : Strings.NothingToSave;
        ShowCanSave();
        ShowPage(false);
    }

    private void ShowPage(bool asking)
    {
        AskPage.Visibility = asking ? Visibility.Visible : Visibility.Collapsed;
        ListPage.Visibility = asking ? Visibility.Collapsed : Visibility.Visible;
    }

    // ------------------------------------------------------------ 저장

    private string NewName => NameBox.Text.Trim();

    private void ShowCanSave() => SaveButton.IsEnabled = _now.Count > 0 && NewName.Length > 0;

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e) => ShowCanSave();

    private void NameBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || !SaveButton.IsEnabled) return;
        e.Handled = true;
        SaveNew();
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveNew();

    private void SaveNew()
    {
        if (_saved.Find(p => string.Equals(p.Name, NewName, StringComparison.CurrentCultureIgnoreCase)) is { } same) AskReplace(same);
        else Store([.. _saved, new(NewName, _now)], Strings.PlaylistSaved(NewName));
    }

    private void Replace_Click(object sender, RoutedEventArgs e) => AskReplace(At(sender).Saved);

    private void AskReplace(SavedPlaylist old) => Ask(Strings.ReplaceQuestion(old.Name), Strings.ReplaceDetail(old.Files.Count, _now.Count), Strings.Replace,
        () => Store([.. _saved.Select(p => p == old ? old with { Files = _now } : p)], Strings.PlaylistSaved(old.Name)));

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var old = At(sender).Saved;
        Ask(Strings.DeleteQuestion(old.Name), Strings.FilesStay, Strings.Delete, () => Store([.. _saved.Where(p => p != old)], Strings.PlaylistDeleted(old.Name)));
    }

    private void Store(List<SavedPlaylist> playlists, string done)
    {
        Noticed?.Invoke(SavedPlaylists.Save(playlists) ? done : Strings.CannotSavePlaylist);
        Finished?.Invoke();
    }

    // ------------------------------------------------------------ 불러오기

    // 지금 재생목록이 저장되어 있지 않으면, 불러오면서 사라진다고 먼저 알린다
    private void Load_Click(object sender, RoutedEventArgs e)
    {
        var row = At(sender);
        if (row.IsNow || _now.Count == 0 || ((List<SavedRow>)Rows.ItemsSource).Exists(r => r.IsNow)) Load();
        else Ask(Strings.LoadQuestion(row.Saved.Name), Strings.LoadDetail, Strings.Load, Load);

        void Load()
        {
            Finished?.Invoke();
            if (!row.IsNow) LoadRequested?.Invoke(row.Saved);
        }
    }

    private static SavedRow At(object sender) => (SavedRow)((FrameworkElement)sender).DataContext;

    // ------------------------------------------------------------ 질문

    private void Ask(string question, string detail, string answer, Action run)
    {
        (Question.Text, Detail.Text, AnswerButton.Content, _answer) = (question, detail, answer, run);
        ShowPage(true);
        CancelButton.Focus(FocusState.Programmatic);        // 무심코 누른 스페이스나 Enter로 바뀌거나 지워지지 않게
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => ShowPage(false);
    private void Answer_Click(object sender, RoutedEventArgs e) => _answer?.Invoke();
}
