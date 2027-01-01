using System.ComponentModel;
using System.Text;
using Microsoft.UI.Xaml.Media;
using MusicPlayer.Appearance;
using MusicPlayer.Localization;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MusicPlayer.Library;

public sealed partial class Track(SongInfo info) : INotifyPropertyChanged
{
    private static readonly HashSet<string> Extensions =
        new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".flac", ".m4a", ".aac", ".wav", ".wma", ".ogg", ".opus" };

    private (string Artist, string Text)? _searchable;      // 아티스트가 없는 곡은 언어가 바뀌면 다시 만든다
    private Task<ArtColors?>? _artColors;
    private readonly Lock _artLock = new();
    private Task<byte[]?>? _readingArt;         // 읽고 있는 동안만 있다
    // LoadArtAsync가 기다리는 것들. 그림과 그것을 기다리는 쪽은 서로만 가리키고 있어, 여기서 쥐고 있지 않으면 GC가 함께 치워 영영 끝나지 않는다. UI 스레드에서만 쓴다
    private static readonly HashSet<object> s_loading = [];

    public SongInfo Info { get; private set; } = info;
    /// <summary>파일을 다시 읽은 횟수. 화면은 이것이 달라졌으면 같은 곡이라도 앨범아트와 가사를 새로 읽는다.</summary>
    public int Version { get; private set; }
    public string FilePath => Info.Path;
    public string Title => Info.Title;
    /// <summary>파일에 적힌 아티스트. 없으면 null.</summary>
    public string? TaggedArtist => Info.Artist;
    public string Artist => TaggedArtist ?? Strings.UnknownArtist;
    public TimeSpan Duration => Info.Duration;

    public string DurationText => Format(Duration);

    /// <summary>파일이 바뀌어 다시 읽은 정보로 고친다.</summary>
    /// <param name="all">파일이 그대로여도 앨범아트와 가사까지 다시 읽게 한다.</param>
    public void Renew(SongInfo info, bool all = false)
    {
        // 덜 읽었던 것을 채웠을 뿐이면 앨범아트와 가사는 그대로다. 읽고 있던 것을 버리지 않게 둔다
        if (all || !Info.IsPartial || !Info.IsSameFile(info))
        {
            Version++;
            _artColors = null;
            lock (_artLock) _readingArt = null;
        }
        Info = info;
        _searchable = null;
        PropertyChanged?.Invoke(this, new(nameof(Title)));
        PropertyChanged?.Invoke(this, new(nameof(Artist)));
        PropertyChanged?.Invoke(this, new(nameof(DurationText)));
    }

    /// <summary>재생하려고 열어서 센 길이로 고친다.</summary>
    public void SetDuration(TimeSpan duration)
    {
        if (duration == Duration) return;
        Info = Info with { Duration = duration };
        PropertyChanged?.Invoke(this, new(nameof(DurationText)));
    }

    /// <summary>찾는 말이 모두 제목이나 아티스트에 들어 있는지.</summary>
    /// <param name="words"><see cref="Searchable"/>로 바꾼 말들</param>
    public bool Matches(string[] words)
    {
        if (_searchable?.Artist != Artist) _searchable = (Artist, Searchable($"{Title}\n{Artist}"));
        return words.All(_searchable!.Value.Text.Contains);
    }

    /// <summary>찾을 때 견줄 수 있는 꼴로 바꾼다. 대소문자와 전각·반각을 가리지 않고, 한글은 자모로 풀어 쓰는 중인 글자(스테)로도 찾아진다(스텔라).</summary>
    public static string Searchable(string text)
    {
        try { text = text.Normalize(NormalizationForm.FormKD); }
        catch (ArgumentException) { }       // 태그에 깨진 글자가 있으면 그대로 견준다
        return text.ToLowerInvariant();
    }

    /// <summary>지금 재생 화면에 올라와 있는 곡인지. Player가 정한다.</summary>
    public bool IsCurrent
    {
        get;
        set { if (field != value) { field = value; PropertyChanged?.Invoke(this, new(nameof(IsCurrent))); } }
    }

    /// <summary>다음 재생곡으로 예약된 곡인지. Player가 정한다.</summary>
    public bool IsReserved
    {
        get;
        set { if (field != value) { field = value; PropertyChanged?.Invoke(this, new(nameof(IsReserved))); } }
    }

    /// <summary>파일을 찾지 못한 곡인지. 다음 곡으로 넘어갈 때 건너뛴다.</summary>
    public bool IsMissing
    {
        get;
        set { if (field != value) { field = value; PropertyChanged?.Invoke(this, new(nameof(IsMissing))); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    // ------------------------------------------------------------ 앨범아트
    // 곡이 많아도 메모리를 적게 쓰도록 그림은 필요할 때 파일에서 읽는다

    /// <summary>목록용 작은 앨범아트. 없거나 아직 읽지 않았으면 null이고, 다 읽으면 알린다. UI 스레드에서만 읽는다.</summary>
    public Thumbnail? Thumbnail => Thumbnails.Get(this, ThumbnailChanged);

    /// <summary>파일이 바뀌었으니 작은 앨범아트도 다시 읽게 한다. UI 스레드에서만 부른다.</summary>
    public void RenewThumbnail()
    {
        Thumbnails.Forget(this);
        ThumbnailChanged();
    }

    private void ThumbnailChanged() => PropertyChanged?.Invoke(this, new(nameof(Thumbnail)));

    /// <summary>재생 화면에 보일 앨범아트를 읽는다. 없거나 깨졌으면 null. 받은 쪽이 다 쓰면 닫는다. UI 스레드에서만 부른다.</summary>
    public async Task<LoadedImageSurface?> LoadArtAsync()
    {
        try
        {
            if (await ReadArtAsync() is not { } bytes) return null;
            using var stream = new MemoryStream(bytes).AsRandomAccessStream();
            var file = await BitmapDecoder.CreateAsync(stream);
            stream.Seek(0);
            var screen = (PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXVIRTUALSCREEN), PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYVIRTUALSCREEN));
            var image = FitArt(file.OrientedPixelWidth, file.OrientedPixelHeight, screen) is { } size
                ? LoadedImageSurface.StartLoadFromStream(stream, size) : LoadedImageSurface.StartLoadFromStream(stream);
            var loaded = new TaskCompletionSource<LoadedImageSourceLoadStatus>();
            image.LoadCompleted += (_, e) => loaded.TrySetResult(e.Status);
            s_loading.Add(loaded);
            try { if (await loaded.Task == LoadedImageSourceLoadStatus.Success) return image; }
            finally { s_loading.Remove(loaded); }
            image.Dispose();
        }
        catch (Exception) { }
        return null;
    }

    /// <summary>
    /// 그림을 줄여서 풀 크기. 그대로 풀면 되면 null. 창을 가장 크게 키워도 앨범아트는 화면의 짧은 쪽보다 작으므로, 그림의 짧은 쪽을 거기에 맞추면 흐려지지 않는다.
    /// Windows는 이 크기에 화면 배율을 곱해서 푼다. 모니터마다 배율이 다를 수 있으므로 배율로 나누지 않고 조금 크게 둔다.
    /// </summary>
    internal static Size? FitArt(double width, double height, (int Width, int Height) screen)
    {
        double ratio = Math.Min(screen.Width, screen.Height) / Math.Min(width, height);
        return ratio < 1 ? new(Math.Ceiling(width * ratio), Math.Ceiling(height * ratio)) : null;
    }

    /// <summary>앨범아트에서 고른 색들. 한 번 구하면 기억한다. 앨범아트가 없으면 null.</summary>
    public Task<ArtColors?> GetArtColorsAsync() => _artColors ??= Task.Run(async () =>
    {
        try { return await ReadArtAsync() is { } image ? await ArtColor.PickAsync(image) : null; }
        catch (Exception) { return null; }      // 깨진 그림 등: 색만 포기하고 기본색을 쓴다
    });

    /// <summary>
    /// 앨범아트 그림 파일의 내용. 없거나 읽을 수 없으면 null. 여럿이 나눠 쓰므로 받은 내용을 고치지 않는다.
    /// 곡이 바뀌면 화면, 색 고르기, 미디어 키가 한꺼번에 찾는다. 읽고 있는 동안 또 부르면 읽던 것을 함께 준다.
    /// </summary>
    public Task<byte[]?> ReadArtAsync()
    {
        lock (_artLock)
        {
            if (_readingArt is { } already) return already;
            var reading = _readingArt = Task.Run(() =>
            {
                try { return ReadArt(); }
                catch (Exception) { return null; }
            });
            // 다 읽으면 놓아, 큰 그림을 붙잡아 두지 않는다
            reading.ContinueWith(_ => { lock (_artLock) if (_readingArt == reading) _readingArt = null; }, TaskScheduler.Default);
            return reading;
        }
    }

    private byte[]? ReadArt()
    {
        using var file = TagFile.Open(FilePath);
        return file.Tag.Pictures.FirstOrDefault()?.Data.Data;
    }

    // ------------------------------------------------------------ 가사

    /// <summary>파일에 들어 있는 가사. 없거나 읽을 수 없으면 null.</summary>
    public Task<string?> ReadLyricsAsync() => Task.Run(() =>
    {
        try
        {
            using var file = TagFile.Open(FilePath);
            return Lyrics.Read(file);
        }
        catch (Exception) { return null; }
    });

    // ------------------------------------------------------------ 파일

    public static IEnumerable<string> Formats => Extensions;
    public static bool IsMusic(string path) => Extensions.Contains(Path.GetExtension(path));

    public static string Format(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
}
