# CMP

**Code-review's Music Player**

<p><a href="../../"><img src="docs/showcase/media/readme/lang/en-off.svg" height="32" alt="English"></a><a href="README.ko.md"><img src="docs/showcase/media/readme/lang/ko-on.svg" height="32" alt="한국어"></a><a href="README.ja.md"><img src="docs/showcase/media/readme/lang/ja-off.svg" height="32" alt="日本語"></a></p>

앨범아트 색으로 물드는 유리창 같은 윈도우 음악 플레이어입니다. 내 컴퓨터에 있는 음악 파일을 재생하며, WASAPI 독점 모드를 지원합니다.

![곡이 바뀔 때마다 창과 스펙트럼 색이 앨범아트를 따라 바뀌는 모습](docs/showcase/media/readme/demo.webp)

**[내려받기](../../releases/latest)** · [기능](#기능) · [단축키](#단축키) · [직접 빌드하기](#직접-빌드하기)

## 설치

Windows 11과 Windows 10(64비트)에서 쓸 수 있습니다. Windows 10에서는 창 모서리가 둥글지 않고 각져 보입니다.

1. [릴리스](../../releases/latest)에서 `CMP-Setup-버전.exe`를 받아 실행합니다.
2. 음악 파일이나 폴더를 창에 끌어다 놓습니다.

필요한 것이 모두 들어 있어 인터넷과 관리자 권한 없이 설치됩니다. 업데이트할 때는 새 설치 파일을 실행하면 되고, 설정과 재생목록은 그대로 남습니다.

> [!NOTE]
> 설치 파일에 코드 서명이 없어 Windows SmartScreen 경고가 나올 수 있습니다. '추가 정보'를 누른 뒤 '실행'을 고르면 설치됩니다.
>
> 스마트 앱 컨트롤이 켜져 있으면 설치가 안 될 수 있습니다. 스마트 앱 컨트롤에는 앱 하나만 따로 허용하는 방법이 없습니다.

## 기능

<p><img src="docs/showcase/media/readme/clear.webp" width="100%" alt="밤하늘과 산 풍경이 유리창 너머로 그대로 비치는 플레이어"><br><b>맑은 유리</b><br>'뒤 배경 흐리게'를 끄면 뒤 화면이 그대로 비칩니다.</p>

<p><img src="docs/showcase/media/readme/visualizers.webp" width="100%" alt="곡이 바뀔 때마다 다른 시각화가 앨범아트 색으로 움직이는 모습"><br><b>골라 보는 시각화 6가지</b><br>스펙트럼, 오실로스코프, 아날로그 미터, 홀로그램 지형, 은하, 오로라가 앨범아트 색으로 움직입니다. 시각화의 왼쪽이나 오른쪽을 누르면 다른 시각화로 바뀝니다.</p>

<table>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/glass.webp" width="100%" alt="유리의 투명도와 색을 바꾸는 모습"><br><b>취향대로 바꾸는 유리</b><br>투명도, 어둡기, 색, 테두리 광택, 배경 흐림을 바로 보면서 고릅니다.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/swipe.webp" width="100%" alt="앨범아트를 끌어 곡을 넘기는 모습"><br><b>앨범아트를 끌어 다음 곡으로</b><br>왼쪽으로 끌면 다음 곡, 오른쪽으로 끌면 이전 곡입니다.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/lyrics.webp" width="100%" alt="앨범아트 옆에 가사가 펼쳐지는 모습"><br><b>앨범아트 옆 가사</b><br>파일에 들어 있는 가사를 보여줍니다. 곡 길이에 맞춰 저절로 넘길 수도 있습니다.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/lights.webp" width="100%" alt="스펙트럼과 작은 등 두 개가 소리에 맞춰 움직이는 모습"><br><b>소리를 따라 움직이는 빛</b><br>스펙트럼은 25Hz의 낮은 소리부터 보여주고, 작은 등은 왼쪽과 오른쪽이 따로 깜빡입니다.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/mini.webp" width="100%" alt="납작한 창의 높이를 키우자 스펙트럼이 나타나는 모습"><br><b>자리를 덜 차지하는 납작한 창</b><br>버튼 하나로 작아집니다. 높이를 조금 키우면 스펙트럼도 보입니다.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/search.webp" width="100%" alt="글자를 치자 재생목록이 추려지는 모습"><br><b>치는 대로 찾는 목록</b><br>글자를 치면 목록이 바로 추려집니다.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/add.webp" width="100%" alt="음악 파일을 재생목록 사이에 끌어다 놓는 모습"><br><b>원하는 자리에 추가</b><br>파일이나 폴더를 넣고 싶은 자리에 끌어다 놓습니다.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/reorder.webp" width="100%" alt="여러 곡을 골라 한꺼번에 옮기는 모습"><br><b>여러 곡을 한꺼번에</b><br>골라서 옮기거나 목록에서 뺍니다. 음악 파일은 지우지 않습니다.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/playlists.webp" width="100%" alt="재생목록에 이름을 붙여 저장하고 다른 재생목록을 불러오는 모습"><br><b>재생목록 저장하고 불러오기</b><br>지금 재생목록에 이름을 붙여 저장해 두고, 듣고 싶을 때 불러옵니다.</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/next.webp" width="100%" alt="곡을 오른쪽 클릭해 다음 재생곡으로 예약하는 모습"><br><b>다음 재생곡으로 예약</b><br>곡을 오른쪽 클릭해 예약하면 다음 차례에 그 곡을 재생합니다.</td>
</tr>
</table>

- **지원하는 재생 형식:** MP3, FLAC, M4A, AAC, WAV, WMA, OGG, Opus
- **지원 언어:** 한국어, 영어, 일본어
- **WASAPI 독점 모드:** 윈도우 믹서를 거치지 않고 출력 장치로 바로 재생합니다.
- **미디어 키:** 글로벌 미디어 키를 지원합니다.

<details>
<summary><b>더 자세한 기능 보기</b></summary>

**모양**
- 유리는 앨범아트에서 가장 넓게 보이는 색으로 물듭니다. 준비된 유리 색 4가지, 시각화 색 7가지로 정해 둘 수도 있습니다.
- 창을 끄는 동안에는 배경 흐림을, 최소화하면 그리기를 쉬어 GPU를 아낍니다.
- 큰 창과 납작한 창의 위치와 크기를 따로 기억합니다.
- 납작한 창에서도 버튼을 누르면 재생목록이 열립니다.
- 재생 화면에서 현재 곡의 형식과 음질을 볼 수 있습니다.
- 저사양 PC에서는 시각화의 최대 퀄리티와 재생목록의 앨범아트 표시를 꺼서 부담을 줄일 수 있습니다.

**재생**
- 셔플, 전체 반복, 한 곡 반복을 지원합니다. 셔플에서 이전 곡을 누르면 들은 순서대로 되돌아갑니다.
- 재생하거나 멈출 때, 곡을 넘길 때 소리가 서서히 바뀝니다. 설정에서 끌 수 있습니다.
- 가사 글자는 작게, 보통, 크게 중에 고릅니다. '자동 스크롤' 중에 손으로 넘기면 그 자리에서 이어 갑니다.
- Windows에서 소리 출력 장치를 바꾸면 새 장치로 이어서 재생합니다.
- 설정에서 출력 장치를 직접 고를 수도 있습니다.
- WASAPI 독점 모드는 설정에서 켭니다. 재생하는 동안 같은 장치를 쓰는 다른 앱의 소리는 나지 않습니다. 장치가 지원하지 않는 형식의 곡은 공유 모드로 재생합니다.

**재생목록**
- 경계선을 끌어 폭을 조절합니다. 많이 줄이면 간소한 모습으로 바뀝니다.
- 곡이 바뀌면 지금 곡이 가운데로 옵니다. 마우스가 목록 위에 있으면 움직이지 않습니다.
- 재생목록 위의 버튼으로 파일을 골라 추가하거나, 아티스트, 제목, 앨범, 파일명 순서로 다시 정렬할 수 있습니다. 앨범 순서에서는 가수별로 앨범을 모으고, 앨범 안에서는 실린 곡 순서를 따릅니다.
- 한 곡만 넣어도 같은 폴더에서 파일명의 번호가 이어지는 곡을 함께 추가하게 할 수 있습니다. 설정의 재생목록 화면에서 켭니다.
- 파일이 없어진 곡이 있으면 재생목록에서 지울지 물어봅니다.

**탐색기에서 열기**
- 기본 앱으로 정해 두면 탐색기에서 연 곡이 이미 켜진 플레이어에서 재생됩니다.
- 기본 앱이 아니어도 음악 파일을 오른쪽 클릭해 'CMP에서 재생'을 고르면 됩니다. 여러 곡도 됩니다. Windows 11의 새 메뉴에서는 '추가 옵션 표시' 안에 있습니다.
- 같은 메뉴에서 'CMP 재생목록에 추가'를 고르면 듣던 곡을 끊지 않고 재생목록에 추가합니다.
- 파일을 열 때마다 재생목록을 새로 만들게 할 수도 있습니다. 설정의 재생목록 화면에서 켭니다.

**백업과 업데이트**
- 설정과 재생목록을 파일 하나로 내보내고, 그 파일로 되돌릴 수 있습니다. 음악 파일은 들어가지 않습니다.
- 새 버전이 나오면 설정 버튼에 점으로 표시합니다. 저절로 내려받거나 설치하지 않습니다.

**시작**
- 윈도우를 시작할 때 CMP를 자동으로 실행할 수 있습니다. 설정의 프로그램 화면에서 켭니다.

**언어**
- 처음에는 윈도우 언어를 따르고, 설정의 프로그램 화면에서 바꿀 수 있습니다. 그 밖의 언어를 쓰는 윈도우에서는 영어로 나옵니다.

</details>

## 단축키

아래는 기본값이며, `Del`을 뺀 나머지는 설정에서 바꿀 수 있습니다.

| 키 | 동작 |
| --- | --- |
| `Space` | 재생, 일시정지 |
| `←` `→` | 이전 곡, 다음 곡 |
| `,` `.` | 5초 뒤로, 앞으로 |
| `↑` `↓` | 음량 올리기, 내리기 |
| `M` | 음소거 |
| `Enter` | 고른 곡 재생 |
| `S` `D` | 셔플 켜기, 끄기 |
| `R` | 반복 바꾸기 |
| `L` | 가사 여닫기 |
| `Del` | 고른 곡을 목록에서 빼기 |

## 직접 빌드하기

.NET SDK 10 이상이 필요합니다.

```powershell
dotnet build src/MusicPlayer/MusicPlayer.csproj -p:Platform=x64
```

설치 파일을 만들려면 [Inno Setup 6](https://jrsoftware.org/isinfo.php)도 필요합니다. 완성된 파일은 `artifacts/setup`에 생기고, 만들 때마다 버전 끝자리가 하나 올라갑니다. 끝자리는 99까지이고, 1.0.99 다음은 1.1.0입니다.

```powershell
powershell -ExecutionPolicy Bypass -File tools/build-setup.ps1
```

C#과 WinUI 3로 만들었습니다. 코드는 `src/MusicPlayer`에 있습니다.

## 라이선스

CMP에는 아래 오픈소스가 들어 있습니다.

| 이름 | 쓰는 곳 | 라이선스 |
| --- | --- | --- |
| [TagLib#](https://github.com/mono/taglib-sharp) | 곡 정보, 앨범아트, 가사 읽기 | LGPL 2.1 |
| [NAudio](https://github.com/naudio/NAudio) | 소리 재생 | MIT |
| [NVorbis](https://github.com/NVorbis/NVorbis) | OGG Vorbis 디코딩 | MIT |
| [Concentus](https://github.com/lostromb/concentus) | Opus 디코딩 | BSD 3-Clause |
| [Pretendard](https://github.com/orioncactus/pretendard) | 화면 글꼴 | SIL OFL 1.1 |
| [.NET 런타임](https://github.com/dotnet/runtime), [C#/WinRT](https://github.com/microsoft/CsWinRT) | 프로그램 실행 | MIT |
| [WebView2 SDK](https://aka.ms/webview) | WinUI 3에 딸려 옴 | BSD 3-Clause |

화면은 Microsoft 사용 조건을 따르는 Windows App SDK(WinUI 3)로 만들었습니다. 저작권 표시와 라이선스 전문은 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)에 있습니다.

이 저장소의 코드에는 아직 라이선스를 정하지 않았습니다.

화면에 나오는 곡 이름과 앨범아트의 권리는 각 권리자에게 있으며, 음악은 플레이어에 포함되지 않습니다. 가사 화면의 문구는 소개용 예시입니다.

## 추신

CMP는 제 PC에서 쓰던 음악 플레이어를 완전히 대체하려고 만들었습니다. 이 글을 읽고 계신 지금도 제 PC에서 노래를 틀고 있을 가능성이 높습니다. 그러니 버그가 생기면 가장 먼저 당하는 사람도 아마 저일 겁니다.

한 사람의 취향에 맞춰 만들다 보니, 쓰다가 "이게 왜 여기 있지?" 싶은 순간이 있을 수 있습니다. 대개 깊은 뜻이 있는 건 아니고, 제 손이 그쪽으로 먼저 갔을 뿐입니다.

어색한 점이나 바라는 점이 있다면 [이슈](../../issues)에 남겨 주세요. 전부 반영하겠다고 약속드리지는 못하지만, 고칠 수 있을지 진지하게 고민해 보겠습니다. 취향도 설득당할 때가 있으니까요.
