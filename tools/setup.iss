; 설치 파일 하나로 새로 설치하거나 이미 설치된 것을 업데이트한다. build-setup.ps1이 불러 쓴다.
; 받는 값: AppVersion(버전), Source(배포용 빌드 폴더), Output(설치 파일을 만들 폴더)

; 레지스트리, 설치 폴더, 설정 폴더에 쓰는 내부 이름. 바꾸면 기존 설정과 파일 연결이 끊긴다
#ifndef Id
  #define Id "MusicPlayerPC"
#endif
#ifndef AppGuid
  #define AppGuid "34714D73-94EF-4347-8BC8-F01D6026454C"
#endif
; 우클릭 메뉴가 부르는 COM 클래스. ExplorerMenu.cs의 ClassId와 같아야 한다
#ifndef MenuClass
  #define MenuClass "8DEFC524-D33C-46B7-A487-52C45321F43E"
#endif
; 화면에 보이는 이름 (Code-review's Music Player). FileLinks.cs의 AppName과 같아야 한다
#define Name "CMP"
; 1.0.36까지 쓰던 이름
#define OldName "Music Player"
#define Exe "MusicPlayer.exe"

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
DefaultDirName={localappdata}\Programs\{#Id}
DisableDirPage=yes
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
WizardStyle=modern
; 묻지 않고 윈도우 언어로 나온다. 맞는 언어가 없으면 [Languages]의 첫 번째
ShowLanguageDialog=no
UsePreviousLanguage=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"

[CustomMessages]
en.AppDescription=Music player
ko.AppDescription=음악 플레이어
ja.AppDescription=音楽プレーヤー
en.FileType=%1 file
ko.FileType=%1 파일
ja.FileType=%1 ファイル
en.PlayHere=Play with {#Name}
ko.PlayHere={#Name}에서 재생
ja.PlayHere={#Name} で再生
en.LinkFiles=Open all music files with {#Name} (takes about 10 seconds)
ko.LinkFiles=음악 파일을 모두 {#Name}로 열기 (10초쯤 걸립니다)
ja.LinkFiles=すべての音楽ファイルを {#Name} で開く (10秒ほどかかります)
en.Updating=Update:
ko.Updating=업데이트:
ja.Updating=アップデート:
en.KeepsSettings=Your settings and playlist will be kept.
ko.KeepsSettings=설정과 재생목록은 그대로 유지됩니다.
ja.KeepsSettings=設定と再生リストはそのまま残ります。
en.Installing=New installation:
ko.Installing=새로 설치:
ja.Installing=新規インストール:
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

; 우클릭 메뉴로 고른 파일을 한 번에 받는다. 명령줄로 받으면 100개가 넘을 때 메뉴가 사라진다
Root: HKCU; Subkey: "Software\Classes\CLSID\{{{#MenuClass}}"; ValueType: string; ValueData: "{#Name}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\CLSID\{{{#MenuClass}}\LocalServer32"; ValueType: string; ValueData: """{app}\{#Exe}"""

#sub Associate
  #define Ext Copy(Exts, 1, Pos(";", Exts) - 1)
  #expr Exts = Copy(Exts, Pos(";", Exts) + 1)
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}"; ValueType: string; ValueData: "{cm:FileType,{#Uppercase(Ext)}}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}\DefaultIcon"; ValueType: string; ValueData: "{app}\Assets\Icons\{#Ext}.ico"
; Player: 여러 곡을 골라도 열린다 (윈도우 제한으로 100개까지)
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}\shell\open"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"
Root: HKCU; Subkey: "Software\Classes\{#Id}.{#Ext}\shell\open\command"; ValueType: string; ValueData: """{app}\{#Exe}"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\.{#Ext}\OpenWithProgids"; ValueType: string; ValueName: "{#Id}.{#Ext}"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\{#Id}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".{#Ext}"; ValueData: "{#Id}.{#Ext}"
; 우클릭 메뉴. 기본 앱이 다른 플레이어여도 보인다. NeverDefault: 두 번 눌렀을 때의 동작은 건드리지 않는다
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell"; Flags: uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueData: "{cm:PlayHere}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\{#Exe}"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueName: "NeverDefault"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Player"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\.{#Ext}\shell\{#Id}.Play\command"; ValueType: string; ValueName: "DelegateExecute"; ValueData: "{{{#MenuClass}}"
#endsub

; src/MusicPlayer/Library/Track.cs의 Extensions와 같게 유지한다. 끝에도 ;를 붙인다
#define Exts "mp3;flac;m4a;aac;wav;wma;ogg;opus;"
#for {0; Len(Exts) > 0; 0} Associate

[Run]
; 처음 설치할 때만. 윈도우 설정을 대신 조작하는 동안 플레이어가 앞을 가리지 않게 끝난 뒤에 켠다
Filename: "{app}\{#Exe}"; Parameters: "--link-files"; Description: "{cm:LinkFiles}"; Flags: postinstall skipifsilent; Check: IsNewInstall
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  InstalledVersion: String;     // 이미 설치된 버전. 새로 설치하는 것이면 비어 있다

function InitializeSetup(): Boolean;
begin
  if not RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1', 'DisplayVersion', InstalledVersion) then
    InstalledVersion := '';
  Result := True;
end;

function IsNewInstall(): Boolean;
begin
  Result := InstalledVersion = '';
end;

// 설치 직전 화면에 새로 설치인지 업데이트인지 보여준다
function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  if not IsNewInstall() then
    Result := CustomMessage('Updating') + NewLine + Space + InstalledVersion + ' → {#AppVersion}' + NewLine + Space + CustomMessage('KeepsSettings')
  else
    Result := CustomMessage('Installing') + NewLine + Space + '{#AppVersion}';
  if MemoTasksInfo <> '' then
    Result := Result + NewLine + NewLine + MemoTasksInfo;
end;

// 켜진 채로 제거하면 파일이 남으므로 먼저 닫게 한다. 이름은 SingleInstance.cs의 Name과 같아야 한다
function InitializeUninstall(): Boolean;
begin
  Result := True;
  while Result and CheckForMutexes('{#Id}') do
    Result := SuppressibleMsgBox(CustomMessage('StillRunning'), mbError, MB_OKCANCEL, IDCANCEL) = IDOK;
end;