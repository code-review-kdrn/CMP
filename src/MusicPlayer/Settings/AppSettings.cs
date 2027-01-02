using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using MusicPlayer.Localization;
using MusicPlayer.Playback;
using Windows.System;

namespace MusicPlayer.Settings;

/// <summary>창 크기와 위치(픽셀). 최대화했으면 되돌렸을 때의 값.</summary>
/// <param name="Full">납작한 창에서 돌아갈 큰 창의 자리. 아직 없으면 null.</param>
/// <param name="Mini">큰 창에서 돌아갈 납작한 창의 자리. 아직 없으면 null.</param>
public sealed record WindowPlacement(int X, int Y, int Width, int Height, bool Maximized, WindowBounds? Full, WindowBounds? Mini);

/// <summary>창 크기와 위치(픽셀).</summary>
public sealed record WindowBounds(int X, int Y, int Width, int Height);

/// <summary>
/// 저장되는 사용자 설정 전부. 값이 바뀌면 PropertyChanged로 알리므로 쓰는 쪽은 그것만 듣고 반영한다.
/// 새 설정은 여기에 기본값과 함께 속성을 추가하고, 설정 창에 보일 것이면 <see cref="SettingsCatalog"/>에 한 줄 더한다.
/// 속성 이름이 곧 파일에 저장되는 이름이다.
/// </summary>
public sealed class AppSettings : INotifyPropertyChanged
{
    /// <summary><see cref="Localization.Languages"/>의 Id.</summary>
    public int Language { get; set => Set(ref field, value); } = Localization.Languages.System;

    // 유리. 비율은 0~100
    public double Transparency { get; set => Set(ref field, value); } = 30;
    public double TintStrength { get; set => Set(ref field, value); } = 47;
    public double Dim { get; set => Set(ref field, value); } = 30;
    /// <summary>true면 뒤 화면을 흐리게, false면 그대로 비춘다.</summary>
    public bool Blur { get; set => Set(ref field, value); } = true;
    public double Rim { get; set => Set(ref field, value); } = 66;
    /// <summary><see cref="Appearance.GlassTones"/>의 Id.</summary>
    public int Tone { get; set => Set(ref field, value); } = Appearance.GlassTones.Art;

    // 시각화. 스펙트럼만 있을 때 지은 이름이 설정 파일에 남아 있어 그대로 쓴다
    /// <summary><see cref="Appearance.Visualizers"/>의 Id.</summary>
    public int Visualizer { get; set => Set(ref field, value); } = Appearance.Visualizers.Spectrum;
    /// <summary><see cref="Appearance.SpectrumPalettes"/>의 Id.</summary>
    public int SpectrumTone { get; set => Set(ref field, value); } = Appearance.SpectrumPalettes.Art;
    /// <summary>시각화의 모든 효과를 켠다. 느린 PC에서는 꺼서 가볍게 쓸 수 있다. <see cref="Appearance.SpectrumLook.Full"/> 참고.</summary>
    public bool SpectrumMaxQuality { get; set => Set(ref field, value); } = true;

    // 재생목록
    /// <summary>재생목록에 앨범아트를 보여준다. false면 파일에서 읽지도 않는다.</summary>
    public bool ShowListArt { get; set => Set(ref field, value); } = true;
    /// <summary>바뀐 곡을 가운데로 데려올 때 스크롤되는 모습을 보여준다. false면 바로 옮긴다.</summary>
    public bool SmoothScroll { get; set => Set(ref field, value); } = true;
    /// <summary>정렬 기준과 방향. <see cref="Library.PlaylistOrder"/>의 Id. 바꾸거나 재정렬 버튼을 누를 때 정렬하고, 그대로 놓여 있는 동안에는 새로 추가한 곡도 순서에 맞는 자리에 넣는다. 직접 바꾼 순서는 그대로 둔다.</summary>
    public int SortBy { get; set => Set(ref field, value); } = Library.PlaylistOrder.ByArtist;
    public int SortDirection { get; set => Set(ref field, value); } = Library.PlaylistOrder.Ascending;
    /// <summary>한 곡만 추가하거나 열면 같은 폴더에서 번호가 이어지는 곡도 함께 넣는다. <see cref="Library.NumberedFiles"/> 참고.</summary>
    public bool AddNumbered { get; set => Set(ref field, value); }
    /// <summary>파일을 열면 목록을 비우고 연 곡으로 새로 채운다. 끌어다 놓거나 우클릭 메뉴의 '재생목록에 추가'로 넣은 곡은 언제나 더하기만 한다.</summary>
    public bool OpenReplaces { get; set => Set(ref field, value); }

