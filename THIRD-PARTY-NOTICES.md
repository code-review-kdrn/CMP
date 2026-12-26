# 사용한 라이브러리와 라이선스

CMP의 설치 파일에 들어 있는 다른 사람의 저작물입니다. 라이선스 전문은 [licenses](licenses) 폴더에 있고, 설치하면 설치 폴더에도 함께 들어갑니다.

## 저작권과 라이선스를 반드시 밝혀야 하는 것

| 이름 | 버전 | 하는 일 | 라이선스 | 저작권 |
| --- | --- | --- | --- | --- |
| [TagLib#](https://github.com/mono/taglib-sharp) | 2.3.0 | 곡 정보, 앨범아트, 가사 읽기 | [LGPL 2.1](licenses/TagLibSharp-LGPL-2.1.txt) | © 2006-2007 Brian Nickel, © 2009-2020 Other contributors |
| [NAudio](https://github.com/naudio/NAudio) (Core, Wasapi) | 2.2.1 | 소리 재생 | [MIT](licenses/NAudio.txt) | © 2020 Mark Heath |
| [NVorbis](https://github.com/NVorbis/NVorbis) | 0.10.5 | OGG Vorbis 디코딩 | [MIT](licenses/NVorbis.txt) | © 2020 Andrew Ward |
| [Concentus](https://github.com/lostromb/concentus) | 2.2.2 | Opus 디코딩 | [BSD 3-Clause](licenses/Concentus.txt) | © Skype Limited, Xiph.Org Foundation, CSIRO, Microsoft Corporation, Jean-Marc Valin, Gregory Maxwell, Mark Borgerding, Timothy B. Terriberry, Logan Stromberg |
| [Pretendard](https://github.com/orioncactus/pretendard) | | 화면 글꼴 | [SIL OFL 1.1](licenses/Pretendard-OFL-1.1.txt) | © 2021 Kil Hyung-jin |
| [.NET 런타임](https://github.com/dotnet/runtime) | 10.0.16 | 프로그램 실행 | [MIT](licenses/dotnet-runtime.txt), [포함된 제3자 고지](licenses/dotnet-runtime-third-party.txt) | © .NET Foundation and Contributors |
| [C#/WinRT](https://github.com/microsoft/CsWinRT) | 2.3.1 | 윈도우 기능 연결 | [MIT](licenses/CsWinRT.txt) | © Microsoft Corporation |
| [WebView2 SDK](https://aka.ms/webview) | 1.0.3719.77 | WinUI 3에 딸려 옴 | [BSD 3-Clause](licenses/WebView2.txt), [포함된 제3자 고지](licenses/WebView2-third-party.txt) | © Microsoft Corporation |

### TagLib# (LGPL 2.1)

TagLib#은 NuGet에 올라온 2.3.0을 씁니다. 소스는 고치지 않았고, 빨리 켜지도록 배포할 때 미리 컴파일만 했습니다. 소스 코드는 <https://github.com/mono/taglib-sharp>에서 받을 수 있습니다.

프로그램에 합쳐 넣지 않고 설치 폴더에 `TagLibSharp.dll`로 따로 두었으므로, 호환되는 다른 버전으로 바꿔 쓸 수 있습니다. 이를 위한 수정과 디버깅 목적의 역공학은 막지 않습니다.

## Microsoft 사용 조건을 따르는 것

오픈소스가 아니라 Microsoft의 사용 조건에 따라 함께 배포하는 구성 요소입니다. 저작권은 모두 © Microsoft Corporation입니다.

| 이름 | 버전 | 하는 일 | 사용 조건 |
| --- | --- | --- | --- |
| [Windows App SDK](https://github.com/microsoft/WindowsAppSDK) (WinUI 3) | 2.7.2 | 화면 | [Microsoft 라이선스](licenses/WindowsAppSDK.txt), 포함된 제3자 고지 [1](licenses/WindowsAppSDK-Base-third-party.txt), [2](licenses/WindowsAppSDK-WinUI-third-party.txt) |
| Windows SDK for .NET (`Microsoft.Windows.SDK.NET.dll`) | 10.0.26100 | 윈도우 기능 연결 | [Windows SDK 라이선스](https://aka.ms/WinSDKLicenseURL) |
