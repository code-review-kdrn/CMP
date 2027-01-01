using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;

namespace MusicPlayer.Library;

/// <summary>목록용 작은 앨범아트 한 장.</summary>
public sealed class Thumbnail(ImageSource image)
{
    public ImageSource Image => image;
    /// <summary>화면에 나온 적이 있는지. 처음 나올 때만 서서히 나타난다.</summary>
    public bool Seen { get; set; }
}

/// <summary>
/// 목록용 작은 앨범아트. 화면에 보일 때 파일에서 읽고, 최근에 보인 것만 남긴다. UI 스레드에서만 쓴다.
/// 원본은 한 장에 수 MB라, 스크롤로 지나가는 줄까지 한꺼번에 읽으면 메모리를 정리하느라 앱 전체가 자꾸 멈춘다. 스크롤이 멎은 다음 한 장씩 읽는다.
/// BitmapImage는 작게 보여줘도 원본 파일의 내용을 계속 쥐고 있어 곡이 많으면 메모리가 크게 늘어난다. 그래서 직접 줄인 그림만 넘긴다.
/// SoftwareBitmap은 만들 때마다 메모리를 정리하게 하는데, 그때마다 화면이 멈칫하므로 WriteableBitmap에 넣는다.
/// </summary>
public static class Thumbnails
{
    private const int Side = 60;        // PlaylistView.xaml의 앨범아트 크기
    private const int Keep = 150;       // 만들어져 있는 줄보다 많아야 한다. 세로로 세운 4K 화면에서도 100줄쯤이다
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(0.1);        // 새 줄이 이만큼 나오지 않으면 스크롤이 멎은 것으로 본다

    private sealed class Entry(Track track)
    {
        public Track Track => track;
        public bool Waiting { get; set; } = true;       // 아직 읽기 시작하지 않았다
        public Action? Loaded { get; init; }
        public Thumbnail? Image { get; set; }
    }

    private static readonly Dictionary<Track, LinkedListNode<Entry>> s_entries = [];
    private static readonly LinkedList<Entry> s_order = [];     // 앞이 가장 오래전에 보인 것
    private static DispatcherTimer? s_quiet;
    private static bool s_loading;

    /// <summary>지금 줄이 만들어져 있는 곡들을, 그림을 먼저 읽을 차례로 돌려준다.</summary>
    public static Func<IEnumerable<Track>>? Rows { get; set; }

    /// <summary>false면 그림을 읽지도 보여주지도 않는다. 이미 만들어진 줄은 다시 만들어야 바뀐다.</summary>
    public static bool Shown
    {
        get;
        set { if (field != value) { field = value; Clear(); } }
    } = true;

    /// <summary>화면 배율. 이미 만들어진 줄은 다시 만들어야 바뀐다.</summary>
    public static double Scale
    {
        get;
        set { if (field != value) { field = value; Clear(); } }
    } = 1;

    /// <summary>그림을 돌려준다. 아직 없으면 null을 돌려주고, 스크롤이 멎으면 읽어서 loaded를 부른다.</summary>
    public static Thumbnail? Get(Track track, Action loaded)
    {
        if (!Shown) return null;
        if (s_entries.TryGetValue(track, out var known))
        {
            s_order.Remove(known);
            s_order.AddLast(known);
            if (known.Value.Waiting) LoadSoon();
            return known.Value.Image;
        }
        var entry = new Entry(track) { Loaded = loaded };
        s_entries.Add(track, s_order.AddLast(entry));
        if (s_order.Count > Keep)
        {
            s_entries.Remove(s_order.First!.Value.Track);
            s_order.RemoveFirst();
        }
        LoadSoon();
        return null;
    }

    /// <summary>스크롤이 멎으면, 줄은 있는데 아직 읽지 않은 그림들을 읽는다.</summary>
    public static void LoadSoon()
    {
        if (s_quiet is null)
        {
            s_quiet = new() { Interval = Quiet };
            s_quiet.Tick += (_, _) => { s_quiet.Stop(); LoadRows(); };
        }
        s_quiet.Stop();
        s_quiet.Start();
    }

    /// <summary>이 곡의 그림을 버린다. 다음에 보일 때 파일에서 다시 읽는다.</summary>
    public static void Forget(Track track)
    {
        if (s_entries.Remove(track, out var known)) s_order.Remove(known);
    }

    private static void Clear()
    {
        s_entries.Clear();
        s_order.Clear();
    }

    // 다시 스크롤하면 읽던 한 장만 마치고 쉰다. 멎으면 그때 보이는 줄부터 이어서 읽는다
    private static async void LoadRows()
    {
        if (s_loading || Next() is not { } entry) return;
        s_loading = true;
        using var work = BackgroundWork.Begin();
        for (Entry? next = entry; next is not null; next = s_quiet!.IsEnabled ? null : Next()) await LoadAsync(next);
        s_loading = false;
    }

    // 이미 지나간 줄의 그림은 읽지 않고 남겨 둔다. 다시 보이면 그때 읽는다
    private static Entry? Next()
    {
        foreach (var track in Rows?.Invoke() ?? [])
            if (s_entries.TryGetValue(track, out var known) && known.Value.Waiting) return known.Value;
        return null;
    }

    private static async Task LoadAsync(Entry entry)
    {
        entry.Waiting = false;
        try
        {
            int side = (int)Math.Ceiling(Side * Scale);
            if (await Task.Run(() => ReadAsync(entry.Track, side)) is not { } read) return;
            var image = new WriteableBitmap(read.Side, read.Side);
            read.Pixels.CopyTo(image.PixelBuffer);
            entry.Image = new Thumbnail(image);
        }
        catch (Exception) { return; }       // 깨진 그림이면 빈 앨범아트로 둔다
        // 읽는 사이에 밀려났거나 설정이 바뀌었으면 버린다
        if (s_entries.TryGetValue(entry.Track, out var now) && now.Value == entry) entry.Loaded?.Invoke();
    }

    // 가운데를 정사각형으로 잘라 side 크기로 줄인다. 원본이 더 작으면 키우지 않는다
    private static async Task<(byte[] Pixels, int Side)?> ReadAsync(Track track, int side)
    {
        if (await track.ReadArtAsync() is not { } bytes) return null;
        using var stream = new MemoryStream(bytes).AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        double ratio = Math.Min(1, (double)side / Math.Min(decoder.PixelWidth, decoder.PixelHeight));
        uint width = (uint)Math.Round(decoder.PixelWidth * ratio), height = (uint)Math.Round(decoder.PixelHeight * ratio), square = Math.Min(width, height);
        var transform = new BitmapTransform
        {
            ScaledWidth = width, ScaledHeight = height, InterpolationMode = BitmapInterpolationMode.Fant,
            Bounds = new() { X = (width - square) / 2, Y = (height - square) / 2, Width = square, Height = square },
        };
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
        return (pixels.DetachPixelData(), (int)square);
    }
}
