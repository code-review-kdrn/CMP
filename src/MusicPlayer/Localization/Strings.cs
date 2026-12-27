namespace MusicPlayer.Localization;

/// <summary>
/// 화면에 나오는 모든 글자. 읽을 때마다 지금 언어(<see cref="Languages.Current"/>)로 나온다.
/// 언어를 늘리려면 <see cref="Languages"/>에 추가하고 In에 자리를 하나 더 만든다. 빠뜨린 번역은 빌드 오류로 드러난다.
/// 값을 담아 두면 언어가 바뀌어도 그대로이므로, 담아 둔 곳은 Languages.Changed를 받아 다시 읽는다.
/// </summary>
public static class Strings
{
    private static string In(string ko, string en, string ja) =>
        Languages.Current == Languages.Korean ? ko : Languages.Current == Languages.Japanese ? ja : en;

    // ------------------------------------------------------------ 창과 알림

    public static string Settings => In("설정", "Settings", "設定");
    public static string Playlist => In("재생목록", "Playlist", "再生リスト");
    public static string PlaylistWidth => In("재생목록 너비 조절", "Resize playlist", "再生リストの幅を調整");
    public static string ToFullWindow => In("큰 창으로", "Full window", "大きいウィンドウへ");
    public static string ToMiniWindow => In("납작한 창으로", "Mini window", "ミニウィンドウへ");
    public static string Adding => In("추가하는 중…", "Adding…", "追加中…");
    public static string Added(int count) => In($"{count}곡을 추가했습니다", $"Added {Songs(count)}", $"{count}曲を追加しました");
    public static string Working => In("백그라운드 작업 중", "Working in the background", "バックグラウンドで処理中");
    public static string NothingAdded => In("새로 추가할 음악 파일이 없습니다", "No new music files to add", "新しく追加できる音楽ファイルがありません");
    public static string CannotAdd(string reason) => In($"추가할 수 없습니다: {reason}", $"Couldn't add: {reason}", $"追加できません: {reason}");
    public static string NoLyricsNotice => In("가사가 없는 곡입니다", "This song has no lyrics", "歌詞のない曲です");

    // ------------------------------------------------------------ 재생 화면

