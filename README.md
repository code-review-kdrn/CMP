# CMP

**Code-review's Music Player**

<p><a href="../../"><img src="docs/showcase/media/readme/lang/en-on.svg" height="32" alt="English"></a><a href="README.ko.md"><img src="docs/showcase/media/readme/lang/ko-off.svg" height="32" alt="한국어"></a><a href="README.ja.md"><img src="docs/showcase/media/readme/lang/ja-off.svg" height="32" alt="日本語"></a></p>

A Windows music player that looks like a pane of glass tinted by your album art. It plays the music files on your computer and supports WASAPI exclusive mode.

![The window and spectrum change color to match the album art with each song](docs/showcase/media/readme/demo.webp)

**[Download](../../releases/latest)** · [Features](#features) · [Shortcuts](#shortcuts) · [Build from source](#build-from-source)

## Install

Requires Windows 11 or Windows 10 (64-bit). On Windows 10, the window has square corners instead of rounded ones.

1. Download `CMP-Setup-<version>.exe` from [Releases](../../releases/latest) and run it.
2. Drop music files or folders into the window.

Everything is included, so you can install it without an internet connection or administrator rights. To update, just run the newer setup file. Your settings and playlist are kept.

> [!NOTE]
> The setup file isn't code-signed, so Windows SmartScreen may show a warning. Choose "More info", then "Run anyway" to install.
>
> If Smart App Control is on, it may block the installation. Smart App Control has no way to allow a single app.

## Features

<p><img src="docs/showcase/media/readme/clear.webp" width="100%" alt="The player as clear glass, with the night sky and mountains showing through"><br><b>Clear glass</b><br>Turn off "Blur background" to see what's behind the window as it is.</p>

<p><img src="docs/showcase/media/readme/visualizers.webp" width="100%" alt="A different visualizer moving in the colors of the album art with each song"><br><b>Six visualizers to choose from</b><br>Spectrum, oscilloscope, analog meter, hologram terrain, galaxy and aurora, all in the colors of the album art. Click the left or right side of the visualizer to switch.</p>

<table>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/glass.webp" width="100%" alt="Changing the transparency and color of the glass"><br><b>Glass, your way</b><br>Adjust transparency, darkness, color, edge shine and blur, and see the change right away.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/swipe.webp" width="100%" alt="Dragging the album art to change songs"><br><b>Drag the art to change songs</b><br>Drag left for the next song, right for the previous one.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/lyrics.webp" width="100%" alt="Lyrics opening next to the album art"><br><b>Lyrics beside the album art</b><br>Shows lyrics stored in the file, and can scroll them to match the length of the song.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/lights.webp" width="100%" alt="The spectrum and two small lights moving with the sound"><br><b>Lights that follow the sound</b><br>The spectrum starts as low as 25 Hz, and two small lights blink with the left and right channels.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/mini.webp" width="100%" alt="The spectrum appearing as the mini window is made taller"><br><b>A mini window</b><br>One button shrinks the player. Make it a little taller to see the spectrum too.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/search.webp" width="100%" alt="The playlist narrowing down while typing"><br><b>Search as you type</b><br>The list narrows down with every letter.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/add.webp" width="100%" alt="Dropping music files between songs in the playlist"><br><b>Drop songs where you want them</b><br>Drag files or folders to the exact spot in the list.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/reorder.webp" width="100%" alt="Moving several selected songs at once"><br><b>Move several songs at once</b><br>Reorder them or remove them from the list. Your music files are never deleted.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/playlists.webp" width="100%" alt="Saving the playlist under a name and loading another one"><br><b>Save and load playlists</b><br>Save the current playlist under a name and load it whenever you want to hear it.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/next.webp" width="100%" alt="Right-clicking a song and choosing Play next"><br><b>Play next</b><br>Right-click a song and choose "Play next" to hear it when the current song is over.</td>
</tr>
</table>

- **Supported formats:** MP3, FLAC, M4A, AAC, WAV, WMA, OGG, Opus
- **Supported languages:** English, Korean, Japanese (the clips show the Korean version)
- **WASAPI exclusive mode:** Plays straight to your output device, bypassing the Windows mixer.
- **Media keys:** Global media keys are supported.

<details>
<summary><b>See more features</b></summary>

**Appearance**
- The glass takes on the most prominent color in the album art. You can also choose from 4 preset glass colors and 7 visualizer colors.
- To save GPU power, the background blur pauses while you drag the window, and drawing pauses while it's minimized.
- The full window and the mini window each remember their own size and position.
- You can open the playlist from a button in the mini window too.
- The player shows the format and quality of the current song.
- On a slower PC, you can turn off "Maximum quality" for the visualizer and the album art in the playlist to lighten the load.

**Playback**
- Shuffle, repeat all and repeat one. Going back while shuffling retraces the songs in the order you heard them.
- The sound fades when you play, pause or change songs. You can turn this off in Settings.
- Lyrics come in small, medium or large text. If you scroll by hand while "Auto-scroll" is on, it carries on from there.
- If you switch the sound output device in Windows, playback carries on through the new one.
- You can also choose the output device in Settings.
- Turn on WASAPI exclusive mode in Settings. Other apps using the same device are silent during playback. Songs in a format the device doesn't support play in shared mode.

**Playlist**
- Drag the divider to resize the list. Make it narrow enough and it switches to a compact view.
- When the song changes, the list centers on it. It stays put while your mouse is over the list.
- Use the buttons above the playlist to choose files to add, or to sort the songs again by artist, title, album, or file name. Sorting by album groups albums by artist and keeps each album in track order.
- CMP can also add songs from the same folder with consecutive numbers in their file names when you add just one. Turn this on from the Playlist page in Settings.
- If a song's file has gone missing, CMP asks whether to remove it from the playlist.

**Opening from File Explorer**
- Set CMP as your default app, and songs opened from File Explorer play in the window that's already open.
- Even if it isn't the default app, you can right-click music files and choose "Play with CMP". It works with several files at once. In the new Windows 11 menu, it's under "Show more options".
- Choose "Add to CMP playlist" from the same menu to add songs without interrupting what's playing.
- CMP can also start a new playlist each time you open files. Turn this on from the Playlist page in Settings.

**Backup and updates**
- You can export your settings and playlists to a single file and restore them from it. Music files aren't included.
- When a new version is out, a dot appears on the Settings button. Nothing is downloaded or installed automatically.

**Startup**
- CMP can start automatically with Windows. Turn it on from the Program page in Settings.

**Languages**
- CMP follows your Windows language at first, and you can change it on the Program page in Settings. If Windows is in any other language, the app is shown in English.

</details>

## Shortcuts

These are the defaults. You can change all of them except `Del` in Settings.

| Key | Action |
| --- | --- |
| `Space` | Play, pause |
| `←` `→` | Previous song, next song |
| `,` `.` | Back 5 seconds, forward 5 seconds |
| `↑` `↓` | Volume up, volume down |
| `M` | Mute |
| `Enter` | Play the selected song |
| `S` `D` | Shuffle on, shuffle off |
| `R` | Change repeat |
| `L` | Show or hide lyrics |
| `Del` | Remove the selected songs from the list |

## Build from source

You need the .NET SDK 10 or later.

```powershell
dotnet build src/MusicPlayer/MusicPlayer.csproj -p:Platform=x64
```

To create the setup file, you also need [Inno Setup 6](https://jrsoftware.org/isinfo.php). The finished file goes to `artifacts/setup`, and the last part of the version number goes up by one with each build. It stops at 99, so 1.0.99 is followed by 1.1.0.

```powershell
powershell -ExecutionPolicy Bypass -File tools/build-setup.ps1
```

CMP is written in C# with WinUI 3. The code is in `src/MusicPlayer`.

## License

CMP includes the following open-source software.

| Name | Used for | License |
| --- | --- | --- |
| [TagLib#](https://github.com/mono/taglib-sharp) | Reading song info, album art and lyrics | LGPL 2.1 |
| [NAudio](https://github.com/naudio/NAudio) | Audio playback | MIT |
| [NVorbis](https://github.com/NVorbis/NVorbis) | OGG Vorbis decoding | MIT |
| [Concentus](https://github.com/lostromb/concentus) | Opus decoding | BSD 3-Clause |
| [Pretendard](https://github.com/orioncactus/pretendard) | Interface font | SIL OFL 1.1 |
| [.NET runtime](https://github.com/dotnet/runtime), [C#/WinRT](https://github.com/microsoft/CsWinRT) | Running the app | MIT |
| [WebView2 SDK](https://aka.ms/webview) | Comes with WinUI 3 | BSD 3-Clause |

The interface is built with the Windows App SDK (WinUI 3), which is covered by Microsoft's own license terms. Copyright notices and full license texts are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

No license has been chosen yet for the code in this repository.

The song titles and album art shown in the images belong to their respective owners, and no music is included with the player. The text on the lyrics screen is sample text written for these images.

## P.S.

I made CMP to completely replace the music player on my own PC. There's a good chance it's playing something there right now, as you read this. So if a bug turns up, I'm probably the first one it bites.

It was built around one person's taste, so you may occasionally find yourself thinking, "Why is that *there*?" There's usually no deep reason. It's just where my hand went first.

If something feels awkward or you wish it did something differently, please open an [issue](../../issues). I can't promise to act on everything, but I'll give it serious thought. Even personal taste can be talked around sometimes.
