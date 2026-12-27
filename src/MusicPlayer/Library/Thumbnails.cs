using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;

namespace MusicPlayer.Library;

/// <summary>
/// 목록용 작은 앨범아트. 화면에 보일 때 파일에서 읽고, 최근에 보인 것만 남긴다. UI 스레드에서만 쓴다.
/// BitmapImage는 작게 보여줘도 원본 파일의 내용을 계속 쥐고 있어 곡이 많으면 메모리가 크게 늘어난다. 그래서 직접 줄인 그림만 넘긴다.
/// </summary>
public static class Thumbnails
{
    private const int Side = 60;        // PlaylistView.xaml의 앨범아트 크기
    private const int Keep = 500;       // 한 화면에 보이는 줄 수보다 훨씬 많아야 한다

    private sealed class Entry(Track track)
    {
        public Track Track => track;
        public ImageSource? Image { get; set; }
    }

    private static readonly Dictionary<Track, LinkedListNode<Entry>> s_entries = [];
    private static readonly LinkedList<Entry> s_order = [];     // 앞이 가장 오래전에 보인 것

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

    /// <summary>그림을 돌려준다. 아직 없으면 null을 돌려주고 읽기 시작해, 다 읽으면 loaded를 부른다.</summary>
    public static ImageSource? Get(Track track, Action loaded)
    {
        if (!Shown) return null;
        if (s_entries.TryGetValue(track, out var known))
        {
            s_order.Remove(known);
            s_order.AddLast(known);
            return known.Value.Image;
        }
        var entry = new Entry(track);
        s_entries.Add(track, s_order.AddLast(entry));
        if (s_order.Count > Keep)
        {
            s_entries.Remove(s_order.First!.Value.Track);
            s_order.RemoveFirst();
        }
        Load(entry, loaded);
        return null;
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

    private static async void Load(Entry entry, Action loaded)
    {
        using var work = BackgroundWork.Begin();
        try
        {
            int side = (int)Math.Ceiling(Side * Scale);
            if (await Task.Run(() => ReadAsync(entry.Track, side)) is not { } bitmap) return;
            var image = new SoftwareBitmapSource();
            await image.SetBitmapAsync(bitmap);     // 그래픽 장치가 초기화되면 다시 쓰므로 bitmap은 닫지 않는다
            entry.Image = image;
        }
        catch (Exception) { return; }       // 깨진 그림이면 빈 앨범아트로 둔다
        // 읽는 사이에 밀려났거나 설정이 바뀌었으면 버린다
        if (s_entries.TryGetValue(entry.Track, out var now) && now.Value == entry) loaded();
    }

    // 가운데를 정사각형으로 잘라 side 크기로 줄인다. 원본이 더 작으면 키우지 않는다
    private static async Task<SoftwareBitmap?> ReadAsync(Track track, int side)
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
        return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
    }
}