    public static string NothingToPlay => In("재생할 곡이 없습니다", "Nothing to play", "再生する曲がありません");
    public static string DropIntoWindow => In("음악 파일이나 폴더를 창에 끌어다 놓으세요", "Drop music files or folders into the window", "音楽ファイルやフォルダーをウィンドウにドロップしてください");
    public static string CannotPlay(string reason) => In($"재생할 수 없습니다: {reason}", $"Couldn't play: {reason}", $"再生できません: {reason}");
    public static string BrokenOgg => In("OGG 파일이 깨졌습니다", "The OGG file is damaged", "OGG ファイルが壊れています");
    public static string UnknownOgg => In("Vorbis나 Opus로 된 OGG 파일이 아닙니다", "The OGG file isn't Vorbis or Opus", "Vorbis または Opus の OGG ファイルではありません");
    // 재생하거나 추가하지 못한 까닭 (Reasons.cs)
    public static string FileMissing => In("파일을 찾을 수 없습니다", "The file can't be found", "ファイルが見つかりません");
    public static string FileInUse => In("다른 프로그램이 파일을 쓰고 있습니다", "Another program is using the file", "ほかのプログラムがファイルを使用しています");
    public static string AccessDenied => In("파일을 열 권한이 없습니다", "You don't have permission to open the file", "ファイルを開く権限がありません");
    public static string UnsupportedFile => In("파일이 깨졌거나 지원하지 않는 형식입니다", "The file is damaged or in an unsupported format", "ファイルが壊れているか、対応していない形式です");
    public static string NoOutputDevice => In("소리를 낼 장치가 없습니다", "No audio output device was found", "音声の出力デバイスがありません");
    public static string OutputDeviceFailed => In("출력 장치를 쓸 수 없습니다", "The audio output device can't be used", "音声の出力デバイスを使用できません");
    public static string UnknownError(string code) => In($"알 수 없는 오류 ({code})", $"Unknown error ({code})", $"不明なエラー ({code})");
    public static string SeekPosition => In("재생 위치", "Playback position", "再生位置");
    public static string ShowElapsed => In("지난 시간 보기", "Show elapsed time", "経過時間を表示");
    public static string ShowRemaining => In("남은 시간 보기", "Show remaining time", "残り時間を表示");
    public static string Volume => In("음량", "Volume", "音量");
    public static string Mute => In("음소거", "Mute", "ミュート");
    public static string Unmute => In("음소거 해제", "Unmute", "ミュート解除");
    public static string Play => In("재생", "Play", "再生");
    public static string Pause => In("일시정지", "Pause", "一時停止");
    public static string PreviousTrack => In("이전 곡", "Previous", "前の曲");
    public static string NextTrack => In("다음 곡", "Next", "次の曲");
    public static string Shuffle => In("셔플", "Shuffle", "シャッフル");
    public static string ShuffleOn => In("셔플 켜짐", "Shuffle on", "シャッフル オン");
    public static string ShuffleOff => In("셔플 꺼짐", "Shuffle off", "シャッフル オフ");
    public static string RepeatAll => In("전체 반복", "Repeat all", "全曲リピート");
    public static string RepeatOne => In("한 곡 반복", "Repeat one", "1曲リピート");
    public static string RepeatOff => In("반복 꺼짐", "Repeat off", "リピート オフ");
    public static string Lyrics => In("가사", "Lyrics", "歌詞");
    public static string ShowLyrics => In("가사 보기", "Show lyrics", "歌詞を表示");
    public static string HideLyrics => In("가사 닫기", "Hide lyrics", "歌詞を閉じる");
    public static string AutoScroll => In("자동 스크롤", "Auto-scroll", "自動スクロール");
    public static string AutoScrollHint => In("곡이 흐르는 만큼 가사를 저절로 넘깁니다", "Scrolls the lyrics along with the song", "曲の進みに合わせて歌詞を自動で送ります");
    public static string NoLyrics => In("가사 없음", "No lyrics", "歌詞なし");

    // ------------------------------------------------------------ 재생목록

    public static string SearchPlaylist => In("재생목록 검색", "Search playlist", "再生リストを検索");
    public static string SortAgain => In("설정기준으로 재정렬", "Sort again using your settings", "設定の順番で並べ替え");
    public static string NoMatch => In("찾는 곡이 없습니다", "No matching songs", "一致する曲がありません");
    public static string DropHere => In("음악 파일이나 폴더를 여기로 끌어다 놓으세요", "Drop music files or folders here", "音楽ファイルやフォルダーをここにドロップしてください");
    public static string PlaylistSongs => In("재생목록 곡", "Playlist songs", "再生リストの曲");
    public static string AddToPlaylist => In("재생목록에 추가", "Add to playlist", "再生リストに追加");
    public static string InsertTop => In("맨 위에 넣기", "Add to top", "一番上に追加");
    public static string InsertBottom => In("맨 아래에 넣기", "Add to bottom", "一番下に追加");
    public static string InsertHere => In("여기에 넣기", "Add here", "ここに追加");
    public static string PlayNext => In("다음 재생곡으로 예약", "Play next", "次に再生");
    public static string CancelPlayNext => In("다음 재생곡 예약 취소", "Cancel play next", "「次に再生」を取り消す");
    public static string RemoveFromList => In("목록에서 삭제", "Remove from list", "リストから削除");
    public static string RemoveSongs(int count) => In($"{count}곡 목록에서 삭제", $"Remove {Songs(count)} from list", $"{count}曲をリストから削除");
    public static string ClearPlaylist => In("재생목록 비우기", "Clear playlist", "再生リストを空にする");
    public static string ClearQuestion => In("재생목록을 비울까요?", "Clear the playlist?", "再生リストを空にしますか？");
    public static string FilesStay => In("음악 파일은 지워지지 않습니다", "Your music files won't be deleted", "音楽ファイルは削除されません");
    public static string Clear => In("비우기", "Clear", "空にする");
    public static string MissingQuestion(int count) => In(
        $"{count}곡의 파일이 기존 경로에 없습니다. 재생목록에서 지울까요?",
        $"{Songs(count)} can't be found in the original location. Remove from the playlist?",
        $"{count}曲のファイルが元の場所に見つかりません。再生リストから削除しますか？");
    public static string AndMore(string first, int more) => more == 0 ? first : In($"{first} 외 {more}곡", $"{first} and {more} more", $"{first} ほか{more}曲");
    public static string RemoveMissing => In("지우기", "Remove", "削除");
    public static string KeepMissing => In("그대로 두기", "Keep", "残す");
    public static string SongCount(int count) => In($"{count}곡", Songs(count), $"{count}曲");
    public static string TotalSongs(int count) => In($"총 {count}곡", Songs(count), $"全{count}曲");
    public static string UnknownArtist => In("알 수 없는 아티스트", "Unknown artist", "不明なアーティスト");

