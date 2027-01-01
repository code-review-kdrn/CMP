using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

namespace MusicPlayer.WindowTests;

/// <summary>창의 그림. 다른 창에 가려져 있어도 이 창만 찍힌다.</summary>
internal sealed class Shot
{
    private readonly int[] _pixels;
    public int Width { get; }
    public int Height { get; }
    private readonly int _left, _top;

    private Shot(int[] pixels, int width, int height, int left, int top) => (_pixels, Width, Height, _left, _top) = (pixels, width, height, left, top);

    /// <summary>찍는다. PC가 잠겨 있으면 Windows가 창 안쪽을 그리지 않으므로 이 시험을 건너뛴다.</summary>
    public static Shot Of(nint window)
    {
        SkipIfLocked();
        D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out nint d3d, out _, out nint context);
        Marshal.QueryInterface(d3d, new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), out nint dxgi);
        CreateDirect3D11DeviceFromDXGIDevice(dxgi, out nint raw);
        var device = WinRT.MarshalInterface<IDirect3DDevice>.FromAbi(raw);
        try
        {
            var item = GraphicsCaptureItem.TryCreateFromWindowId(new() { Value = (ulong)window });
            Assert.IsNotNull(item, "창을 찍을 수 없음");
            using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
            using var session = pool.CreateCaptureSession(item);
            (session.IsBorderRequired, session.IsCursorCaptureEnabled) = (false, false);
            using var arrived = new AutoResetEvent(false);
            pool.FrameArrived += (_, _) => arrived.Set();
            session.StartCapture();
            Assert.IsTrue(arrived.WaitOne(3000), "창의 그림이 오지 않음");
            using var frame = pool.TryGetNextFrame();
            using var bitmap = SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface).AsTask().Result;
            var bytes = new Windows.Storage.Streams.Buffer((uint)(bitmap.PixelWidth * bitmap.PixelHeight * 4));
            bitmap.CopyToBuffer(bytes);
            var pixels = new int[bitmap.PixelWidth * bitmap.PixelHeight];
            System.Buffer.BlockCopy(bytes.ToArray(), 0, pixels, 0, pixels.Length * 4);
            DwmGetWindowAttribute(window, 9, out var seen, 16);        // 보이지 않는 테두리를 뺀 자리. 찍은 그림과 같다
            return new(pixels, bitmap.PixelWidth, bitmap.PixelHeight, seen.Left, seen.Top);
        }
        finally { Marshal.Release(raw); Marshal.Release(dxgi); Marshal.Release(context); Marshal.Release(d3d); }
    }

    public static void SkipIfLocked()
    {
        int session = Process.GetCurrentProcess().SessionId;
        if (Process.GetProcessesByName("LogonUI").Any(p => p.SessionId == session)) Assert.Inconclusive("PC가 잠겨 있어 그림을 볼 수 없습니다. 잠금을 풀고 다시 시험하세요.");
    }

    public (int R, int G, int B) this[int x, int y] => At(_pixels[y * Width + x]);
    private static (int R, int G, int B) At(int p) => ((p >> 16) & 255, (p >> 8) & 255, p & 255);

    /// <summary>화면 좌표로 잡은 자리에서 조건에 맞는 점의 비율.</summary>
    public double Share((int Left, int Top, int Right, int Bottom) area, Func<(int R, int G, int B), bool> match)
    {
        int found = 0, all = 0;
        foreach (var p in In(area)) { all++; if (match(p)) found++; }
        return all == 0 ? 0 : (double)found / all;
    }

    public double Brightness((int Left, int Top, int Right, int Bottom) area) => In(area).Average(p => (p.R + p.G + p.B) / 3.0);
    public (double R, double G, double B) Average((int Left, int Top, int Right, int Bottom) area) { var all = In(area).ToList(); return (all.Average(p => p.R), all.Average(p => p.G), all.Average(p => p.B)); }

    /// <summary>그 자리에서 달라진 점의 수.</summary>
    public int Changed(Shot other, (int Left, int Top, int Right, int Bottom) area) =>
        In(area).Zip(other.In(area)).Count(p => Math.Abs(p.First.R - p.Second.R) + Math.Abs(p.First.G - p.Second.G) + Math.Abs(p.First.B - p.Second.B) > 24);

    private IEnumerable<(int R, int G, int B)> In((int Left, int Top, int Right, int Bottom) area)
    {
        for (int y = Math.Max(0, area.Top - _top); y < Math.Min(Height, area.Bottom - _top); y++)
            for (int x = Math.Max(0, area.Left - _left); x < Math.Min(Width, area.Right - _left); x++) yield return this[x, y];
    }

    public void Save(string path)
    {
        using var file = new BinaryWriter(File.Create(path));
        file.Write("BM"u8); file.Write(54 + _pixels.Length * 4); file.Write(0); file.Write(54);
        file.Write(40); file.Write(Width); file.Write(-Height); file.Write((short)1); file.Write((short)32); file.Write(new byte[24]);
        file.Write(MemoryMarshal.AsBytes(_pixels.AsSpan()));
    }

    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(nint adapter, int type, nint software, uint flags, nint levels, uint count, uint sdk, out nint device, out int level, out nint context);
    [DllImport("d3d11.dll")] private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi, out nint device);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out Native.Rect value, int size);
}
