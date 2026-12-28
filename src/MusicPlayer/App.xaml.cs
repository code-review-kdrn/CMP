using Microsoft.UI.Xaml;
using MusicPlayer.Appearance;
using MusicPlayer.Library;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using MusicPlayer.Settings;
using MusicPlayer.Windowing;

namespace MusicPlayer;

public partial class App : Application
{
    private Window? _window;

    public App() => InitializeComponent();

    // 앱 전체가 함께 쓰는 것들을 여기서 만들어 창에 넘긴다
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        QuietContext.Install();
        var settings = Program.Settings.GetAwaiter().GetResult();
        Languages.Use(settings.Language);
        settings.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppSettings.Language)) Languages.Use(settings.Language); };
        ExplorerMenu.ShowLanguage();       // 다시 설치했거나 윈도우 언어가 바뀌었을 수 있다
        Languages.Changed += ExplorerMenu.ShowLanguage;
        var player = new Player();
        var theme = new Theme(settings, player);
        var library = new MusicLibrary(player, settings, Program.Songs.GetAwaiter().GetResult());
        _window = new MainWindow(settings, player, theme, library);
        _window.Activate();
    }
}