    // ------------------------------------------------------------ 파일 정보

    public static string CannotRead => In("파일을 읽을 수 없습니다", "Couldn't read the file", "ファイルを読み取れません");
    public static string Format => In("형식", "Format", "形式");
    public static string Length => In("길이", "Length", "長さ");
    public static string Quality => In("음질", "Quality", "音質");
    public static string Bitrate => In("비트레이트", "Bitrate", "ビットレート");
    public static string Size => In("크기", "Size", "サイズ");
    public static string Lossless => In("무손실", "Lossless", "ロスレス");
    public static string Lossy => In("손실 압축", "Lossy", "非可逆圧縮");
    public static string Bits(int bits) => In($"{bits}비트", $"{bits}-bit", $"{bits}ビット");
    public static string Mono => In("모노", "Mono", "モノラル");
    public static string Stereo => In("스테레오", "Stereo", "ステレオ");
    public static string Channels(int count) => In($"{count}채널", $"{count} channels", $"{count}チャンネル");
    public static string Unknown => In("알 수 없음", "Unknown", "不明");

    // ------------------------------------------------------------ 설정 창

    public static string SettingsPages => In("설정 종류", "Settings categories", "設定の種類");
    public static string Reset => In("기본값으로", "Reset", "既定値に戻す");
    public static string ResetHint => In("이 화면의 설정만 처음 상태로 되돌립니다", "Resets only the settings on this page", "この画面の設定だけを初期状態に戻します");

    public static string Appearance => In("모양", "Appearance", "外観");
    public static string Window => In("창", "Window", "ウィンドウ");
    public static string Transparency => In("투명도", "Transparency", "透明度");
    public static string TransparencyHint => In("높을수록 뒤가 잘 보입니다", "Higher values show more of what's behind", "高いほど後ろがよく見えます");
    public static string Dim => In("배경 어둡게", "Darken background", "背景を暗くする");
    public static string Blur => In("뒤 배경 흐리게", "Blur background", "背景をぼかす");
    public static string GlassColor => In("유리 색", "Glass color", "ガラスの色");
    public static string TintStrength => In("색 농도", "Tint strength", "色の濃さ");
    public static string Rim => In("테두리 광택", "Edge shine", "縁の光沢");
    public static string FromArt => In("앨범아트 색상", "Album art colors", "アルバムアートの色");
    public static string Spectrum => In("스펙트럼", "Spectrum", "スペクトラム");
    public static string SpectrumColor => In("스펙트럼 색", "Spectrum colors", "スペクトラムの色");
    public static string MaxQuality => In("최대 퀄리티", "Maximum quality", "最高品質");
    public static string MaxQualityHint => In("끄면 빛과 반사를 빼고 덜 자주 움직여, 느린 PC에서 더 가볍습니다",
        "When off, hides the glow and reflection and moves less often to run lighter on slower PCs",
        "オフにすると、光と反射をなくして動きを減らし、遅い PC でも軽くなります");
    public static string TextSize => In("글자 크기", "Text size", "文字サイズ");
    public static string Small => In("작게", "Small", "小");
    public static string Medium => In("보통", "Medium", "中");
    public static string Large => In("크게", "Large", "大");
    public static string PlaylistSection => In("플레이리스트", "Playlist", "再生リスト");
    public static string ShowListArt => In("앨범아트 표시", "Show album art", "アルバムアートを表示");
    public static string ShowListArtHint => In("끄면 앨범아트를 읽지 않고 빈 앨범아트 아이콘으로 보여줍니다",
        "When off, album art isn't loaded and every song shows a blank cover icon", "オフにすると、アルバムアートを読み込まず、空のアイコンで表示します");
    public static string SmoothScroll => In("스크롤 애니메이션", "Scroll animation", "スクロールアニメーション");
    public static string SmoothScrollHint => In("끄면 곡이 바뀔 때 스르륵 넘어가지 않고 바로 그 곡을 보여줍니다",
        "When off, the list jumps straight to the new song instead of gliding to it", "オフにすると、曲が変わったときに滑らかに動かず、すぐにその曲を表示します");
    public static string SortBy => In("정렬 기준", "Sort by", "並べ替えの基準");
    public static string SortByHint => In("바꾸면 바로 정렬합니다. 나중에 추가한 곡은 검색창 옆 버튼으로 다시 정렬합니다",
        "Changing this sorts the list right away. Use the button next to the search box to sort songs added later",
        "変更するとすぐに並べ替えます。後から追加した曲は、検索欄の横のボタンで並べ替えられます");
    public static string ArtistName => In("가수명", "Artist", "アーティスト名");
    public static string SongTitle => In("곡명", "Title", "曲名");
    public static string SortDirection => In("정렬 방향", "Sort order", "並べ替えの方向");
    public static string Ascending => In("오름차순", "Ascending", "昇順");
    public static string Descending => In("내림차순", "Descending", "降順");

