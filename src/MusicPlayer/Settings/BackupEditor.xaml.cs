using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using MusicPlayer.Localization;

namespace MusicPlayer.Settings;

/// <summary>백업을 내보내거나 가져오는 버튼. 결과와 질문은 버튼 옆에 띄운다.</summary>
public sealed partial class BackupEditor : UserControl
{
    private static bool s_busy;     // 파일 고르는 창이 뜨기 전에 또 눌러도 하나만 뜨게
    private Backup.Saved? _saved;   // 가져올지 묻고 있는 백업

    public BackupEditor() => InitializeComponent();

    public BackupSetting? Item { get; set; }

    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (s_busy) return;
        s_busy = true;
        try { await (Item!.Imports ? AskAsync() : ExportAsync()); }
        catch (Exception ex) when (IsExpected(ex)) { ShowFailure(ex); }
        finally { s_busy = false; }
    }

    private async Task ExportAsync()
    {
        var picker = new FileSavePicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = $"CMP {DateTime.Now:yyyy-MM-dd}",
            DefaultFileExtension = Backup.Extension,
        };
        picker.FileTypeChoices.Add(Strings.BackupFile, [Backup.Extension]);
        if (await picker.PickSaveFileAsync() is not { Path: var path }) return;
        int? left = await Backup.ExportAsync(Item!.Settings, path);
        string name = Path.GetFileName(path);
        ShowPopup(Strings.Exported, left is { } count ? $"{name}\n{Strings.DamagedPlaylistsLeftOut(count)}" : name);
    }

    private async Task AskAsync()
    {
        var picker = new FileOpenPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            FileTypeFilter = { Backup.Extension },
        };
        if (await picker.PickSingleFileAsync() is not { Path: var path }) return;
        _saved = await Backup.ReadAsync(path);
        ShowPopup(Strings.ImportQuestion, Strings.ImportReplaces, true);
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        try { Backup.Restore(_saved!); }
        catch (Exception ex) when (IsExpected(ex)) { ShowFailure(ex); }
    }

    private static bool IsExpected(Exception e) => e is IOException or UnauthorizedAccessException or ReasonException or COMException;

    private void ShowFailure(Exception e)
    {
        string reason = Reasons.Of(e);
        if (Item!.Imports) ShowPopup(Strings.CannotImport, $"{Strings.Ended(reason)}\n{Strings.NothingChanged}");
        else ShowPopup(Strings.CannotExport, reason);
    }

    private void ShowPopup(string title, string text, bool asks = false)
    {
        if (!IsLoaded) return;      // 기다리는 사이에 설정 화면이 바뀜
        TitleText.Text = title;
        DetailText.ShowWords(text);
        HintText.ShowWords(Strings.ImportPathsHint);
        Question.Visibility = asks ? Visibility.Visible : Visibility.Collapsed;
        Popup.ShowAt(RunButton);
    }
}