    // 창
    public bool AlwaysOnTop { get; set => Set(ref field, value); }
    /// <summary>작업 표시줄에 지금 곡의 제목을 함께 보여준다. false면 CMP만 보여준다.</summary>
    public bool ShowSongOnTaskbar { get; set => Set(ref field, value); } = true;
    /// <summary>마지막 창 크기와 위치. 한 번도 저장한 적이 없으면 null.</summary>
    public WindowPlacement? Window { get; set => Set(ref field, value); }
    public bool ShowList { get; set => Set(ref field, value); } = true;
    /// <summary>재생 화면과 재생목록이 나눠 쓰는 폭에서 재생목록의 몫. 0~100.</summary>
    public double ListShare { get; set => Set(ref field, value); } = 41;

    /// <summary>가사가 있는 곡이면 앨범아트 옆에 가사를 보여준다.</summary>
    public bool ShowLyrics { get; set => Set(ref field, value); }
    /// <summary>곡이 흐르는 만큼 가사를 저절로 넘긴다.</summary>
    public bool AutoScrollLyrics { get; set => Set(ref field, value); }
    /// <summary><see cref="Appearance.LyricsSizes"/>의 Id.</summary>
    public int LyricsSize { get; set => Set(ref field, value); } = Appearance.LyricsSizes.Normal;

    // 재생
    /// <summary>0~100.</summary>
    public double Volume { get; set => Set(ref field, value); } = 100;
    /// <summary>음소거를 풀 때 돌아갈 음량.</summary>
    public double UnmutedVolume { get; set => Set(ref field, value); } = 100;
    /// <summary>재생하거나 일시정지할 때, 이전·다음 곡으로 넘길 때 소리를 서서히 키우고 줄인다.</summary>
    public bool Fade { get; set => Set(ref field, value); } = true;
    /// <summary>소리를 낼 장치. null이면 Windows의 기본 장치. 연결되어 있지 않으면 그동안만 기본 장치로 낸다.</summary>
    public OutputDevice? OutputDevice { get; set => Set(ref field, value); }
    /// <summary>WASAPI 독점 모드로 낸다.</summary>
    public bool ExclusiveMode { get; set => Set(ref field, value); }
    public bool Shuffle { get; set => Set(ref field, value); }
    /// <summary>진행 막대 밑에 지난 시간 대신 남은 시간을 보여준다.</summary>
    public bool ShowRemaining { get; set => Set(ref field, value); }
    public RepeatMode Repeat { get; set => Set(ref field, value); }
    /// <summary>재생목록에 넣은 음악 파일.</summary>
    public List<string> Files { get; set => Set(ref field, value); } = [];
    /// <summary>파일이 없어졌지만 목록에 그대로 두기로 한 곡. 다시 묻지 않는다.</summary>
    public List<string> KeptMissing { get; set => Set(ref field, value); } = [];
    /// <summary>마지막으로 재생 화면에 있던 곡.</summary>
    public string? CurrentFile { get; set => Set(ref field, value); }
    /// <summary>마지막으로 재생한 곡. 목록에서 빠져도 남는다. 곡을 추가할 때 이 곡이 있는 폴더부터 보여준다.</summary>
    public string? PlayedFile { get; set => Set(ref field, value); }

    // 새 버전이 있다는 표시를 눌러서 지운 버전. 더 새로운 버전이 나오면 다시 표시한다
    public string? UpdateSeenInPlayer { get; set => Set(ref field, value); }
    public string? UpdateSeenInSettings { get; set => Set(ref field, value); }