    public static string Playback => In("재생", "Playback", "再生");
    public static string Sound => In("소리", "Sound", "サウンド");
    public static string Fade => In("소리 페이드", "Fade sound", "フェード");
    public static string FadeHint => In("재생, 일시정지, 이전 곡, 다음 곡을 누르면 0.5초 동안 소리가 서서히 바뀝니다",
        "Play, pause, previous and next change the sound gradually over 0.5 seconds", "再生、一時停止、前の曲、次の曲を押すと、0.5秒かけて音が徐々に変わります");

    public static string Shortcuts => In("단축키", "Shortcuts", "ショートカット");
    public static string PlayPause => In("재생 / 일시정지", "Play / Pause", "再生 / 一時停止");
    public static string PlaySelected => In("고른 곡 재생", "Play selected song", "選んだ曲を再生");
    public static string PlaySelectedHint => In("재생목록에서 고른 곡을 재생합니다", "Plays the song selected in the playlist", "再生リストで選んだ曲を再生します");
    public static string Forward => In("5초 앞으로", "Forward 5 seconds", "5秒進む");
    public static string Back => In("5초 뒤로", "Back 5 seconds", "5秒戻る");
    public static string VolumeUp => In("음량 올리기", "Volume up", "音量を上げる");
    public static string VolumeDown => In("음량 내리기", "Volume down", "音量を下げる");
    public static string PlayOrder => In("재생 순서", "Play order", "再生順");
    public static string InOrder => In("순서대로", "In order", "順番どおり");
    public static string InOrderHint => In("셔플을 끕니다. 반복은 그대로 둡니다", "Turns shuffle off. Repeat stays as it is", "シャッフルをオフにします。リピートはそのままです");
    public static string ShuffleHint => In("모든 곡을 한 번씩 섞어서 재생합니다", "Plays every song once in random order", "すべての曲をランダムな順に1回ずつ再生します");
    public static string ChangeRepeat => In("반복 바꾸기", "Change repeat", "リピートの切り替え");
    public static string ChangeRepeatHint => In("끔 → 전체 → 한 곡", "Off → All → One", "オフ → 全曲 → 1曲");
    public static string Screen => In("화면", "View", "表示");
    public static string LyricsHint => In("가사가 들어 있는 곡에서 여닫습니다. 납작한 창에서는 쓸 수 없습니다",
        "Opens and closes lyrics for songs that have them. Not available in the mini window", "歌詞が入っている曲で開閉します。ミニウィンドウでは使えません");
    public static string NoShortcut => In("없음", "None", "なし");
    public static string PressKey => In("키를 누르세요…", "Press a key…", "キー入力待ち…");
    public static string ClearShortcut => In("단축키 없애기", "Clear shortcut", "ショートカットを解除");
    public static string ClearShortcutOf(string label) => In($"{label} 단축키 없애기", $"Clear shortcut for {label}", $"{label}のショートカットを解除");
    public static string NumberPad(string key) => In($"숫자패드 {key}", $"Num {key}", $"テンキー {key}");

