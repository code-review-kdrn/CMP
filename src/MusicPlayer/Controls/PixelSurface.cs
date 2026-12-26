using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Microsoft.Graphics.DirectX;
using Microsoft.UI.Composition;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct3D;
using Windows.Win32.Graphics.Direct3D11;
using WinRT;

namespace MusicPlayer.Controls;

/// <summary>
/// 픽셀을 직접 써 넣는 작은 그림. 매 프레임 바꿔도 가볍다.
/// WriteableBitmap은 바꿀 때마다 XAML이 하는 일이 많아서, 컴포지션 표면에 바로 올린다. UI 스레드에서만 쓴다.
/// </summary>
public sealed unsafe class PixelSurface
{
    // 장치 하나가 메모리를 수십 MB 쓰므로 모든 그림이 나눠 쓴다
    private static ID3D11DeviceContext? s_context;
    private static CompositionGraphicsDevice? s_graphics;
    private static int s_device;                    // 장치를 잃거나 새로 만들 때마다 늘어난다

    private readonly Compositor _compositor;
    private CompositionDrawingSurface? _surface;
    private int _device;                            // _surface를 만든 장치
    private int _width, _height;
    private bool _resized, _failed;                 // _failed: 장치를 만들지 못했다. 크기가 바뀔 때 다시 해 본다

    public PixelSurface(Compositor compositor, CompositionBitmapInterpolationMode interpolation)
    {
        _compositor = compositor;
        Brush = compositor.CreateSurfaceBrush();
        Brush.BitmapInterpolationMode = interpolation;
    }

    public CompositionSurfaceBrush Brush { get; }

    /// <summary>윗줄부터 차례로 이어진 픽셀. <see cref="Pack"/>으로 만든 값을 넣는다.</summary>
    public uint[] Pixels { get; private set; } = [];

    /// <summary>올린 적이 없거나, 그래픽 드라이버가 다시 시작되어 올린 그림을 잃었다.</summary>
    public bool Lost => _surface is null || _device != s_device;

    /// <summary>크기를 바꾸고 투명하게 비운다. 다음 <see cref="Upload"/>부터 화면에 나온다.</summary>
    public void Resize(int width, int height)
    {
        if (width == _width && height == _height) return;
        (_width, _height) = (width, height);
        Pixels = new uint[width * height];
        _resized = true;
        _failed = false;
    }

    /// <summary>Pixels를 화면에 내보낸다.</summary>
    public void Upload()
    {
        if (_failed || Pixels.Length == 0) return;
        try
        {
            if (Lost) Create();
            else if (_resized) _surface!.Resize(new SizeInt32(_width, _height));
            _resized = false;
            var interop = _surface!.As<IDrawingSurfaceInterop>();
            interop.BeginDraw(null, typeof(ID3D11Texture2D).GUID, out var texture, out var at);
            // 받은 그림은 여러 표면이 나눠 쓰는 큰 그림일 수 있어서, 알려 준 자리에만 쓴다
            var box = new D3D11_BOX { left = (uint)at.X, top = (uint)at.Y, right = (uint)(at.X + _width), bottom = (uint)(at.Y + _height), back = 1 };
            fixed (uint* pixels = Pixels) s_context!.UpdateSubresource((ID3D11Resource)texture, 0, &box, pixels, (uint)_width * 4, 0);
            interop.EndDraw();
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            // 그래픽 드라이버가 다시 시작되면 장치를 잃는다. 다음에 그릴 때 새로 만들고, 만드는 것부터 안 되면 그리지 않는다
            _failed = s_graphics is null;
            Release();
            (s_graphics, s_context) = (null, null);
            s_device++;
        }
    }

    /// <summary>그림이 쓰던 메모리를 돌려준다. 다시 Upload하면 새로 만든다.</summary>
    public void Release()
    {
        Brush.Surface = null;
        _surface?.Dispose();
        _surface = null;
    }

    /// <param name="color">파랑, 초록, 빨강, 불투명도 순서로 0~255. 색에는 불투명도가 곱해져 있어야 한다</param>
    public static uint Pack(Vector128<float> color)
    {
        var whole = Vector128.ConvertToInt32(color + Vector128.Create(0.5f));
        return Vector128.Narrow(Vector128.Narrow(whole, whole).AsUInt16(), Vector128<ushort>.Zero).AsUInt32()[0];
    }

    private void Create()
    {
        Release();
        if (s_graphics is null) CreateDevice();
        _surface = s_graphics!.CreateDrawingSurface(new(_width, _height), DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        _device = s_device;
        Brush.Surface = _surface;
    }

    private void CreateDevice()
    {
        HRESULT Create(D3D_DRIVER_TYPE driver, out ID3D11Device device) => PInvoke.D3D11CreateDevice(null, driver, HMODULE.Null,
            D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT, null, 0, PInvoke.D3D11_SDK_VERSION, out device, null, out s_context);

        if (Create(D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, out var device).Failed)
            Create(D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_WARP, out device).ThrowOnFailure();
        _compositor.As<ICompositorInterop>().CreateGraphicsDevice(device, out nint made);
        s_graphics = CompositionGraphicsDevice.FromAbi(made);
        Marshal.Release(made);
        s_device++;
    }

    [ComImport, Guid("FAB19398-6D19-4D8A-B752-8F096C396069"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorInterop
    {
        void CreateGraphicsDevice([MarshalAs(UnmanagedType.IUnknown)] object renderingDevice, out nint result);
    }

    [ComImport, Guid("2D6355C2-AD57-4EAE-92E4-4C3EFF65D578"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDrawingSurfaceInterop
    {
        void BeginDraw(RECT* updateRect, in Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object updateObject, out System.Drawing.Point updateOffset);
        void EndDraw();
    }
}