    // 단축키. 무엇을 하는지는 MainWindow의 단축키 표에서 정한다.
    public Shortcut KeyPlayPause { get; set => Set(ref field, value); } = new(VirtualKey.Space);
    public Shortcut KeyPlaySelected { get; set => Set(ref field, value); } = new(VirtualKey.Enter);
    public Shortcut KeyNext { get; set => Set(ref field, value); } = new(VirtualKey.Right);
    public Shortcut KeyPrevious { get; set => Set(ref field, value); } = new(VirtualKey.Left);
    public Shortcut KeyForward { get; set => Set(ref field, value); } = new((VirtualKey)190);     // .
    public Shortcut KeyBack { get; set => Set(ref field, value); } = new((VirtualKey)188);        // ,
    public Shortcut KeyVolumeUp { get; set => Set(ref field, value); } = new(VirtualKey.Up);
    public Shortcut KeyVolumeDown { get; set => Set(ref field, value); } = new(VirtualKey.Down);
    public Shortcut KeyMute { get; set => Set(ref field, value); } = new(VirtualKey.M);
    public Shortcut KeyOrderNormal { get; set => Set(ref field, value); } = new(VirtualKey.D);
    public Shortcut KeyOrderShuffle { get; set => Set(ref field, value); } = new(VirtualKey.S);
    public Shortcut KeyRepeat { get; set => Set(ref field, value); } = new(VirtualKey.R);
    public Shortcut KeyLyrics { get; set => Set(ref field, value); } = new(VirtualKey.L);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new(name));
    }

    // ------------------------------------------------------------ 파일

    internal static string FilePath => PathOf("settings.json");
    // 마지막으로 저장한 내용의 사본. settings.json이 손상되면 여기서 되살린다
    internal static string CopyPath => FilePath + ".bak";
    private static string OldFilePath => PathOf("settings.json", "MusicPlayerPC");      // 1.0.42까지 쓰던 곳

    /// <summary>프로그램이 저장하는 파일이 있을 곳. 제거할 때 설치 파일(tools/setup.iss)이 이 폴더에서 CMP가 만드는 파일만 이름으로 골라 지우므로, 저장하는 파일이나 사본(.bak, .bad, .old, .new, .tmp)을 늘리면 거기(DeleteData)도 고친다.</summary>
    internal static string PathOf(string file, string folder = "CMP") => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), folder + TestProfile.Suffix, file);

    private bool _damaged;      // settings.json을 쓸 수 없어 사본이나 기본값으로 켜졌음
    private bool _locked;       // 다른 프로그램이 잡고 있어 다 읽지 못하고 켜졌음
    private string? _text;      // _locked일 때 대신 읽은 내용. 기본값으로 켜졌으면 null

    /// <summary>저장된 설정을 읽는다. 손상됐으면 사본을, 사본도 없으면 기본값을 쓴다. 파일은 바꾸지 않는다.</summary>
    public static AppSettings Load()
    {
        // 백신이나 백업 프로그램이 잡고 있는 것은 대개 잠깐이므로 조금 기다려 본다
        for (int tries = 0; tries < 10; tries++)
        {
            try
            {
                var saved = Read(out _, out bool damaged) ?? new();
                saved._damaged = damaged;
                return saved;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        }
        // 끝내 열지 못했으면 사본으로 켜되, 저장하기 전에 열지 못한 파일을 다시 확인한다
        string? text = null;
        AppSettings? copy = null;
        try { copy = Parse(CopyPath, out text); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        copy ??= new();
        (copy._locked, copy._text) = (true, text);
        return copy;
    }

    // 쓸 수 있는 설정이 어디에도 없으면 null. 있는데 열 수 없는 파일을 만나면 예외를 내어, 손상된 것으로 여기지 않게 한다
    private static AppSettings? Read(out string? text, out bool damaged)
    {
        damaged = false;
        if (Parse(FilePath, out text) is { } saved) return saved;
        damaged = File.Exists(FilePath);
        if (!damaged && !File.Exists(CopyPath)) return Parse(OldFilePath, out text);
        return Parse(CopyPath, out text);
    }

    // 파일이 없거나 손상됐으면 null
    private static AppSettings? Parse(string path, out string? text)
    {
        text = null;
        try
        {
            string json = File.ReadAllText(path);
            var saved = FromJson(json);
            if (saved is not null) text = json;
            return saved;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    /// <summary>저장된 내용에서 설정을 만든다. 설정 파일도 백업도 이것으로 읽는다. 재생목록을 읽을 수 없으면 null.</summary>
    internal static AppSettings? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<AppSettings>(json) is { } saved && saved.Repair() ? saved : null; }
        catch (JsonException) { return null; }
    }

    // 적혀 있는데 쓸 수 없는 값을 바로잡는다. 값 하나 때문에 재생목록까지 버리지 않게, 재생목록을 읽을 수 없을 때만 false.
    // null을 넣을 수 없는 속성이어도 파일에 null이라고 적혀 있으면 그대로 들어온다
    private bool Repair()
    {
        if (Files is null || Files.Count > 0 && Files.TrueForAll(string.IsNullOrWhiteSpace)) return false;
        Files.RemoveAll(string.IsNullOrWhiteSpace);
        KeptMissing ??= [];
        KeptMissing.RemoveAll(string.IsNullOrWhiteSpace);
        if (OutputDevice is { Id: null } or { Name: null }) OutputDevice = null;

        Transparency = Percent(Transparency);
        TintStrength = Percent(TintStrength);
        Dim = Percent(Dim);
        Rim = Percent(Rim);
        ListShare = Percent(ListShare);
        Volume = Percent(Volume);
        UnmutedVolume = Percent(UnmutedVolume);
        return true;

        static double Percent(double value) => Math.Clamp(value, 0, 100);
    }

    private static Task s_copying = Task.CompletedTask;
    private volatile string? _copied;       // 사본에 적었거나 적고 있는 내용

    /// <summary>저장을 마쳤다. 저장하지 못했으면 그 까닭을 준다. 누가 저장했든 다시 해 보고 알리는 일은 한곳(<see cref="MainWindow"/>)에서 한다.</summary>
    public event Action<Exception?>? SaveFinished;

    /// <summary>저장한다. 저장하지 못했으면 파일을 그대로 두고 false. UI 스레드에서만 부른다.</summary>
    public bool Save()
    {
        Exception? error = null;
        try { WriteAll(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ReasonException) { error = e; }
        SaveFinished?.Invoke(error);
        return error is null;
    }

    private void WriteAll()
    {
        if (_locked) CheckReplaceable();
        if (_damaged)
        {
            // 손상된 파일도 되살려 볼 수 있게 남긴다. 남길 수 없으면 덮어쓰지 않는다
            try { File.Copy(FilePath, FilePath + ".bad", true); }
            catch (FileNotFoundException) { }
            _damaged = false;
        }
        string text = JsonSerializer.Serialize(this);
        Replace(FilePath, text);
        if (text == _copied) return;
        // 정전에도 둘 중 하나는 온전하게 사본은 디스크에 다 쓴 다음 바꾼다. 느린 디스크에서는 오래 걸리므로 뒤에서 한다
        _copied = text;
        s_copying = s_copying.ContinueWith(_ => { if (!Write(CopyPath, text, true)) _copied = null; }, TaskScheduler.Default);
    }

    /// <summary>뒤에서 쓰고 있는 사본을 기다린다. 다 썼으면 true.</summary>
    internal static bool FinishCopy(int milliseconds = Timeout.Infinite) => s_copying.Wait(milliseconds);

    // 켤 때 열지 못한 파일에 아직 읽어 들이지 않은 내용이 있으면, 옛 내용이나 기본값으로 덮어쓰지 않고 다음에 켤 때 읽게 둔다
    private void CheckReplaceable()
    {
        if (Read(out string? text, out bool damaged) is not null && text != _text) throw new ReasonException(() => Strings.SettingsUnread);
        (_locked, _text, _damaged) = (false, null, damaged);
    }

    /// <summary>파일을 쓴다. 쓸 수 없으면 그대로 두고 false.</summary>
    /// <param name="flush">디스크에 다 쓸 때까지 기다린다.</param>
    internal static bool Write(string path, string text, bool flush = false)
    {
        try { Replace(path, text, flush); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    // 쓰는 도중에 꺼져도 설정과 재생목록을 잃지 않게, 다 쓴 다음 바꿔치기한다
    private static void Replace(string path, string text, bool flush = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".tmp";
        WriteBytes(temp, Encoding.UTF8.GetBytes(text), flush);
        try { File.Move(temp, path, true); }
        catch (UnauthorizedAccessException) when (File.Exists(path))
        {
            // 다른 프로그램이 잡고 있는 파일을 바꿔치기해도 권한이 없다고 나온다. 직접 열어 보면 진짜 까닭이 나온다
            File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
            throw;
        }
    }

    internal static void WriteBytes(string path, byte[] data, bool flush)
    {
        using var file = File.Create(path);
        file.Write(data);
        file.Flush(flush);
    }
}