    public static string Behavior => In("동작", "Behavior", "動作");
    public static string AlwaysOnTop => In("항상 위에 표시", "Always on top", "常に手前に表示");

    public static string Program => In("프로그램", "Program", "プログラム");
    // 읽을 수 없는 언어로 되어 있어도 찾을 수 있게 영어를 함께 적는다
    public static string Language => In("언어 (Language)", "Language", "言語 (Language)");
    public static string DisplayLanguage => In("표시 언어", "Display language", "表示言語");
    public static string SystemLanguage => In("윈도우 언어 따르기", "Same as Windows", "Windows の言語に合わせる");
    public static string FileLinks => In("탐색기 연결", "File associations", "ファイルの関連付け");
    public static string OpenMusicFiles => In("음악 파일을 이 플레이어로 열기", "Open music files with this player", "音楽ファイルをこのプレーヤーで開く");
    public static string OpenMusicFilesHint => In("윈도우 설정이 열려 저절로 바뀝니다. 끝날 때까지 마우스와 키보드를 쓰지 마세요",
        "Windows Settings opens and changes on its own. Don't use the mouse or keyboard until it finishes", "Windows の設定が開き、自動で変更されます。終わるまでマウスとキーボードを使わないでください");
    // 탐색기 우클릭 메뉴. 설치할 때 쓰는 글자(tools/setup.iss의 PlayHere)와 같게 유지한다
    public static string PlayHere => In("CMP에서 재생", "Play with CMP", "CMP で再生");
    public static string AfterInstall => In("설치한 뒤 쓸 수 있습니다", "Available after installation", "インストール後に使えます");
    public static string Linked => In("연결됨", "Linked", "設定済み");
    public static string LinkAll => In("모두 연결", "Link all", "すべて設定");
    public static string Link => In("연결", "Link", "設定");
    public static string LinkFailed => In("자동으로 바꾸지 못했습니다", "Couldn't change it automatically", "自動で変更できませんでした");
    public static string LinkedCount(int all, int linked) => In($"{all}개 중 {linked}개", $"{linked} of {all}", $"{all}個中 {linked}個");
    public static string LinksLeft(string formats) => In(
        $"자동으로 바꾸지 못한 형식이 있습니다: {formats}\n\n열려 있는 윈도우 설정에서 형식마다 CMP를 골라 주세요.",
        $"Some formats couldn't be changed automatically: {formats}\n\nIn the Windows Settings window that is open, choose CMP for each format.",
        $"自動で変更できなかった形式があります: {formats}\n\n開いている Windows の設定で、形式ごとに CMP を選んでください。");
    public static string About => In("정보", "About", "情報");
    public static string Version => In("버전", "Version", "バージョン");
    public static string UpdateAvailable => In("업데이트 가능", "Update available", "アップデートあり");

    // ------------------------------------------------------------ 색 이름

    public static string BlueGray => In("푸른 회색", "Blue gray", "ブルーグレー");
    public static string Sunset => In("노을", "Sunset", "夕焼け");
    public static string Forest => In("숲", "Forest", "森");
    public static string Ink => In("먹색", "Ink", "墨色");
    public static string BlueSunset => In("푸른 노을", "Blue sunset", "青い夕焼け");
    public static string Aurora => In("오로라", "Aurora", "オーロラ");
    public static string Ocean => In("바다", "Ocean", "海");
    public static string Flame => In("불꽃", "Flame", "炎");
    public static string CherryBlossom => In("벚꽃", "Cherry blossom", "桜");
    public static string Rainbow => In("무지개", "Rainbow", "虹");
    public static string WhiteLight => In("흰빛", "White light", "白い光");

    private static string Songs(int count) => count == 1 ? "1 song" : $"{count} songs";
}
