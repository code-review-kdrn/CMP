# Third-party notices

The CMP setup file includes the following third-party work. The full license texts are in the [licenses](licenses) folder, which is also installed inside the installation folder.

## Open-source software

| Name | Version | Used for | License | Copyright |
| --- | --- | --- | --- | --- |
| [TagLib#](https://github.com/mono/taglib-sharp) | 2.3.0 | Reading song info, album art and lyrics | [LGPL 2.1](licenses/TagLibSharp-LGPL-2.1.txt) | © 2006-2007 Brian Nickel, © 2009-2020 Other contributors |
| [NAudio](https://github.com/naudio/NAudio) (Core, Wasapi) | 2.2.1 | Audio playback | [MIT](licenses/NAudio.txt) | © 2020 Mark Heath |
| [NVorbis](https://github.com/NVorbis/NVorbis) | 0.10.5, modified | OGG Vorbis decoding | [MIT](licenses/NVorbis.txt) | © 2020 Andrew Ward |
| [Concentus](https://github.com/lostromb/concentus) | 2.2.2 | Opus decoding | [BSD 3-Clause](licenses/Concentus.txt) | © Skype Limited, Xiph.Org Foundation, CSIRO, Microsoft Corporation, Jean-Marc Valin, Gregory Maxwell, Mark Borgerding, Timothy B. Terriberry, Logan Stromberg |
| [Pretendard](https://github.com/orioncactus/pretendard) | | Interface font | [SIL OFL 1.1](licenses/Pretendard-OFL-1.1.txt) | © 2021 Kil Hyung-jin |
| [.NET runtime](https://github.com/dotnet/runtime) | 10.0.16 | Running the app | [MIT](licenses/dotnet-runtime.txt), [third-party notices](licenses/dotnet-runtime-third-party.txt) | © .NET Foundation and Contributors |
| [C#/WinRT](https://github.com/microsoft/CsWinRT) | 2.3.1 | Access to Windows features | [MIT](licenses/CsWinRT.txt) | © Microsoft Corporation |
| [WebView2 SDK](https://aka.ms/webview) | 1.0.3719.77 | Comes with WinUI 3 | [BSD 3-Clause](licenses/WebView2.txt), [third-party notices](licenses/WebView2-third-party.txt) | © Microsoft Corporation |

### NVorbis (MIT)

CMP uses a modified copy of NVorbis 0.10.5 that fixes decoding of files with three or more channels. The source and the list of changes are in [src/NVorbis](https://github.com/code-review-kdrn/CMP/tree/main/src/NVorbis).

### TagLib# (LGPL 2.1)

CMP uses TagLib# 2.3.0 as published on NuGet. The source has not been modified; the library is only precompiled for release so that the app starts faster. The source code is available at <https://github.com/mono/taglib-sharp>.

It is not merged into the program but kept as a separate file, `TagLibSharp.dll`, in the installation folder, so you may replace it with another compatible version. Modification for that purpose and reverse engineering for debugging such modifications are permitted.

## Microsoft components

These components are not open source. They are distributed with CMP under Microsoft's license terms. All of them are © Microsoft Corporation.

| Name | Version | Used for | License terms |
| --- | --- | --- | --- |
| [Windows App SDK](https://github.com/microsoft/WindowsAppSDK) (WinUI 3) | 2.7.2 | Interface | [Microsoft license](licenses/WindowsAppSDK.txt), third-party notices [1](licenses/WindowsAppSDK-Base-third-party.txt), [2](licenses/WindowsAppSDK-WinUI-third-party.txt) |
| Windows SDK for .NET (`Microsoft.Windows.SDK.NET.dll`) | 10.0.26100 | Access to Windows features | [Windows SDK license](https://aka.ms/WinSDKLicenseURL) |
