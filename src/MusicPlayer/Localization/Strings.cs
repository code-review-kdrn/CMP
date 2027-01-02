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

    /// <summary>다른 문장을 이어 붙일 수 있게 끝에 마침표를 찍는다. 한 문장만 보여주는 글에는 마침표를 찍지 않고, 두 문장부터는 모두 찍는다.</summary>
    public static string Ended(string sentence) => sentence[^1] is '.' or '。' ? sentence : sentence + In(".", ".", "。");

    // ------------------------------------------------------------ 창과 알림

    public static string Settings => In("설정", "Settings", "設定");
    public static string Playlist => In("재생목록", "Playlist", "再生リスト");
    public static string PlaylistWidth => In("재생목록 너비 조절", "Resize playlist", "再生リストの幅を調整");
    public static string ToFullWindow => In("큰 창으로", "Full window", "大きいウィンドウへ");
    public static string ToMiniWindow => In("납작한 창으로", "Mini window", "ミニウィンドウへ");
    public static string Adding => In("추가하는 중…", "Adding…", "追加中…");
    public static string Added(int count) => In($"{count}곡을 추가했습니다", $"Added {Songs(count)}", $"{count}曲を追加しました");
    public static string AddedExceptKnown(int count) => In($"{count}곡을 추가했습니다.\n이미 재생목록에 있는 곡은 추가되지 않았습니다.",
        $"Added {Songs(count)}.\nSongs already in the playlist were not added.", $"{count}曲を追加しました。\nすでに再生リストにある曲は追加されませんでした。");
    public static string AlreadyInPlaylist => In("이미 재생목록에 있는 곡입니다", "Already in the playlist", "すでに再生リストにある曲です");
    public static string Working => In("백그라운드 작업 중", "Working in the background", "バックグラウンドで処理中");
    public static string Add => In("추가", "Add", "追加");
    public static string NothingAdded => In("새로 추가할 음악 파일이 없습니다", "No new music files to add", "新しく追加できる音楽ファイルがありません");
    public static string CannotAdd(string reason) => In($"추가할 수 없습니다: {reason}", $"Couldn't add: {reason}", $"追加できません: {reason}");
    public static string NoLyricsNotice => In("가사가 없는 곡입니다", "This song has no lyrics", "歌詞のない曲です");
    public static string MetadataRenewed => In("메타데이터 변경이 감지되어 반영되었습니다", "Metadata changes were detected and applied", "メタデータの変更を検出し、反映しました");

    // ------------------------------------------------------------ 재생 화면

    public static string NothingToPlay => In("재생할 곡이 없습니다", "Nothing to play", "再生する曲がありません");
    public static string DropIntoWindow => In("음악 파일이나 폴더를 창에 끌어다 놓으세요", "Drop music files or folders into the window", "音楽ファイルやフォルダーをウィンドウにドロップしてください");
    public static string CannotPlay(string reason) => In($"재생할 수 없습니다: {reason}", $"Couldn't play: {reason}", $"再生できません: {reason}");
    public static string BrokenOgg => In("OGG 파일이 손상되었습니다", "The OGG file is damaged", "OGG ファイルが破損しています");
    public static string UnknownOgg => In("Vorbis나 Opus로 된 OGG 파일이 아닙니다", "The OGG file isn't Vorbis or Opus", "Vorbis または Opus の OGG ファイルではありません");
    // 재생, 추가, 저장, 백업을 하지 못한 까닭 (Reasons.cs)
    public static string FileMissing => In("파일을 찾을 수 없습니다", "The file can't be found", "ファイルが見つかりません");
    public static string FileInUse => In("다른 프로그램이 파일을 쓰고 있습니다", "Another program is using the file", "ほかのプログラムがファイルを使用しています");
    public static string AccessDenied => In("파일을 열 권한이 없습니다", "You don't have permission to open the file", "ファイルを開く権限がありません");
    public static string DiskFull => In("디스크에 빈 공간이 없습니다", "The disk is full", "ディスクに空き容量がありません");
    public static string UnsupportedFile => In("파일이 손상되었거나 지원하지 않는 형식입니다", "The file is damaged or in an unsupported format", "ファイルが破損しているか、対応していない形式です");
    public static string NoOutputDevice => In("소리를 낼 장치가 없습니다", "No audio output device was found", "音声の出力デバイスがありません");
    public static string OutputDeviceFailed => In("출력 장치를 쓸 수 없습니다", "The audio output device can't be used", "音声の出力デバイスを使用できません");
    public static string OutputDeviceInUse => In("다른 프로그램이 출력 장치를 쓰고 있습니다", "Another program is using the audio output device", "ほかのプログラムが音声の出力デバイスを使用しています");
    public static string ExclusiveNotAllowed => In("윈도우에서 이 장치의 독점 모드가 꺼져 있습니다", "Exclusive mode is turned off for this device in Windows", "Windows でこのデバイスの排他モードがオフになっています");
    public static string UnsupportedByDevice => In("출력 장치가 이 곡의 형식을 지원하지 않습니다", "The audio output device doesn't support this song's format", "出力デバイスがこの曲の形式に対応していません");
    public static string SharedInstead(string reason) => In($"공유 모드로 재생합니다: {reason}", $"Playing in shared mode: {reason}", $"共有モードで再生します: {reason}");
    public static string CannotSaveState(string reason) => In($"설정과 재생목록을 저장할 수 없습니다: {reason}", $"Couldn't save your settings and playlist: {reason}", $"設定と再生リストを保存できません: {reason}");
    public static string SettingsUnread => In("켤 때 설정 파일을 읽지 못했습니다. CMP를 다시 켜면 다시 읽습니다.", "The settings file couldn't be read at startup. Restart CMP to read it again.",
        "起動時に設定ファイルを読み取れませんでした。CMP を再起動すると読み直します。");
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
    public static string SortAgain => In("설정 기준으로 재정렬", "Sort again using your settings", "設定の順番で並べ替え");
    public static string ReadingAlbums => In("앨범 정보를 읽는 중…", "Reading album info…", "アルバム情報を読み込み中…");
    public static string NoMatch => In("찾는 곡이 없습니다", "No matching songs", "一致する曲がありません");
    public static string DropHere => In("음악 파일이나 폴더를 여기로 끌어다 놓거나\n위의 폴더 버튼을 눌러 추가하세요", "Drop music files or folders here,\nor add them with the folder button above",
        "音楽ファイルやフォルダーをここにドロップするか、\n上のフォルダーボタンから追加してください");
    public static string PlaylistSongs => In("재생목록 곡", "Playlist songs", "再生リストの曲");
    public static string AddToPlaylist => In("재생목록에 추가", "Add to playlist", "再生リストに追加");
    public static string MusicFiles => In("음악 파일", "Music files", "音楽ファイル");
    public static string ChooseFiles => In("파일을 골라 추가", "Choose files to add", "ファイルを選んで追加");
    public static string OpenAsNewPlaylist => In("파일을 골라 새 재생목록으로 열기", "Choose files to open as a new playlist", "ファイルを選んで新しい再生リストとして開く");
    public static string Open => In("열기", "Open", "開く");
    public static string Opening => In("여는 중…", "Opening…", "開いています…");
    public static string PlaylistMade(int count) => In($"{count}곡으로 재생목록을 새로 만들었습니다", $"Started a new playlist with {Songs(count)}", $"{count}曲で新しい再生リストを作りました");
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
        $"{count}곡의 파일이 기존 경로에 없습니다. 재생목록에서 삭제할까요?",
        $"{Songs(count)} can't be found in the original location. Remove from the playlist?",
        $"{count}曲のファイルが元の場所に見つかりません。再生リストから削除しますか？");
    public static string AndMore(string first, int more) => more == 0 ? first : In($"{first} 외 {more}곡", $"{first} and {more} more", $"{first} ほか{more}曲");
    public static string RemoveMissing => In("삭제", "Remove", "削除");
    public static string KeepMissing => In("그대로 두기", "Keep", "残す");
    public static string SongCount(int count) => In($"{count}곡", Songs(count), $"{count}曲");
    public static string TotalSongs(int count) => In($"총 {count}곡", Songs(count), $"全{count}曲");
    public static string UnknownArtist => In("알 수 없는 아티스트", "Unknown artist", "不明なアーティスト");

    // ------------------------------------------------------------ 저장된 재생목록
    // 지금 듣는 목록도, 이름을 붙여 저장한 것도 재생목록이라고 부른다

    public static string SavedPlaylists => In("저장된 재생목록", "Saved playlists", "保存した再生リスト");
    public static string SavedPlaylistsHint => In("재생목록 저장하고 불러오기", "Save and load playlists", "再生リストの保存と読み込み");
    public static string NewPlaylistName => In("새 재생목록 이름", "New playlist name", "新しい再生リストの名前");
    public static string Save => In("저장", "Save", "保存");
    public static string SavesNow(int count) => In($"지금 재생목록의 {count}곡을 저장합니다", $"Saves the {Songs(count)} in the current playlist", $"今の再生リストの{count}曲を保存します");
    public static string NothingToSave => In("재생목록이 비어 있어 저장할 곡이 없습니다", "The playlist is empty, so there is nothing to save", "再生リストが空なので、保存する曲がありません");
    public static string NoSavedPlaylists => In("저장된 재생목록이 없습니다", "No saved playlists yet", "保存した再生リストはありません");
    public static string ReplacePlaylist => In("지금 재생목록으로 바꿔 저장", "Replace with the current playlist", "今の再生リストで上書き保存");
    public static string DeletePlaylist => In("재생목록 삭제", "Delete playlist", "再生リストを削除");
    public static string ReplaceQuestion(string name) => In($"'{name}' 재생목록을 지금 목록으로 바꿀까요?", $"Replace \"{name}\" with the current playlist?", $"「{name}」を今の再生リストで上書きしますか？");
    public static string ReplaceDetail(int old, int now) => In($"저장된 {old}곡 대신 지금 재생목록의 {now}곡이 저장됩니다", $"{Songs(now)} from the current playlist will replace the saved {Songs(old)}", $"保存済みの{old}曲の代わりに、今の再生リストの{now}曲が保存されます");
    public static string Replace => In("바꾸기", "Replace", "上書き");
    public static string DeleteQuestion(string name) => In($"'{name}' 재생목록을 삭제할까요?", $"Delete the playlist \"{name}\"?", $"再生リスト「{name}」を削除しますか？");
    public static string Delete => In("삭제", "Delete", "削除");
    public static string LoadQuestion(string name) => In($"'{name}' 재생목록을 불러올까요?", $"Load the playlist \"{name}\"?", $"再生リスト「{name}」を読み込みますか？");
    public static string LoadDetail => In("지금 재생목록은 저장되어 있지 않아 사라집니다", "The current playlist isn't saved and will be lost", "今の再生リストは保存されていないため、失われます");
    public static string Load => In("불러오기", "Load", "読み込む");
    public static string Cancel => In("취소", "Cancel", "キャンセル");
    public static string LoadingPlaylist => In("재생목록을 불러오는 중…", "Loading the playlist…", "再生リストを読み込み中…");
    public static string PlaylistLoaded(string name) => In($"'{name}' 재생목록을 불러왔습니다", $"Loaded \"{name}\"", $"再生リスト「{name}」を読み込みました");
    public static string PlaylistSaved(string name) => In($"'{name}' 재생목록을 저장했습니다", $"Saved \"{name}\"", $"再生リスト「{name}」を保存しました");
    public static string PlaylistDeleted(string name) => In($"'{name}' 재생목록을 삭제했습니다", $"Deleted \"{name}\"", $"再生リスト「{name}」を削除しました");
    public static string CannotSavePlaylist => In("재생목록을 저장할 수 없습니다", "Couldn't save the playlist", "再生リストを保存できません");
    public static string CannotOpenPlaylists(string reason) => In($"저장된 재생목록을 열 수 없습니다: {reason}", $"Couldn't open the saved playlists: {reason}", $"保存した再生リストを開けません: {reason}");

    // ------------------------------------------------------------ 파일 정보

    public static string CannotRead => In("파일을 읽을 수 없습니다", "Couldn't read the file", "ファイルを読み取れません");
    public static string SongName => In("제목", "Title", "タイトル");
    public static string Singer => In("가수", "Artist", "アーティスト");
    public static string Album => In("앨범", "Album", "アルバム");
    public static string TrackNumber => In("트랙 번호", "Track", "トラック番号");
    public static string OnDisc(uint number, uint disc) => In($"{number} (디스크 {disc})", $"{number} (disc {disc})", $"{number}(ディスク {disc})");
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
    public static string Oscilloscope => In("오실로스코프", "Oscilloscope", "オシロスコープ");
    public static string AnalogMeter => In("아날로그 미터", "Analog meter", "アナログメーター");
    public static string Terrain => In("홀로그램 지형", "Hologram terrain", "ホログラム地形");
    public static string Galaxy => In("은하", "Galaxy", "銀河");
    public static string Visualizer => In("시각화", "Visualizer", "ビジュアライザー");
    public static string VisualizerKind => In("시각화 종류", "Visualizer style", "ビジュアライザーの種類");
    public static string PreviousVisualizer => In("이전 시각화", "Previous visualizer", "前のビジュアライザー");
    public static string NextVisualizer => In("다음 시각화", "Next visualizer", "次のビジュアライザー");
    public static string VisualizerColor => In("시각화 색", "Visualizer colors", "ビジュアライザーの色");
    public static string MaxQuality => In("최대 퀄리티", "Maximum quality", "最高品質");
    public static string MaxQualityHint => In("하드웨어 부하를 줄이고 싶은 경우 끄세요", "Turn off to reduce the load on your hardware", "ハードウェアの負荷を減らしたい場合はオフにしてください");
    public static string TextSize => In("글자 크기", "Text size", "文字サイズ");
    public static string Small => In("작게", "Small", "小");
    public static string Medium => In("보통", "Medium", "中");
    public static string Large => In("크게", "Large", "大");
    public static string ShowListArt => In("앨범아트 표시", "Show album art", "アルバムアートを表示");
    public static string SmoothScroll => In("스크롤 애니메이션", "Scroll animation", "スクロールアニメーション");
    public static string SmoothScrollHint => In("곡이 바뀔 때 스크롤 애니메이션이 동작합니다", "Animates scrolling when the song changes", "曲が変わるときにスクロールアニメーションが動作します");
    public static string SortBy => In("정렬 기준", "Sort by", "並べ替えの基準");
    public static string ArtistName => In("아티스트", "Artist", "アーティスト名");
    public static string SongTitle => In("곡명", "Title", "曲名");
    public static string AlbumName => In("앨범", "Album", "アルバム名");
    public static string FileName => In("파일명", "File name", "ファイル名");
    public static string SortDirection => In("정렬 방향", "Sort order", "並べ替えの方向");
    public static string Ascending => In("오름차순", "Ascending", "昇順");
    public static string Descending => In("내림차순", "Descending", "降順");

    public static string AddingSongs => In("열기와 추가", "Opening and adding", "開く・追加");
    public static string Sorting => In("정렬", "Sorting", "並べ替え");
    public static string AddNumbered => In("번호가 이어지는 곡 함께 추가", "Add consecutively numbered songs", "番号が続く曲も一緒に追加");
    public static string OpenReplaces => In("파일을 열 때 재생목록 새로 만들기", "Start a new playlist when opening files", "ファイルを開くときに再生リストを新しく作る");
    public static string OpenReplacesHint => In("기존 재생목록을 비우고 새로 연 곡으로 채웁니다", "Clears the current playlist and fills it with the songs you open", "今の再生リストを空にして、開いた曲を入れます");

    public static string Playback => In("재생", "Playback", "再生");
    public static string Sound => In("소리", "Sound", "サウンド");
    public static string Fade => In("소리 페이드", "Fade sound", "フェード");
    public static string FadeHint => In("재생 상태가 바뀔 때 페이드를 적용합니다", "Applies a fade when the playback state changes", "再生状態が変わるときにフェードを適用します");

    public static string Output => In("출력", "Output", "出力");
    public static string OutputDevice => In("출력 장치", "Output device", "出力デバイス");
    public static string DefaultDevice => In("윈도우 기본 장치", "Windows default device", "Windows の既定のデバイス");
    public static string NotConnected(string name) => In($"{name} (연결 안 됨)", $"{name} (not connected)", $"{name} (未接続)");
    public static string ExclusiveMode => In("WASAPI 독점 모드", "WASAPI exclusive mode", "WASAPI 排他モード");
    public static string ExclusiveModeHint => In("윈도우의 변환 없이 출력합니다. 재생하는 동안 다른 앱의 소리는 나지 않습니다.",
        "Plays without conversion by Windows. Other apps are silent during playback.",
        "Windows による変換なしで出力します。再生中はほかのアプリの音が出ません。");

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
    public static string InOrderHint => In("재생목록 순서대로 재생", "Plays in playlist order", "再生リストの順番どおりに再生");
    public static string ShuffleHint => In("무작위 재생", "Plays in random order", "ランダムに再生");
    public static string ChangeRepeat => In("반복 바꾸기", "Change repeat", "リピートの切り替え");
    public static string ChangeRepeatHint => In("끔 → 전체 → 한 곡", "Off → All → One", "オフ → 全曲 → 1曲");
    public static string Screen => In("화면", "View", "表示");
    public static string NoShortcut => In("없음", "None", "なし");
    public static string PressKey => In("키를 누르세요…", "Press a key…", "キー入力待ち…");
    public static string ClearShortcut => In("단축키 없애기", "Clear shortcut", "ショートカットを解除");
    public static string ClearShortcutOf(string label) => In($"{label} 단축키 없애기", $"Clear shortcut for {label}", $"{label}のショートカットを解除");
    public static string NumberPad(string key) => In($"숫자패드 {key}", $"Num {key}", $"テンキー {key}");

    public static string Behavior => In("동작", "Behavior", "動作");
    public static string AlwaysOnTop => In("항상 위에 표시", "Always on top", "常に手前に表示");
    public static string ShowSongOnTaskbar => In("작업 표시줄에 곡명 표시", "Show song title on taskbar", "タスクバーに曲名を表示");

    public static string Program => In("프로그램", "Program", "プログラム");
    // 읽을 수 없는 언어로 되어 있어도 찾을 수 있게 영어를 함께 적는다
    public static string Language => In("언어 (Language)", "Language", "言語 (Language)");
    public static string DisplayLanguage => In("표시 언어", "Display language", "表示言語");
    public static string SystemLanguage => In("윈도우 언어 따르기", "Same as Windows", "Windows の言語に合わせる");
    public static string Startup => In("시작", "Startup", "起動");
    public static string RunAtLogin => In("윈도우를 시작할 때 자동 실행", "Start with Windows", "Windows の起動時に自動で起動");
    public static string FileLinks => In("탐색기 연결", "File associations", "ファイルの関連付け");
    public static string OpenMusicFiles => In("음악 파일을 이 플레이어로 열기", "Open music files with this player", "音楽ファイルをこのプレーヤーで開く");
    public static string OpenMusicFilesHint => In("윈도우 설정을 열고 자동으로 일괄 처리합니다", "Opens Windows Settings and changes them all automatically", "Windows の設定を開いて自動で一括処理します");
    // 탐색기 우클릭 메뉴. 설치할 때 쓰는 글자(tools/setup.iss의 PlayHere, AddHere)와 같게 유지한다
    public static string PlayHere => In("CMP에서 재생", "Play with CMP", "CMP で再生");
    public static string AddHere => In("CMP 재생목록에 추가", "Add to CMP playlist", "CMP の再生リストに追加");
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

    // ------------------------------------------------------------ 백업

    public static string BackupSection => In("백업", "Backup", "バックアップ");
    public static string BackupFile => In("CMP 백업", "CMP backup", "CMP バックアップ");
    public static string Export => In("내보내기", "Export", "エクスポート");
    public static string ExportBackup => In("데이터 내보내기", "Export data", "データのエクスポート");
    public static string ExportHint => In("설정 및 저장된 재생목록 등을 파일로 백업합니다",
        "Backs up your settings, saved playlists and more to a file",
        "設定や保存した再生リストなどをファイルにバックアップします");
    public static string Import => In("가져오기", "Import", "インポート");
    public static string ImportBackup => In("데이터 가져오기", "Import data", "データのインポート");
    public static string ImportHint => In("백업된 파일로 상태를 복원하고 재시작합니다", "Restores from a backup file and restarts", "バックアップファイルから状態を復元して再起動します");
    public static string ImportQuestion => In("이 백업을 가져올까요?", "Import this backup?", "このバックアップをインポートしますか？");
    public static string ImportReplaces => In("선택한 파일로 상태를 복원하고 재시작합니다", "Restores from the selected file and restarts", "選択したファイルから状態を復元して再起動します");
    public static string ImportPathsHint => In("복원되는 재생목록은 백업 당시 음원들의 경로를 사용하므로 음원 경로가 달라질 경우 사용할 수 없습니다",
        "Restored playlists use the music file paths from when the backup was made, so they won't work if those paths have changed",
        "復元される再生リストはバックアップ時の音楽ファイルのパスを使うため、パスが変わっていると使えません");
    public static string Exported => In("내보냈습니다", "Exported", "エクスポートしました");
    public static string DamagedPlaylistsLeftOut(int left) => left == 0
        ? In("저장된 재생목록 파일이 손상되어 재생목록은 넣지 못했습니다", "The saved playlists file is damaged, so your playlists weren't included",
            "保存した再生リストのファイルが破損しているため、再生リストは含まれていません")
        : In($"저장된 재생목록 파일이 손상되어 읽을 수 있는 재생목록 {left}개만 넣었습니다", $"The saved playlists file is damaged, so only the {left} readable {(left == 1 ? "playlist was" : "playlists were")} included",
            $"保存した再生リストのファイルが破損しているため、読み取れた再生リスト{left}個だけを含めました");
    public static string CannotExport => In("내보낼 수 없습니다", "Couldn't export", "エクスポートできません");
    public static string CannotImport => In("가져올 수 없습니다", "Couldn't import", "インポートできません");
    public static string NothingChanged => In("복원에 실패했습니다. 현재 상태를 유지합니다.", "Restore failed. Your current state is unchanged.", "復元に失敗しました。現在の状態を維持します。");
    public static string NotBackup => In("CMP 백업 파일이 아니거나 파일이 손상되었습니다", "The file isn't a CMP backup or is damaged", "CMP のバックアップではないか、ファイルが破損しています");
    public static string NewerBackup => In("상위 버전에서 내보낸 파일입니다.\n업데이트 후 사용해 주세요.",
        "This file was exported from a newer version. Update CMP to use it.",
        "新しいバージョンでエクスポートしたファイルです。アップデートしてから使ってください。");
    public static string CannotRestart => In("CMP를 다시 시작하지 못했습니다", "CMP couldn't restart", "CMP を再起動できませんでした");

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
