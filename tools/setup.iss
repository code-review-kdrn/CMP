; 설치 파일 하나로 새로 설치하거나 이미 설치된 것을 업데이트한다. build-setup.ps1이 불러 쓴다.
; 받는 값: AppVersion(버전), Source(배포용 빌드 폴더), Output(설치 파일을 만들 폴더)

; Id: 레지스트리에 쓰는 내부 이름. 바꾸면 기존 파일 연결이 끊긴다
; Folder: 설치 폴더와 설정 폴더의 이름. 시험용 Id를 주면 진짜 설치와 섞이지 않게 그 이름을 따른다
#ifndef Id
  #define Id "MusicPlayerPC"
  #define Folder "CMP"
#elif !defined(Folder)
  #define Folder Id
#endif
#ifndef AppGuid
  #define AppGuid "34714D73-94EF-4347-8BC8-F01D6026454C"
#endif
; 탐색기의 열기와 우클릭 메뉴가 부르는 COM 클래스. ExplorerMenu.cs의 ClassId와 같아야 한다
#ifndef MenuClass
  #define MenuClass "8DEFC524-D33C-46B7-A487-52C45321F43E"
#endif
; 화면에 보이는 이름 (Code-review's Music Player). FileLinks.cs의 AppName과 같아야 한다
; 시험용이면 폴더 이름을 따른다. 같은 이름이면 시험본을 제거할 때 진짜 CMP의 바로가기까지 지워진다
#define Name Id == "MusicPlayerPC" ? "CMP" : Folder
; 1.0.36까지 쓰던 이름
#define OldName "Music Player"
#define Exe "MusicPlayer.exe"
; 1.0.42까지 설치하던 폴더
#define OldDir "{localappdata}\Programs\" + Id
; 그 폴더에 설치하던 파일을 한 줄에 하나씩 읽어 지운다. [InstallDelete]와 [UninstallDelete]에서 쓴다.
; old-files.txt는 1.0.0~1.0.42의 설치 파일에서 뽑은 목록이라 고칠 일이 없다. \로 끝나는 줄은 폴더이고, 안쪽 폴더가 먼저 나온다.
; 전처리기는 #for를 한 번 돌리고 나면 뒤에 나오는 #sub를 읽지 못하므로, #for는 모든 #sub보다 뒤에 둔다
#define OldFiles
#define OldFile
#sub DeleteOldFile
  #expr OldFile = FileRead(OldFiles)
Type: {#Copy(OldFile, Len(OldFile)) == "\" ? "dirifempty" : "files"}; Name: "{#OldDir}\{#RemoveBackslash(OldFile)}"; Check: HasOldDir
#endsub

[Setup]
; 이 값이 같아야 기존 설치를 알아보고 업데이트한다. 바꾸지 말 것
AppId={{{#AppGuid}}
AppName={#Name}
AppVersion={#AppVersion}
AppVerName={#Name} {#AppVersion}
AppPublisher=Code-review
VersionInfoVersion={#AppVersion}
UninstallDisplayName={#Name}
UninstallDisplayIcon={app}\{#Exe}
SetupIconFile=..\src\MusicPlayer\Assets\Icons\app.ico
OutputDir={#Output}
OutputBaseFilename={#Name}-Setup-{#AppVersion}
; 관리자 권한 없이 사용자 폴더에 설치한다
PrivilegesRequired=lowest
; 새로 설치할 때는 폴더를 고르게 하고, 업데이트할 때는 묻지 않고 설치된 폴더를 따른다 (DefaultDir, ShouldSkipPage)
DefaultDirName={code:DefaultDir}
UsePreviousAppDir=no
DisableDirPage=no
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; 플레이어가 켜져 있으면 닫고 설치한다
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes
Compression=lzma2/max
SolidCompression=yes
; dynamic: 윈도우의 밝은 모드와 다크 모드를 따른다
WizardStyle=modern dynamic windows11
; tools/make_setup_images.py가 만든다. 화면 배율에 맞는 크기를 골라 쓴다
WizardImageFile=setup\side-*.png
WizardSmallImageFile=setup\logo-*.png
; 묻지 않고 윈도우 언어로 나온다. 맞는 언어가 없으면 [Languages]의 첫 번째
ShowLanguageDialog=no
UsePreviousLanguage=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"

[LangOptions]
ko.DialogFontName=Malgun Gothic
ko.WelcomeFontName=Malgun Gothic
ja.DialogFontName=Yu Gothic UI
ja.WelcomeFontName=Yu Gothic UI

; 기본 문구 중에서 화면에 나오는 것을 CMP에 맞게 바꾼다. 특히 한국어의 '을(를)', '이(가)'를 없앤다
[Messages]
en.SetupWindowTitle=%1 Setup
ko.SetupWindowTitle=%1 설치
en.WizardSelectDir=Choose a folder
ko.WizardSelectDir=설치할 폴더
ja.WizardSelectDir=インストール先のフォルダー
en.SelectDirDesc=Where should {#Name} be installed?
ko.SelectDirDesc={#Name}를 어디에 설치할지 고르세요.
ja.SelectDirDesc={#Name} のインストール先を選んでください。
en.SelectDirLabel3={#Name} will be installed in this folder.
ko.SelectDirLabel3={#Name}를 아래 폴더에 설치합니다.
ja.SelectDirLabel3={#Name} を次のフォルダーにインストールします。
en.SelectDirBrowseLabel=To use a different folder, click Browse.
ko.SelectDirBrowseLabel=다른 폴더에 설치하려면 찾아보기를 누르세요.
ja.SelectDirBrowseLabel=別のフォルダーにインストールするには「参照」を押してください。
ko.InvalidDrive=고른 드라이브나 네트워크 폴더가 없거나 열 수 없습니다. 다른 폴더를 고르세요.
ko.DirExists=이미 있는 폴더입니다.%n%n%1%n%n이 폴더에 설치하시겠습니까?
en.WizardReady=Install {#Name}
ko.WizardReady={#Name} 설치
ja.WizardReady={#Name} のインストール
en.ReadyLabel1=Your songs, in a pane of glass tinted by their album art.
ko.ReadyLabel1=앨범아트 색으로 물드는 유리창 같은 음악 플레이어입니다.
ja.ReadyLabel1=アルバムアートの色に染まる、ガラスのような音楽プレーヤーです。
en.WizardPreparing=Close {#Name}
ko.WizardPreparing={#Name} 닫기
ja.WizardPreparing={#Name} を閉じる
en.PreparingDesc=The player has to be closed before it can be updated.
ko.PreparingDesc=업데이트하려면 켜져 있는 플레이어를 닫아야 합니다.
ja.PreparingDesc=アップデートするには、起動中のプレーヤーを閉じる必要があります。
en.ApplicationsFound=These programs are using files that will be updated:
ko.ApplicationsFound=업데이트할 파일을 쓰고 있는 프로그램입니다. 자동으로 닫는 것이 좋습니다.
ja.ApplicationsFound=アップデートするファイルを使用中のプログラムです。自動で閉じることをおすすめします。
en.CloseApplications=Close them &automatically (recommended)
ko.CloseApplications=자동으로 닫고 계속(&A)
ja.CloseApplications=自動で閉じて続行する(&A)
en.DontCloseApplications=&Don't close them
ko.DontCloseApplications=닫지 않고 계속(&D)
ja.DontCloseApplications=閉じずに続行する(&D)
ko.ErrorCloseApplications=자동으로 닫지 못한 프로그램이 있습니다. 직접 닫은 다음 계속하세요.
ko.StatusClosingApplications=프로그램을 닫는 중...
en.InstallingLabel=This only takes a moment.
ko.InstallingLabel=잠시만 기다려 주세요.
ja.InstallingLabel=しばらくお待ちください。
ko.StatusExtractFiles=파일을 설치하는 중...
en.FinishedHeadingLabel={#Name} is ready
ko.FinishedHeadingLabel={#Name}를 설치했습니다
ja.FinishedHeadingLabel={#Name} をインストールしました
en.FinishedLabel=You can open {#Name} from the Start menu at any time.
ko.FinishedLabel=시작 메뉴에서 언제든 {#Name}를 켤 수 있습니다.
ja.FinishedLabel=スタートメニューからいつでも {#Name} を起動できます。
en.ClickFinish=You can also right-click music files in File Explorer and choose "Play with {#Name}" under "Show more options".
ko.ClickFinish=탐색기에서 음악 파일을 오른쪽 클릭하고 '추가 옵션 표시'에서 '{#Name}에서 재생'을 골라도 됩니다.
ja.ClickFinish=エクスプローラーで音楽ファイルを右クリックし、「その他のオプションを確認」から「{#Name} で再生」を選ぶこともできます。
ko.ExitSetupMessage=아직 설치가 끝나지 않았습니다. 지금 그만두면 {#Name}가 설치되지 않습니다.%n%n설치를 그만두시겠습니까?
ko.ExitSetupTitle=설치 그만두기
en.ConfirmUninstall=Uninstall %1?
ko.ConfirmUninstall=%1를 제거하시겠습니까?
ja.ConfirmUninstall=%1 をアンインストールしますか？
ko.UninstallStatusLabel=%1를 제거하는 동안 잠시 기다려 주세요.
ko.UninstalledAll=%1를 제거했습니다.
ko.StatusUninstalling=%1를 제거하는 중...
ko.ShutdownBlockReasonInstallingApp=%1를 설치하는 중입니다.
ko.ShutdownBlockReasonUninstallingApp=%1를 제거하는 중입니다.

[CustomMessages]
; PlayHere와 AddHere는 Strings.cs의 같은 이름과 같게 유지한다
en.AppDescription=Music player
ko.AppDescription=음악 플레이어
ja.AppDescription=音楽プレーヤー
en.FileType=%1 file
ko.FileType=%1 파일
ja.FileType=%1 ファイル
en.PlayHere=Play with {#Name}
ko.PlayHere={#Name}에서 재생
ja.PlayHere={#Name} で再生
en.AddHere=Add to {#Name} playlist
ko.AddHere={#Name} 재생목록에 추가
ja.AddHere={#Name} の再生リストに追加
; Windows 10에는 '추가 옵션 표시'가 없고 우클릭 메뉴에 바로 나온다. ClickFinish 대신 쓴다
en.ClickFinish10=You can also right-click music files in File Explorer and choose "Play with {#Name}".
ko.ClickFinish10=탐색기에서 음악 파일을 오른쪽 클릭하고 '{#Name}에서 재생'을 골라도 됩니다.
ja.ClickFinish10=エクスプローラーで音楽ファイルを右クリックし、「{#Name} で再生」を選ぶこともできます。
en.LinkFiles=Open all music files with {#Name}
ko.LinkFiles=음악 파일을 모두 {#Name}로 열기
ja.LinkFiles=すべての音楽ファイルを {#Name} で開く
en.LinkHint=If you choose to open all music files with {#Name}, Windows Settings opens and changes on its own for about 10 seconds. Don't use the mouse or keyboard until it finishes.
ko.LinkHint='음악 파일을 모두 {#Name}로 열기'를 고르면 윈도우 설정이 열려 10초쯤 저절로 바뀝니다. 끝날 때까지 마우스와 키보드를 쓰지 마세요.
ja.LinkHint=「すべての音楽ファイルを {#Name} で開く」を選ぶと、Windows の設定が開き、10秒ほど自動で変更されます。終わるまでマウスとキーボードを使わないでください。
en.NewVersion=Version %1
ko.NewVersion=버전 %1
ja.NewVersion=バージョン %1
en.Updating=Version %1 → %2. Your settings and playlist will be kept.
ko.Updating=버전 %1 → %2. 설정과 재생목록은 그대로 유지됩니다.
ja.Updating=バージョン %1 → %2。設定と再生リストはそのまま残ります。
en.UpdateTitle=Update {#Name}
ko.UpdateTitle={#Name} 업데이트
ja.UpdateTitle={#Name} のアップデート
en.UpdateButton=&Update
ko.UpdateButton=업데이트(&U)
ja.UpdateButton=アップデート(&U)
en.Updated={#Name} has been updated
ko.Updated={#Name}를 업데이트했습니다
ja.Updated={#Name} をアップデートしました
en.Agree=By choosing "%1", you agree to the Microsoft license terms above.
ko.Agree='%1'를 누르면 위 Microsoft 사용 조건에 동의하는 것입니다.
ja.Agree=「%1」を押すと、上記の Microsoft のライセンス条項に同意したことになります。
en.NoAccess={#Name} can't be installed in this folder because it requires administrator rights or is read-only.%n%n%1%n%nChoose a different folder.
ko.NoAccess=관리자 권한이 필요하거나 쓸 수 없는 폴더라서 {#Name}를 설치할 수 없습니다.%n%n%1%n%n다른 폴더를 고르세요.
ja.NoAccess=管理者権限が必要、または書き込みできないフォルダーのため、{#Name} をインストールできません。%n%n%1%n%n別のフォルダーを選んでください。
en.AlsoDelete=&Also delete settings and playlists
ko.AlsoDelete=설정과 재생목록도 삭제(&D)
ja.AlsoDelete=設定と再生リストも削除する(&D)
en.MusicStays=Your music files won't be deleted.
ko.MusicStays=음악 파일은 삭제하지 않습니다.
ja.MusicStays=音楽ファイルは削除されません。
en.UninstallButton=&Uninstall
ko.UninstallButton=제거(&U)
ja.UninstallButton=アンインストール(&U)
en.StillRunning={#Name} is running.%nClose the player, then click OK.
ko.StillRunning={#Name}가 켜져 있습니다.%n플레이어를 닫은 다음 확인을 누르세요.
ja.StillRunning={#Name} が起動しています。%nプレーヤーを閉じてから OK を押してください。

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[InstallDelete]
; 옛 이름의 바로가기가 새 이름과 나란히 남지 않게 한다
Type: files; Name: "{autoprograms}\{#OldName}.lnk"
Type: files; Name: "{autodesktop}\{#OldName}.lnk"; Tasks: desktopicon

[Files]
; 설치 전 화면에 보여줄 글. 설치하지는 않는다. libraries.txt는 THIRD-PARTY-NOTICES.md와 같게 유지한다
Source: "setup\*.txt"; Flags: dontcopy
Source: "..\licenses\WindowsAppSDK.txt"; Flags: dontcopy
; ignoreversion: 버전 비교 없이 모두 이 설치 파일의 것으로 맞춘다
Source: "{#Source}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
; 함께 담은 라이브러리의 라이선스 고지. 두 번 누르면 메모장으로 열리게 .txt로 넣는다
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; DestName: "THIRD-PARTY-NOTICES.txt"; Flags: ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\{#Exe}"
Name: "{autodesktop}\{#Name}"; Filename: "{app}\{#Exe}"; Tasks: desktopicon

[Registry]
; 윈도우가 기억해 둔 옛 이름을 지워, 연결 프로그램 목록에 새 이름이 나오게 한다
Root: HKCU; Subkey: "Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache"; ValueType: none; ValueName: "{app}\{#Exe}.FriendlyAppName"; Flags: deletevalue dontcreatekey
Root: HKCU; Subkey: "Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache"; ValueType: none; ValueName: "{app}\{#Exe}.ApplicationCompany"; Flags: deletevalue dontcreatekey
; 탐색기 연결. 기본 앱으로 정하는 것은 윈도우가 막아 사용자가 직접 골라야 한다
Root: HKCU; Subkey: "Software\{#Id}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\{#Id}\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "{#Name}"
Root: HKCU; Subkey: "Software\{#Id}\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "{cm:AppDescription}"
Root: HKCU; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "{#Id}"; ValueData: "Software\{#Id}\Capabilities"; Flags: uninsdeletevalue

; 윈도우를 시작할 때 자동 실행. 플레이어의 설정에서 켜므로(Startup.cs) 설치할 때는 건드리지 않고, 제거할 때만 지운다
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "{#Id}"; Flags: uninsdeletevalue dontcreatekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: none; ValueName: "{#Id}"; Flags: uninsdeletevalue dontcreatekey

; 열기와 우클릭 메뉴로 고른 파일을 한 번에 받는다. 명령줄로 받으면 100개가 넘을 때 메뉴가 사라지거나 한 곡만 열린다
Root: HKCU; Subkey: "Software\Classes\CLSID\{{{#MenuClass}}"; ValueType: string; ValueData: "{#Name}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\CLSID\{{{#MenuClass}}\LocalServer32"; ValueType: string; ValueData: """{app}\{#Exe}"""

#sub Associate
  #define Ext Copy(Exts, 1, Pos(";", Exts) - 1)
  #expr Exts = Copy(Exts, Pos(";", Exts) + 1)
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}"; ValueType: string; ValueData: "{cm:FileType,{#Uppercase(Ext)}}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}\DefaultIcon"; ValueType: string; ValueData: "{app}\Assets\Icons\{#Ext}.ico"
; Player: 여러 곡을 골라도 열린다. DelegateExecute가 명령줄보다 먼저 쓰이고, 명령줄은 윈도우가 연결된 앱의 이름과 아이콘을 찾는 데 쓴다
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}\shell\open"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}\shell\open\command"; ValueType: string; ValueData: """{app}\{#Exe}"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}\shell\open\command"; ValueType: string; ValueName: "DelegateExecute"; ValueData: "{{{#MenuClass}}"
Root: HKCU; Subkey: "Software\Classes\.{#Ext}"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Classes\.{#Ext}\OpenWithProgids"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Classes\.{#Ext}\OpenWithProgids"; ValueType: string; ValueName: "{#Id}.{#Ext}"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\{#Id}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".{#Ext}"; ValueData: "{#Id}.{#Ext}"
; '새 앱으로 열 수 있습니다' 알림을 보였다는 윈도우의 기록
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\ApplicationAssociationToasts"; ValueType: none; ValueName: "{#Id}.{#Ext}_.{#Ext}"; Flags: uninsdeletevalue dontcreatekey
; 우클릭 메뉴. 기본 앱이 다른 플레이어여도 보인다. NeverDefault: 두 번 눌렀을 때의 동작은 건드리지 않는다
; 글자는 플레이어가 고른 언어로 바꿔 쓰므로(ExplorerMenu.cs), 업데이트할 때 덮어쓰지 않는다
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueData: "{cm:PlayHere}"; Flags: uninsdeletekey createvalueifdoesntexist
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\{#Exe}"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueName: "NeverDefault"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play\command"; ValueType: string; ValueName: "DelegateExecute"; ValueData: "{{{#MenuClass}}"
; 재생하지 않고 재생목록에 더하기만 하는 메뉴. 같은 COM 클래스가 이름(.Queue)으로 가린다 (ExplorerMenu.cs의 AddVerb)
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Queue"; ValueType: string; ValueData: "{cm:AddHere}"; Flags: uninsdeletekey createvalueifdoesntexist
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Queue"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\{#Exe}"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Queue"; ValueType: string; ValueName: "NeverDefault"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Queue"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Queue\command"; ValueType: string; ValueName: "DelegateExecute"; ValueData: "{{{#MenuClass}}"
#endsub

; src/MusicPlayer/Library/Track.cs의 Extensions와 같게 유지한다. 끝에도 ;를 붙인다
#define Exts "mp3;flac;m4a;aac;wav;wma;ogg;opus;"
#for {0; Len(Exts) > 0; 0} Associate

[InstallDelete]
; 1.0.42까지 설치하던 폴더. 지금 폴더와 따로라서 제거해도 남으므로 업데이트할 때 지운다.
; 사용자가 넣어 둔 파일까지 지우지 않게, 그때까지의 버전이 설치한 파일만 이름으로 골라 지우고 폴더는 비었을 때만 지운다.
#for {OldFiles = FileOpen(AddBackslash(SourcePath) + "old-files.txt"); !FileEof(OldFiles); 0} DeleteOldFile
#expr FileClose(OldFiles)
Type: dirifempty; Name: "{#OldDir}"; Check: HasOldDir

[UninstallDelete]
; 업데이트할 때 쓰는 중이라 다 지우지 못했으면 제거할 때 지운다
#for {OldFiles = FileOpen(AddBackslash(SourcePath) + "old-files.txt"); !FileEof(OldFiles); 0} DeleteOldFile
#expr FileClose(OldFiles)
Type: dirifempty; Name: "{#OldDir}"; Check: HasOldDir

[Run]
; 처음 설치할 때만. 윈도우 설정을 대신 조작하는 동안 플레이어가 앞을 가리지 않게 끝난 뒤에 켠다
Filename: "{app}\{#Exe}"; Parameters: "--link-files"; Description: "{cm:LinkFiles}"; Flags: postinstall skipifsilent unchecked; Check: IsNewInstall
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1';

var
  InstalledVersion: String;     // 이미 설치된 버전. 새로 설치하는 것이면 비어 있다
  InstalledDir: String;         // 이미 설치된 폴더. 새로 설치하거나 폴더가 없어졌으면 비어 있다
  OldDirFound: Boolean;         // 1.0.42까지 설치하던 폴더에 CMP가 남아 있다

function InitializeSetup(): Boolean;
begin
  if not RegQueryStringValue(HKCU, UninstallKey, 'DisplayVersion', InstalledVersion) then
    InstalledVersion := '';
  if not RegQueryStringValue(HKCU, UninstallKey, 'Inno Setup: App Path', InstalledDir) or not DirExists(InstalledDir) then
    InstalledDir := '';
  Result := True;
end;

// 1.0.42까지는 Id를 폴더 이름으로 썼다. 그 폴더는 따라가지 않고 새 이름의 폴더에 설치한다
function DefaultDir(Param: String): String;
begin
  if (InstalledDir <> '') and (CompareText(InstalledDir, ExpandConstant('{localappdata}\Programs\{#Id}')) <> 0) then
    Result := InstalledDir
  else
    Result := ExpandConstant('{localappdata}\Programs\{#Folder}');
end;

// 옛 폴더에 CMP가 설치되어 있는지. 지우는 동안 답이 달라지지 않게 설치를 시작할 때 한 번만 본다 (CurStepChanged)
function HasOldDir(): Boolean;
begin
  Result := OldDirFound;
end;

// 이름만 같은 다른 프로그램의 폴더이거나, 옛 폴더 안에 새로 설치하는 것이면 지우지 않는다
function FindOldDir(): Boolean;
var
  Dir: String;
begin
  Dir := ExpandConstant('{#OldDir}\');
  Result := FileExists(Dir + '{#Exe}') and FileExists(Dir + 'unins000.exe') and (Pos(Lowercase(Dir), Lowercase(ExpandConstant('{app}\'))) <> 1);
end;

function IsNewInstall(): Boolean;
begin
  Result := InstalledVersion = '';
end;

// ------------------------------------------------------------ 설치 전 화면 하나에 버전, 이용 조건, 바로 가기 선택을 모은다

function ReadText(Name: String): String;
var
  Bytes: AnsiString;
begin
  ExtractTemporaryFile(Name);
  LoadStringFromFile(ExpandConstant('{tmp}\') + Name, Bytes);
  Result := UTF8Decode(Bytes);
end;

function RtfText(Text: String): String;
var
  I, Code: Integer;
begin
  Result := '';
  for I := 1 to Length(Text) do
  begin
    Code := Ord(Text[I]);
    if (Text[I] = '\') or (Text[I] = '{') or (Text[I] = '}') then
      Result := Result + '\' + Text[I]
    else if Code < 128 then
      Result := Result + Text[I]
    else if Code < 32768 then
      Result := Result + '\u' + IntToStr(Code) + '?'
    else
      Result := Result + '\u' + IntToStr(Code - 65536) + '?';
  end;
end;

// '# '로 시작하는 줄은 굵은 제목이 되고, '@파일' 줄은 그 파일의 내용으로 바뀐다
function RtfLines(Text: String): String;
var
  Lines: TStringList;
  I: Integer;
  Line: String;
begin
  Result := '';
  Lines := TStringList.Create;
  Lines.Text := Text;
  for I := 0 to Lines.Count - 1 do
  begin
    Line := Trim(Lines[I]);
    if Copy(Line, 1, 1) = '@' then
      Result := Result + RtfLines(ReadText(Copy(Line, 2, Length(Line))))
    else if Copy(Line, 1, 2) = '# ' then
      Result := Result + '\b ' + RtfText(Copy(Line, 3, Length(Line))) + '\b0\par' + #13#10
    else
      Result := Result + RtfText(Line) + '\par' + #13#10;
  end;
  Lines.Free;
end;

var
  Terms: TRichEditViewer;
  Agree: TNewStaticText;

procedure InitializeWizard();
begin
  Terms := TRichEditViewer.Create(WizardForm);
  Terms.Parent := WizardForm.ReadyPage;
  Terms.ScrollBars := ssVertical;
  Terms.ReadOnly := True;
  Terms.UseRichEdit := True;
  Terms.RTFText := '{\rtf1\ansi\deff0{\fonttbl{\f0 ' + WizardForm.Font.Name + ';}}\f0\fs18 ' + RtfLines(ReadText('terms.' + ActiveLanguage() + '.txt')) + '}';
  Agree := TNewStaticText.Create(WizardForm);
  Agree.Parent := WizardForm.ReadyPage;
  Agree.AutoSize := False;
  Agree.WordWrap := True;
  WizardForm.TasksList.Parent := WizardForm.ReadyPage;
  WizardForm.FilenameLabel.Visible := False;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpSelectTasks)     // 할 일 목록은 설치 전 화면으로 옮겼다
    or ((PageID = wpSelectDir) and (InstalledDir <> ''));     // 업데이트로 폴더를 옮기면 옛 폴더에 파일이 남는다
end;

// 관리자 권한 없이 설치하므로 Program Files 같은 곳은 쓸 수 없다. 이미 있는 가장 가까운 폴더에 임시 폴더를 만들어 본다
function CanWrite(Dir: String): Boolean;
var
  Probe: String;
begin
  while (Dir <> '') and not DirExists(Dir) and (ExtractFileDir(Dir) <> Dir) do
    Dir := ExtractFileDir(Dir);
  Result := True;
  if (Dir = '') or not DirExists(Dir) then Exit;     // 잘못된 경로와 없는 드라이브는 Inno Setup이 알린다
  Probe := GenerateUniqueName(Dir, '.tmp');
  Result := CreateDir(Probe);
  if Result then RemoveDir(Probe);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := (CurPageID <> wpSelectDir) or CanWrite(WizardDirValue());
  if not Result then
    SuppressibleMsgBox(FmtMessage(CustomMessage('NoAccess'), [WizardDirValue()]), mbError, MB_OK, IDOK);
end;

procedure ShowReadyPage();
var
  Button: String;
  Page: TNewNotebookPage;
begin
  Page := WizardForm.ReadyPage;
  WizardForm.ReadyMemo.Visible := False;     // 폴더를 고른 뒤에는 Inno Setup이 다시 보이게 한다
  if IsNewInstall() then
    WizardForm.ReadyLabel.Caption := FmtMessage(CustomMessage('NewVersion'), ['{#AppVersion}'])
  else
  begin
    WizardForm.PageNameLabel.Caption := CustomMessage('UpdateTitle');
    WizardForm.ReadyLabel.Caption := FmtMessage(CustomMessage('Updating'), [InstalledVersion, '{#AppVersion}']);
    WizardForm.NextButton.Caption := CustomMessage('UpdateButton');
  end;
  WizardForm.AdjustLabelHeight(WizardForm.ReadyLabel);

  // 아래에서부터 쌓고, 남는 높이를 이용 조건에 준다
  WizardForm.TasksList.SetBounds(0, Page.Height - ScaleY(24), Page.Width, ScaleY(24));
  Button := WizardForm.NextButton.Caption;
  StringChangeEx(Button, '(&I)', '', True);
  StringChangeEx(Button, '(&U)', '', True);
  StringChangeEx(Button, '&', '', True);
  Agree.Caption := FmtMessage(CustomMessage('Agree'), [Button]);
  Agree.Width := Page.Width;
  WizardForm.AdjustLabelHeight(Agree);
  Agree.Top := WizardForm.TasksList.Top - Agree.Height - ScaleY(8);
  Terms.Top := WizardForm.ReadyLabel.Top + WizardForm.ReadyLabel.Height + ScaleY(8);
  Terms.Width := Page.Width;
  Terms.Height := Agree.Top - Terms.Top - ScaleY(8);
end;

procedure ShowFinishedPage();
var
  Hint: TNewStaticText;
  Text: String;
  Windows: TWindowsVersion;
begin
  GetWindowsVersionEx(Windows);
  if Windows.Build < 22000 then
  begin
    Text := WizardForm.FinishedLabel.Caption;
    StringChangeEx(Text, SetupMessage(msgClickFinish), CustomMessage('ClickFinish10'), True);
    WizardForm.FinishedLabel.Caption := Text;
  end;
  if not IsNewInstall() then
  begin
    WizardForm.FinishedHeadingLabel.Caption := CustomMessage('Updated');
    Exit;
  end;
  // 고를 것 바로 아래에 음악 파일 연결 안내를 붙인다
  WizardForm.RunList.Height := ScaleY(52);
  Hint := TNewStaticText.Create(WizardForm);
  Hint.Parent := WizardForm.FinishedPage;
  Hint.AutoSize := False;
  Hint.WordWrap := True;
  Hint.Caption := CustomMessage('LinkHint');
  Hint.Left := WizardForm.FinishedLabel.Left;
  Hint.Top := WizardForm.RunList.Top + WizardForm.RunList.Height + ScaleY(4);
  Hint.Width := WizardForm.FinishedLabel.Width;
  WizardForm.AdjustLabelHeight(Hint);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpReady then ShowReadyPage();
  if CurPageID = wpFinished then ShowFinishedPage();
end;

// 옛 폴더에 설치된 플레이어는 이번에 바꿀 파일을 쓰지 않아 저절로 찾지 못한다. 켜져 있으면 함께 닫게 한다
procedure RegisterExtraCloseApplicationsResources();
begin
  RegisterExtraCloseApplicationsResource(False, ExpandConstant('{localappdata}\Programs\{#Id}\{#Exe}'));
end;

// ------------------------------------------------------------ 제거

// Inno Setup의 제거 확인 창에는 체크박스를 넣을 수 없다. 윈도우에서 제거를 누르면 그 창이 나오지 않게 /SILENT로 실행하고,
// /ASK=1을 보고 체크박스가 있는 창(AskUninstall)을 대신 보여준다
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then OldDirFound := FindOldDir();
  if CurStep = ssPostInstall then
    RegWriteStringValue(HKCU, UninstallKey, 'UninstallString', '"' + ExpandConstant('{uninstallexe}') + '" /SILENT /ASK=1');
end;

// 설정, 재생목록, 곡 정보와 그 사본. 모두 AppSettings.PathOf가 정하는 폴더에 저장된다.
// 다른 프로그램이 같은 이름의 폴더를 쓸 수도 있으므로 CMP가 만드는 파일만 이름으로 골라 지우고, 폴더는 비었을 때만 지운다.
// .tmp와 .new는 쓰다가 만 것, .bak는 설정의 사본, .bad는 손상된 파일, .old는 백업을 가져오기 전의 파일 (AppSettings, SavedPlaylists, Backup)
procedure DeleteData(Dir: String);
var
  Names: TStringList;
  I: Integer;
begin
  Names := TStringList.Create();
  try
    Names.CommaText := 'settings.json,settings.json.tmp,settings.json.bad,settings.json.new,settings.json.old,' +
      'settings.json.bak,settings.json.bak.tmp,settings.json.bak.new,settings.json.bak.old,' +
      'playlists.json,playlists.json.tmp,playlists.json.bad,playlists.json.new,playlists.json.old,' +
      'songs.json,songs.json.tmp';
    for I := 0 to Names.Count - 1 do
      DeleteFile(Dir + '\' + Names[I]);
  finally
    Names.Free();
  end;
  RemoveDir(Dir);
end;

function HasData(Dir: String): Boolean;
begin
  Result := FileExists(Dir + '\settings.json') or FileExists(Dir + '\playlists.json') or FileExists(Dir + '\songs.json');
end;

// 윈도우가 이 폴더의 플레이어에 대해 따로 적어 둔 것을 지운다. 경로로 CMP의 것임을 알 수 있는 것만 지운다
procedure ForgetPlayer(Dir: String);
var
  Player, Key, Text: String;
  Keys: TArrayOfString;
  I: Integer;
begin
  Player := Dir + '\{#Exe}';
  // 이름과 회사
  Key := 'Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache';
  RegDeleteValue(HKCU, Key, Player + '.FriendlyAppName');
  RegDeleteValue(HKCU, Key, Player + '.ApplicationCompany');
  // 실행한 기록과 호환성 검사 결과
  Key := 'Software\Microsoft\Windows\CurrentVersion\Explorer\FeatureUsage';
  if RegGetSubkeyNames(HKCU, Key, Keys) then
    for I := 0 to GetArrayLength(Keys) - 1 do
      RegDeleteValue(HKCU, Key + '\' + Keys[I], Player);
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Search\JumplistData', Player);
  Key := 'Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store';
  RegDeleteValue(HKCU, Key, Player);
  RegDeleteValue(HKCU, Key, Dir + '\unins000.exe');
  // 시작 메뉴
  Key := 'Software\Microsoft\Windows\CurrentVersion\Start\TileProperties\W~' + Dir;
  RegDeleteKeyIncludingSubkeys(HKCU, Key + '\{#Exe}');
  RegDeleteKeyIfEmpty(HKCU, Key);
  // 소리 크기. 키 이름은 알 수 없고, 값에 드라이브 글자를 뺀 실행 파일의 경로가 들어 있다
  Key := 'Software\Microsoft\Internet Explorer\LowRegistry\Audio\PolicyConfig\PropertyStore';
  if RegGetSubkeyNames(HKCU, Key, Keys) then
    for I := 0 to GetArrayLength(Keys) - 1 do
      if RegQueryStringValue(HKCU, Key + '\' + Keys[I], '', Text) and (Pos(Lowercase(Copy(Player, 3, Length(Player)) + '%b'), Lowercase(Text)) > 0) then
        RegDeleteKeyIncludingSubkeys(HKCU, Key + '\' + Keys[I]);
end;

var
  DataDir, OldDataDir: String;
  DeletesData: Boolean;     // 설정과 재생목록도 지운다
  Removed: Boolean;         // 취소하지 않고 제거했다

function Asks(): Boolean;
begin
  Result := not UninstallSilent() or (ExpandConstant('{param:ASK|0}') = '1');
end;

// 제거할지 묻는다. 지울 설정이 있으면 함께 지울지도 고르게 한다
function AskUninstall(): Boolean;
var
  Form: TSetupForm;
  Question, Hint: TNewStaticText;
  Data: TNewCheckBox;
  Yes, No: TNewButton;
  Margin, Y: Integer;
begin
  Margin := ScaleX(20);
  Form := CreateCustomForm(ScaleX(380), ScaleY(150), False, False);
  try
    Form.Caption := FmtMessage(SetupMessage(msgUninstallAppFullTitle), ['{#Name}']);

    Question := TNewStaticText.Create(Form);
    Question.Parent := Form;
    Question.Caption := FmtMessage(SetupMessage(msgConfirmUninstall), ['{#Name}']);
    Question.Font.Size := 11;
    Question.Left := Margin;
    Question.Top := ScaleY(18);
    Y := Question.Top + Question.Height + ScaleY(16);

    Data := TNewCheckBox.Create(Form);
    Data.Parent := Form;
    Data.Caption := CustomMessage('AlsoDelete');
    Data.SetBounds(Margin, Y, Form.ClientWidth - 2 * Margin, ScaleY(20));
    Data.Visible := HasData(DataDir) or HasData(OldDataDir);
    if Data.Visible then Y := Data.Top + Data.Height + ScaleY(4);

    Hint := TNewStaticText.Create(Form);
    Hint.Parent := Form;
    Hint.Caption := CustomMessage('MusicStays');
    Hint.Left := Margin;
    if Data.Visible then Hint.Left := Margin + ScaleX(18);     // 체크박스의 글자에 맞춘다
    Hint.Top := Y;
    Y := Hint.Top + Hint.Height + ScaleY(22);

    No := TNewButton.Create(Form);
    No.Parent := Form;
    No.Caption := SetupMessage(msgButtonCancel);
    No.ModalResult := mrCancel;
    No.Cancel := True;
    Yes := TNewButton.Create(Form);
    Yes.Parent := Form;
    Yes.Caption := CustomMessage('UninstallButton');
    Yes.ModalResult := mrOk;
    Yes.Default := True;
    No.Width := Form.CalculateButtonWidth([Yes.Caption, No.Caption]);
    Yes.Width := No.Width;
    No.Height := ScaleY(25);
    Yes.Height := No.Height;
    No.Left := Form.ClientWidth - Margin - No.Width;
    Yes.Left := No.Left - ScaleX(8) - Yes.Width;
    No.Top := Y;
    Yes.Top := Y;
    Form.ClientHeight := Y + No.Height + ScaleY(16);

    Form.ActiveControl := Yes;
    Result := Form.ShowModal() = mrOk;
    DeletesData := Data.Visible and Data.Checked;
  finally
    Form.Free();
  end;
end;

// 켜진 채로 제거하면 파일이 남으므로 먼저 닫게 한다. 이름은 SingleInstance.cs의 Name과 같아야 한다
function InitializeUninstall(): Boolean;
begin
  DataDir := ExpandConstant('{localappdata}\{#Folder}');
  OldDataDir := ExpandConstant('{localappdata}\{#Id}');     // 1.0.42까지 쓰던 곳. 남아 있으면 다시 설치했을 때 읽는다
  Result := True;
  while Result and CheckForMutexes('{#Id}') do
    Result := SuppressibleMsgBox(CustomMessage('StillRunning'), mbError, MB_OKCANCEL, IDCANCEL) = IDOK;
  if Result and Asks() then Result := AskUninstall();
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    Removed := True;
    ForgetPlayer(ExpandConstant('{app}'));
    ForgetPlayer(ExpandConstant('{#OldDir}'));
    // 탐색기가 우클릭 메뉴의 COM 클래스를 확인한 기록
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Cached', '{{#MenuClass}} {7F9185B0-CB92-43C5-80A9-92277A4F7B54} 0xFFFF');
    if DeletesData then
    begin
      DeleteData(DataDir);
      DeleteData(OldDataDir);
    end;
  end;
  // /SILENT에서는 다 지웠다는 안내도 나오지 않는다
  if (CurUninstallStep = usDone) and UninstallSilent() and Asks() then
    MsgBox(FmtMessage(SetupMessage(msgUninstalledAll), ['{#Name}']), mbInformation, MB_OK);
end;

// 제거 프로그램은 임시 폴더에 만든 자기 사본(5MB)으로 돌아가고, 그 사본은 끝난 뒤에도 남는다. 켜져 있는 동안은 지울 수 없으므로
// 조금 뒤에 지우게 맡긴다. 그때도 지우지 못하면 그대로 두어, 다음에 Inno Setup이 알아서 지우게 한다
procedure DeinitializeUninstall();
var
  Dir, Me: String;
  Code: Integer;
begin
  Me := ParamStr(0);
  Dir := ExtractFileDir(Me);
  if not Removed or (CompareText(ExtractFileName(Me), '_unins.tmp') <> 0) then Exit;
  Exec(ExpandConstant('{cmd}'), Format('/d /c ping -n 3 127.0.0.1 >nul & del /f /q "%s" & if not exist "%s" (del /f /q "%s\_unins-done.tmp" & rd "%s")', [Me, Me, Dir, Dir]),
    ExpandConstant('{sys}'), SW_HIDE, ewNoWait, Code);
end;
