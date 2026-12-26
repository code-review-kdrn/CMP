# CMP

**Code-review's Music Player**

English · [한국어](README.ko.md) · [日本語](README.ja.md)

A Windows music player that looks like a pane of glass tinted by your album art. It plays the music files on your computer.

![The window and spectrum change color to match the album art with each song](docs/showcase/media/demo.gif)

**[Download](../../releases/latest)** · [Features](#features) · [Shortcuts](#shortcuts) · [Build from source](#build-from-source)

## Install

Requires Windows 11 (64-bit).

1. Download `CMP-Setup-<version>.exe` from [Releases](../../releases/latest) and run it.
2. Drop music files or folders into the window.

Everything is included, so you can install it without an internet connection or administrator rights. To update, just run the newer setup file. Your settings and playlist are kept.

> [!NOTE]
> The setup file isn't code-signed, so Windows SmartScreen may show a warning. Choose "More info", then "Run anyway" to install.

## Features

| Lyrics | Clear glass with blur turned off |
| --- | --- |
| ![Lyrics shown next to the album art](docs/showcase/media/lyrics.jpg) | ![The scenery behind the window showing through](docs/showcase/media/clear-glass.jpg) |
| **Mini window** | **Settings** |
| ![The mini window with the spectrum showing](docs/showcase/media/mini-spectrum.jpg) | ![The settings window in English](docs/showcase/media/language.jpg) |

The app is available in English, Korean and Japanese. Some of the screenshots show it in Korean.

**Appearance**
- The glass takes on the most prominent color in the album art, and the spectrum picks matching colors at a strength that suits the picture. You can also choose from 4 preset glass colors and 7 spectrum colors.
- Adjust transparency, darkness, tint strength, edge shine and background blur.
- One button switches to the mini window. Make it a little taller to show the spectrum too.
- To save GPU power, the background blur pauses while you drag the window, and drawing pauses while it's minimized.

**Playback**
- Plays MP3, FLAC, M4A, AAC, WAV, WMA, OGG and Opus.
- Shuffle, repeat all and repeat one. Going back while shuffling retraces the songs in the order you heard them.
- The sound fades when you play, pause or skip to another song. You can turn this off in Settings.
- Drag the album art left or right to go to the next or previous song. The neighboring song's art and title follow along as you drag.
- Shows lyrics stored in the file next to the album art, in small, medium or large text.
- Turn on "Auto-scroll" above the album art and the lyrics scroll to match the length of the song, reaching the end as it finishes. If you scroll by hand, it carries on from there.
- The spectrum shows sounds as low as 25 Hz.
- Two small lights next to the volume blink separately with the left and right channels.
- Media keys on your keyboard or headset work even when the window is in the background.

**Playlist**
- Drop files or folders exactly where you want them in the list.
- Select several songs to move them or remove them from the list. Your music files are never deleted.
- A small spinner appears to the left of the window buttons while songs are being added or album art is loading.
- The list narrows down as you type.
- Drag the divider to resize the list. Make it narrow enough and it switches to a compact view.
- When the song changes, the list centers on it. It stays put while your mouse is over the list, so the song you were about to pick doesn't slip away.
- The scroll bar stays thin until you point at it.
- Set CMP as your default app, and songs opened from File Explorer play in the window that's already open.
- Even if it isn't the default app, you can right-click music files in File Explorer and choose "Play with CMP". It works with several files at once. In the new Windows 11 menu, it's under "Show more options".

**Languages**
- Available in English, Korean and Japanese. It follows your Windows language at first, and you can change it on the Program page in Settings. If Windows is in any other language, the app is shown in English.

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

To create the setup file, you also need [Inno Setup 6](https://jrsoftware.org/isinfo.php). The finished file goes to `artifacts/setup`, and the last part of the version number goes up by one with each build.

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
