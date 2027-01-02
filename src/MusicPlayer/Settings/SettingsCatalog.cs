using MusicPlayer.Appearance;
using MusicPlayer.Library;
using MusicPlayer.Localization;

namespace MusicPlayer.Settings;

/// <summary>설정 창에 무엇이 어떤 순서로 나오는지 정하는 곳. 항목을 늘리려면 여기에 추가하면 된다.</summary>
public static class SettingsCatalog
{
    public static SettingsPage[] Build(AppSettings s) =>
    [
        new(Strings.Appearance, "\uE790",
        [
            new(Strings.Window,
            [
                new SliderSetting(s, x => x.Transparency) { Label = Strings.Transparency, Description = Strings.TransparencyHint },
                new SliderSetting(s, x => x.Dim) { Label = Strings.Dim },
                new ToggleSetting(s, x => x.Blur) { Label = Strings.Blur },
                new ChoiceSetting(s, x => x.Tone, [.. GlassTones.All.Select(t => new Choice(t.Id, t.Name())), new(GlassTones.Art, Strings.FromArt)])
                    { Label = Strings.GlassColor },
                new SliderSetting(s, x => x.TintStrength) { Label = Strings.TintStrength },
                new SliderSetting(s, x => x.Rim) { Label = Strings.Rim },
            ]),
            new(Strings.Visualizer,
            [
                new ChoiceSetting(s, x => x.Visualizer, [.. Visualizers.All.Select(v => new Choice(v.Id, v.Name()))])
                    { Label = Strings.VisualizerKind },
                new ChoiceSetting(s, x => x.SpectrumTone, [.. SpectrumPalettes.All.Select(p => new Choice(p.Id, p.Name())), new(SpectrumPalettes.Art, Strings.FromArt)])
                    { Label = Strings.VisualizerColor },
                new ToggleSetting(s, x => x.SpectrumMaxQuality) { Label = Strings.MaxQuality, Description = Strings.MaxQualityHint },
            ]),
            new(Strings.Lyrics,
            [
                new ChoiceSetting(s, x => x.LyricsSize, [.. LyricsSizes.All.Select(z => new Choice(z.Id, z.Name()))])
                    { Label = Strings.TextSize },
            ]),
        ]),
        new(Strings.Playback, "\uE768",
        [
            new(Strings.Sound,
            [
                new ToggleSetting(s, x => x.Fade) { Label = Strings.Fade, Description = Strings.FadeHint },
            ]),
            new(Strings.Output,
            [
                new DeviceSetting(s) { Label = Strings.OutputDevice },
                new ToggleSetting(s, x => x.ExclusiveMode) { Label = Strings.ExclusiveMode, Description = Strings.ExclusiveModeHint },
            ]),
        ]),
        new(Strings.Playlist, "\uE8FD",
        [
            new(Strings.AddingSongs,
            [
                new ToggleSetting(s, x => x.OpenReplaces) { Label = Strings.OpenReplaces, Description = Strings.OpenReplacesHint },
                new ToggleSetting(s, x => x.AddNumbered) { Label = Strings.AddNumbered },
            ]),
            new(Strings.Sorting,
            [
                // 다른 설정을 되돌리려다 직접 맞춘 곡 순서까지 바뀌지 않게, 기본값으로 되돌리지 않는다
                new ChoiceSetting(s, x => x.SortBy, [new(PlaylistOrder.ByArtist, Strings.ArtistName), new(PlaylistOrder.ByTitle, Strings.SongTitle), new(PlaylistOrder.ByAlbum, Strings.AlbumName), new(PlaylistOrder.ByFileName, Strings.FileName)])
                    { Label = Strings.SortBy, KeepOnReset = true },
                new ChoiceSetting(s, x => x.SortDirection, [new(PlaylistOrder.Ascending, Strings.Ascending), new(PlaylistOrder.Descending, Strings.Descending)])
                    { Label = Strings.SortDirection, KeepOnReset = true },
            ]),
            new(Strings.Screen,
            [
                new ToggleSetting(s, x => x.ShowListArt) { Label = Strings.ShowListArt },
                new ToggleSetting(s, x => x.SmoothScroll) { Label = Strings.SmoothScroll, Description = Strings.SmoothScrollHint },
            ]),
        ]),
        new(Strings.Shortcuts, "\uE765",
        [
            new(Strings.Playback,
            [
                new ShortcutSetting(s, x => x.KeyPlayPause) { Label = Strings.PlayPause },
                new ShortcutSetting(s, x => x.KeyPlaySelected) { Label = Strings.PlaySelected, Description = Strings.PlaySelectedHint },
                new ShortcutSetting(s, x => x.KeyNext) { Label = Strings.NextTrack },
                new ShortcutSetting(s, x => x.KeyPrevious) { Label = Strings.PreviousTrack },
                new ShortcutSetting(s, x => x.KeyForward) { Label = Strings.Forward },
                new ShortcutSetting(s, x => x.KeyBack) { Label = Strings.Back },
            ]),
            new(Strings.Volume,
            [
                new ShortcutSetting(s, x => x.KeyVolumeUp) { Label = Strings.VolumeUp },
                new ShortcutSetting(s, x => x.KeyVolumeDown) { Label = Strings.VolumeDown },
                new ShortcutSetting(s, x => x.KeyMute) { Label = Strings.Mute },
            ]),
            new(Strings.PlayOrder,
            [
                new ShortcutSetting(s, x => x.KeyOrderNormal) { Label = Strings.InOrder, Description = Strings.InOrderHint },
                new ShortcutSetting(s, x => x.KeyOrderShuffle) { Label = Strings.Shuffle, Description = Strings.ShuffleHint },
                new ShortcutSetting(s, x => x.KeyRepeat) { Label = Strings.ChangeRepeat, Description = Strings.ChangeRepeatHint },
            ]),
            new(Strings.Screen,
            [
                new ShortcutSetting(s, x => x.KeyLyrics) { Label = Strings.ShowLyrics },
            ]),
        ]),
        new(Strings.Window, "\uE737",
        [
            new(Strings.Behavior,
            [
                new ToggleSetting(s, x => x.AlwaysOnTop) { Label = Strings.AlwaysOnTop },
                new ToggleSetting(s, x => x.ShowSongOnTaskbar) { Label = Strings.ShowSongOnTaskbar },
            ]),
        ]),
        new(Strings.Program, "\uE946",
        [
            new(Strings.Language,
            [
                new ChoiceSetting(s, x => x.Language, [new(Languages.System, Strings.SystemLanguage), .. Languages.All.Select(l => new Choice(l.Id, l.Name))])
                    { Label = Strings.DisplayLanguage },
            ]),
            new(Strings.Startup,
            [
                ExplorerMenu.IsInstalled
                    ? new StartupSetting { Label = Strings.RunAtLogin }
                    : new InfoSetting(Strings.AfterInstall) { Label = Strings.RunAtLogin },
            ]),
            new(Strings.BackupSection,
            [
                new BackupSetting(s, false) { Label = Strings.ExportBackup, Description = Strings.ExportHint },
                new BackupSetting(s, true) { Label = Strings.ImportBackup, Description = Strings.ImportHint },
            ]),
            new(Strings.FileLinks,
                FileLinks.Available
                ? [
                    new LinkSetting(FileLinks.Formats)
                        { Label = Strings.OpenMusicFiles, Description = Strings.OpenMusicFilesHint },
                    .. FileLinks.Formats.Select(f => new LinkSetting(f) { Label = f[1..].ToUpperInvariant() }),
                ]
                : [new InfoSetting(Strings.AfterInstall) { Label = Strings.OpenMusicFiles }]),
            new(Strings.About,
            [
                new VersionSetting { Label = Strings.Version },
            ]),
        ]),
    ];
}
