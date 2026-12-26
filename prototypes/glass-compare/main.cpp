// 유리 효과 비교 데모: A(Windows Acrylic) / B(단순 투명) / C(화면 캡처 + 셰이더)
#define UNICODE
#define _UNICODE
#define NOMINMAX
#include <windows.h>
#include <windowsx.h>
#include <commctrl.h>
#include <dwmapi.h>
#include <d3d11.h>
#include <dxgi1_3.h>
#include <d3dcompiler.h>
#include <dcomp.h>
#include <wrl/client.h>
#include <objidl.h>
#include <algorithm>
using std::min;
using std::max;
#include <gdiplus.h>
#include <atomic>
#include <cstdio>
#include <string>
#include <thread>
#include <vector>

#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "comctl32.lib")
#pragma comment(lib, "dwmapi.lib")
#pragma comment(lib, "d3d11.lib")
#pragma comment(lib, "dxgi.lib")
#pragma comment(lib, "d3dcompiler.lib")
#pragma comment(lib, "dcomp.lib")
#pragma comment(lib, "gdiplus.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(linker, "/manifestdependency:\"type='win32' name='Microsoft.Windows.Common-Controls' version='6.0.0.0' processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*'\"")

using Microsoft::WRL::ComPtr;

// ---------------------------------------------------------------- 설정값
constexpr int kPanelW = 680, kPanelH = 420, kMargin = 24, kPad = 80;

struct SliderDef { const wchar_t* name; int lo, hi, init; };
const SliderDef kSliders[] = {
    { L"투명도 (A·B·C)",      0, 100, 88 },
    { L"블러 (C)",            0,  40,  6 },
    { L"굴절 (C)",            0,  70, 40 },
    { L"테두리 광택 (B·C)",   0, 100, 70 },
    { L"배경 밝기 (C)",      30, 130, 95 },
};
constexpr int kSliderCount = _countof(kSliders);
std::atomic<int> g_val[kSliderCount];
std::atomic<bool> g_dirty{ true }, g_run{ true }, g_shot{ false };
std::atomic<int> g_fps{ 0 };
std::atomic<HRESULT> g_error{ S_OK };
HWND g_ctrl, g_stat, g_label[kSliderCount], g_track[kSliderCount];
constexpr UINT WM_SHOTDONE = WM_APP + 1;

const char* kShader = R"(
cbuffer P : register(b0) {
  float2 win; float2 origin;      // 창 크기, 가상 데스크톱 내 창 위치
  float2 desk; float2 region;     // 데스크톱 텍스처 크기, 블러 영역 크기
  float margin, radius, mode, pad;
  float tint, sigma, refr, rim;
  float light, dirX, dirY, unused;
};
Texture2D tDesk : register(t0);
Texture2D tBlur : register(t1);
Texture2D tText : register(t2);
SamplerState s : register(s0);

float4 VS(uint id : SV_VertexID) : SV_Position {
  float2 uv = float2((id << 1) & 2, id & 2);
  return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}

// 절반 해상도 분리형 가우시안. 1차(가로)는 데스크톱, 2차(세로)는 1차 결과를 읽는다.
float4 PSBlur(float4 pos : SV_Position) : SV_Target {
  float sg = max(sigma * 0.5, 0.35);
  int n = min((int)ceil(sg * 3), 60);
  float3 c = 0; float w = 0;
  [loop] for (int i = -n; i <= n; i++) {
    float k = exp(-0.5 * i * i / (sg * sg));
    float2 q = pos.xy + float2(dirX, dirY) * i;
    float2 uv = dirX > 0 ? (origin - pad + q * 2) / desk : q * 2 / region;
    c += tDesk.SampleLevel(s, uv, 0).rgb * k; w += k;
  }
  return float4(c / w, 1);
}

// 직전에 그린 뒤 화면(tBlur 슬롯)과 다른 픽셀만 통과시켜 실제 변화 여부를 센다
float4 PSDiff(float4 pos : SV_Position) : SV_Target {
  int2 q = int2(origin - pad) + int2(pos.xy) * 2;
  [unroll] for (int i = 0; i < 4; i++) {
    int3 k = int3(q + int2(i & 1, i >> 1), 0);
    if (any(tDesk.Load(k).rgb != tBlur.Load(k).rgb)) return 1;
  }
  discard;
  return 0;
}

float sdBox(float2 p, float2 b, float r) {
  float2 q = abs(p) - b + r;
  return length(max(q, 0)) + min(max(q.x, q.y), 0) - r;
}
float3 fetch(float2 p) {
  float3 a = tDesk.SampleLevel(s, (origin + p) / desk, 0).rgb;
  float3 b = tBlur.SampleLevel(s, (p + pad) / region, 0).rgb;
  return lerp(a, b, saturate(sigma / 2));
}

float4 PSPanel(float4 pos : SV_Position) : SV_Target {
  float2 p = pos.xy, c = p - win * 0.5, h = win * 0.5 - margin;
  float text = tText.Load(int3(p, 0)).r * 0.95;
  float halo = 0;                         // 밝은 배경에서도 글자가 읽히도록 어두운 번짐
  [unroll] for (int y = -3; y <= 3; y++) [unroll] for (int x = -3; x <= 3; x++)
    halo += tText.Load(int3(p + float2(x, y), 0)).r * exp(-(x * x + y * y) / 5.0);
  halo = saturate(halo * 0.16) * 0.6;
  float3 tcol = float3(0.90, 0.94, 1.0);

  if (mode < 0.5) {                       // A: 블러는 DWM이 처리, 여기서는 색만 얹는다
    float4 o = float4(tcol * tint, tint);
    return lerp(lerp(o, float4(0, 0, 0, 1), halo), float4(1, 1, 1, 1), text);
  }

  float d = sdBox(c, h, radius);
  float cover = saturate(0.5 - d);
  float2 e = float2(0.5, 0);
  float2 n = normalize(float2(sdBox(c + e.xy, h, radius) - sdBox(c - e.xy, h, radius),
                              sdBox(c + e.yx, h, radius) - sdBox(c - e.yx, h, radius)) + 1e-5);
  float inner = max(-d, 0);

  // 테두리 하이라이트: 좌상단/우하단 빛 + 안쪽 이중선
  float lit = 0.25 + 0.75 * pow(abs(dot(n, normalize(float2(0.6, 0.8)))), 3);
  float line1 = smoothstep(2.2, 0.6, inner);
  float line2 = smoothstep(1.6, 0.0, abs(inner - 9)) * 0.35;
  float glow  = exp(-inner / 7) * 0.22;
  float spec = saturate((line1 + line2 + glow) * lit * rim);

  float4 o;
  if (mode < 1.5) {                       // B: 뒤 화면을 읽지 않고 색과 테두리만
    o = float4(tcol * tint, tint);
  } else {                                // C: 뒤 화면을 굴절/블러해서 직접 그린다
    float t = saturate(1 - inner / 34);
    float bend = 1 - sqrt(saturate(1 - t * t));
    float2 off = -n * bend * refr;
    float3 g;
    g.r = fetch(p + off * 0.90).r;
    g.g = fetch(p + off).g;
    g.b = fetch(p + off * 1.10).b;
    g = saturate(g * light);
    g = lerp(g, tcol, tint);
    o = float4(g, 1);
  }
  o = o * (1 - spec) + float4(1, 1, 1, 1) * spec;
  o = lerp(lerp(o, float4(0, 0, 0, 1), halo), float4(1, 1, 1, 1), text);
  o *= cover;

  float ds = sdBox(c - float2(0, 5), h, radius);     // 바깥 그림자
  float edge = saturate(min(min(p.x, p.y), min(win.x - p.x, win.y - p.y)) / 10);
  float sh = 0.30 * exp(-max(ds, 0) / 7) * (1 - cover) * edge;
  o.a += sh;
  return o;
}
)";

struct Params {
    float win[2], origin[2], desk[2], region[2];
    float margin, radius, mode, pad;
    float tint, sigma, refr, rim;
    float light, dirX, dirY, unused;
};

struct Panel {
    HWND hwnd = nullptr;
    int mode = 0, margin = 0, w = 0, h = 0;
    ComPtr<IDXGISwapChain1> swap;
    ComPtr<IDCompositionTarget> target;
    ComPtr<IDCompositionVisual> visual;
    ComPtr<ID3D11ShaderResourceView> text;
};
Panel g_panel[3];

// ---------------------------------------------------------------- 렌더러
struct Failed { HRESULT hr; };
void Check(HRESULT hr) { if (FAILED(hr)) throw Failed{ hr }; }

struct Capture {
    ComPtr<IDXGIOutput1> output;
    ComPtr<IDXGIOutputDuplication> dup;
    RECT rc{};
    bool first = true;
    ULONGLONG retryAt = 0;
};

struct Renderer {
    ComPtr<ID3D11Device> dev;
    ComPtr<ID3D11DeviceContext> ctx;
    ComPtr<IDCompositionDevice> dcomp;
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> psBlur, psPanel, psDiff;
    ComPtr<ID3D11Buffer> cb;
    ComPtr<ID3D11SamplerState> samp;
    ComPtr<ID3D11Texture2D> desk, prev;
    ComPtr<ID3D11Query> query;
    ComPtr<ID3D11ShaderResourceView> deskSrv, prevSrv, blurSrv[2];
    ComPtr<ID3D11RenderTargetView> blurRtv[2];
    std::vector<Capture> caps;
    int vx = 0, vy = 0, vw = 0, vh = 0, rw = 0, rh = 0;

    ComPtr<ID3DBlob> Compile(const char* entry, const char* target) {
        ComPtr<ID3DBlob> code, err;
        HRESULT hr = D3DCompile(kShader, strlen(kShader), nullptr, nullptr, nullptr, entry, target,
                                D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &code, &err);
        if (err) OutputDebugStringA((char*)err->GetBufferPointer());
        Check(hr);
        return code;
    }

    ComPtr<ID3D11ShaderResourceView> MakeText(const Panel& p, const wchar_t* title, const wchar_t* sub) {
        BITMAPINFO bi{};
        bi.bmiHeader = { sizeof(BITMAPINFOHEADER), p.w, -p.h, 1, 32, BI_RGB };
        void* bits = nullptr;
        HDC dc = CreateCompatibleDC(nullptr);
        HBITMAP bmp = CreateDIBSection(dc, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
        HGDIOBJ oldBmp = SelectObject(dc, bmp);
        SetBkMode(dc, TRANSPARENT);
        SetTextColor(dc, RGB(255, 255, 255));
        auto draw = [&](const wchar_t* s, int size, int weight, int y) {
            HFONT f = CreateFontW(-size, 0, 0, 0, weight, 0, 0, 0, DEFAULT_CHARSET, 0, 0,
                                  ANTIALIASED_QUALITY, 0, L"Malgun Gothic");
            HGDIOBJ old = SelectObject(dc, f);
            RECT r{ p.margin + 30, p.margin + y, p.w - p.margin - 30, p.h };
            DrawTextW(dc, s, -1, &r, DT_LEFT | DT_TOP | DT_SINGLELINE);
            SelectObject(dc, old);
            DeleteObject(f);
        };
        draw(title, 26, FW_BOLD, 26);
        draw(sub, 15, FW_NORMAL, 66);
        GdiFlush();
        D3D11_TEXTURE2D_DESC td{ (UINT)p.w, (UINT)p.h, 1, 1, DXGI_FORMAT_B8G8R8A8_UNORM, { 1, 0 },
                                 D3D11_USAGE_IMMUTABLE, D3D11_BIND_SHADER_RESOURCE, 0, 0 };
        D3D11_SUBRESOURCE_DATA sd{ bits, (UINT)p.w * 4, 0 };
        ComPtr<ID3D11Texture2D> tex;
        HRESULT hr = dev->CreateTexture2D(&td, &sd, &tex);
        SelectObject(dc, oldBmp);
        DeleteObject(bmp);
        DeleteDC(dc);
        Check(hr);
        ComPtr<ID3D11ShaderResourceView> srv;
        Check(dev->CreateShaderResourceView(tex.Get(), nullptr, &srv));
        return srv;
    }

    void Init() {
        Check(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                                nullptr, 0, D3D11_SDK_VERSION, &dev, nullptr, &ctx));
        ComPtr<IDXGIDevice1> dxgi;
        Check(dev.As(&dxgi));
        dxgi->SetMaximumFrameLatency(1);
        ComPtr<IDXGIAdapter> adapter;
        Check(dxgi->GetAdapter(&adapter));
        ComPtr<IDXGIFactory2> factory;
        Check(adapter->GetParent(IID_PPV_ARGS(&factory)));
        Check(DCompositionCreateDevice(dxgi.Get(), IID_PPV_ARGS(&dcomp)));

        auto v = Compile("VS", "vs_5_0"), b = Compile("PSBlur", "ps_5_0"), q = Compile("PSPanel", "ps_5_0");
        Check(dev->CreateVertexShader(v->GetBufferPointer(), v->GetBufferSize(), nullptr, &vs));
        Check(dev->CreatePixelShader(b->GetBufferPointer(), b->GetBufferSize(), nullptr, &psBlur));
        Check(dev->CreatePixelShader(q->GetBufferPointer(), q->GetBufferSize(), nullptr, &psPanel));
        auto df = Compile("PSDiff", "ps_5_0");
        Check(dev->CreatePixelShader(df->GetBufferPointer(), df->GetBufferSize(), nullptr, &psDiff));
        CD3D11_QUERY_DESC qd(D3D11_QUERY_OCCLUSION);
        Check(dev->CreateQuery(&qd, &query));
        CD3D11_BUFFER_DESC cbd(sizeof(Params), D3D11_BIND_CONSTANT_BUFFER);
        Check(dev->CreateBuffer(&cbd, nullptr, &cb));
        CD3D11_SAMPLER_DESC sd{ CD3D11_DEFAULT() };
        Check(dev->CreateSamplerState(&sd, &samp));

        vx = GetSystemMetrics(SM_XVIRTUALSCREEN); vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
        vw = GetSystemMetrics(SM_CXVIRTUALSCREEN); vh = GetSystemMetrics(SM_CYVIRTUALSCREEN);
        CD3D11_TEXTURE2D_DESC dd(DXGI_FORMAT_B8G8R8A8_UNORM, vw, vh, 1, 1,
                                 D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET);
        Check(dev->CreateTexture2D(&dd, nullptr, &desk));
        Check(dev->CreateShaderResourceView(desk.Get(), nullptr, &deskSrv));
        Check(dev->CreateTexture2D(&dd, nullptr, &prev));
        Check(dev->CreateShaderResourceView(prev.Get(), nullptr, &prevSrv));

        rw = g_panel[2].w + kPad * 2; rh = g_panel[2].h + kPad * 2;
        for (int i = 0; i < 2; i++) {
            CD3D11_TEXTURE2D_DESC bd(DXGI_FORMAT_R16G16B16A16_FLOAT, rw / 2, rh / 2, 1, 1,
                                     D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET);
            ComPtr<ID3D11Texture2D> t;
            Check(dev->CreateTexture2D(&bd, nullptr, &t));
            Check(dev->CreateShaderResourceView(t.Get(), nullptr, &blurSrv[i]));
            Check(dev->CreateRenderTargetView(t.Get(), nullptr, &blurRtv[i]));
        }

        const wchar_t* titles[] = { L"A", L"B", L"C" };
        const wchar_t* subs[] = { L"Windows 기본 Acrylic", L"단순 투명 + 테두리", L"화면 캡처 + 셰이더 (블러 · 굴절)" };
        for (int i = 0; i < 3; i++) {
            Panel& p = g_panel[i];
            DXGI_SWAP_CHAIN_DESC1 sc{};
            sc.Width = p.w; sc.Height = p.h;
            sc.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
            sc.SampleDesc.Count = 1;
            sc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
            sc.BufferCount = 2;
            sc.Scaling = DXGI_SCALING_STRETCH;
            sc.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD;
            sc.AlphaMode = DXGI_ALPHA_MODE_PREMULTIPLIED;
            Check(factory->CreateSwapChainForComposition(dev.Get(), &sc, nullptr, &p.swap));
            Check(dcomp->CreateTargetForHwnd(p.hwnd, TRUE, &p.target));
            Check(dcomp->CreateVisual(&p.visual));
            Check(p.visual->SetContent(p.swap.Get()));
            Check(p.target->SetRoot(p.visual.Get()));
            p.text = MakeText(p, titles[i], subs[i]);
        }
        Check(dcomp->Commit());

        ComPtr<IDXGIOutput> out;
        for (UINT i = 0; adapter->EnumOutputs(i, out.ReleaseAndGetAddressOf()) == S_OK; i++) {
            DXGI_OUTPUT_DESC od;
            out->GetDesc(&od);
            Capture c;
            c.rc = od.DesktopCoordinates;
            if (SUCCEEDED(out.As(&c.output))) caps.push_back(c);
        }
    }

    // 뒤 화면을 갱신하고, C 패널 근처가 바뀌었으면 true
    bool Grab(const RECT& watch) {
        bool changed = false;
        for (Capture& c : caps) {
            if (!c.dup) {
                if (GetTickCount64() < c.retryAt) continue;
                c.retryAt = GetTickCount64() + 500;
                c.first = true;
                if (FAILED(c.output->DuplicateOutput(dev.Get(), &c.dup))) continue;
            }
            DXGI_OUTDUPL_FRAME_INFO fi;
            ComPtr<IDXGIResource> res;
            HRESULT hr = c.dup->AcquireNextFrame(c.first ? 100 : 0, &fi, &res);
            if (hr == DXGI_ERROR_WAIT_TIMEOUT) continue;
            if (FAILED(hr)) { c.dup.Reset(); continue; }
            if (c.first || fi.LastPresentTime.QuadPart) {
                ComPtr<ID3D11Texture2D> tex;
                res.As(&tex);
                D3D11_TEXTURE2D_DESC td;
                tex->GetDesc(&td);
                if (td.Format == DXGI_FORMAT_B8G8R8A8_UNORM)
                    ctx->CopySubresourceRegion(desk.Get(), 0, c.rc.left - vx, c.rc.top - vy, 0, tex.Get(), 0, nullptr);
                bool hit = c.first;
                if (!hit && fi.TotalMetadataBufferSize) {
                    std::vector<BYTE> buf(fi.TotalMetadataBufferSize);
                    UINT got = 0;
                    auto test = [&](RECT r) {
                        OffsetRect(&r, c.rc.left, c.rc.top);
                        RECT x;
                        if (IntersectRect(&x, &r, &watch)) hit = true;
                    };
                    if (SUCCEEDED(c.dup->GetFrameDirtyRects((UINT)buf.size(), (RECT*)buf.data(), &got)))
                        for (UINT k = 0; k < got / sizeof(RECT); k++) test(((RECT*)buf.data())[k]);
                    if (SUCCEEDED(c.dup->GetFrameMoveRects((UINT)buf.size(), (DXGI_OUTDUPL_MOVE_RECT*)buf.data(), &got)))
                        for (UINT k = 0; k < got / sizeof(DXGI_OUTDUPL_MOVE_RECT); k++)
                            test(((DXGI_OUTDUPL_MOVE_RECT*)buf.data())[k].DestinationRect);
                }
                changed |= hit;
                c.first = false;
            }
            c.dup->ReleaseFrame();
        }
        return changed;
    }

    void Pass(ID3D11RenderTargetView* rtv, int w, int h, ID3D11PixelShader* ps, const Params& pr,
              ID3D11ShaderResourceView* a, ID3D11ShaderResourceView* b, ID3D11ShaderResourceView* c) {
        ID3D11ShaderResourceView* none[3]{};
        ctx->PSSetShaderResources(0, 3, none);
        ctx->OMSetRenderTargets(1, &rtv, nullptr);
        CD3D11_VIEWPORT vp(0.f, 0.f, (float)w, (float)h);
        ctx->RSSetViewports(1, &vp);
        ctx->UpdateSubresource(cb.Get(), 0, nullptr, &pr, 0, 0);
        ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(vs.Get(), nullptr, 0);
        ctx->PSSetShader(ps, nullptr, 0);
        ctx->PSSetConstantBuffers(0, 1, cb.GetAddressOf());
        ctx->PSSetSamplers(0, 1, samp.GetAddressOf());
        ID3D11ShaderResourceView* srv[3]{ a, b, c };
        ctx->PSSetShaderResources(0, 3, srv);
        ctx->Draw(3, 0);
    }

    // C를 그리면 DWM이 그 영역을 "변경됨"으로 통보하므로, 픽셀을 비교해 자기 자신이 만든 통보를 걸러낸다
    bool Differs(const RECT& wr) {
        Params pr{};
        pr.origin[0] = (float)(wr.left - vx); pr.origin[1] = (float)(wr.top - vy);
        pr.pad = (float)kPad;
        ctx->Begin(query.Get());
        Pass(blurRtv[0].Get(), rw / 2, rh / 2, psDiff.Get(), pr, deskSrv.Get(), prevSrv.Get(), nullptr);
        ctx->End(query.Get());
        UINT64 n = 0;
        HRESULT hr;
        while ((hr = ctx->GetData(query.Get(), &n, sizeof n, 0)) == S_FALSE) YieldProcessor();
        Check(hr);
        return n > 0;
    }

    void Draw(Panel& p, const RECT& wr, bool shot) {
        Params pr{};
        pr.win[0] = (float)p.w; pr.win[1] = (float)p.h;
        pr.origin[0] = (float)(wr.left - vx); pr.origin[1] = (float)(wr.top - vy);
        pr.desk[0] = (float)vw; pr.desk[1] = (float)vh;
        pr.region[0] = (float)rw; pr.region[1] = (float)rh;
        pr.margin = (float)p.margin; pr.radius = 30; pr.mode = (float)p.mode; pr.pad = (float)kPad;
        pr.tint = (100 - g_val[0]) / 100.f;
        pr.sigma = (float)g_val[1]; pr.refr = (float)g_val[2];
        pr.rim = g_val[3] / 100.f; pr.light = g_val[4] / 100.f;
        if (p.mode == 2) {
            pr.dirX = 1; pr.dirY = 0;
            Pass(blurRtv[0].Get(), rw / 2, rh / 2, psBlur.Get(), pr, deskSrv.Get(), nullptr, nullptr);
            pr.dirX = 0; pr.dirY = 1;
            Pass(blurRtv[1].Get(), rw / 2, rh / 2, psBlur.Get(), pr, blurSrv[0].Get(), nullptr, nullptr);
        }
        ComPtr<ID3D11Texture2D> bb;
        Check(p.swap->GetBuffer(0, IID_PPV_ARGS(&bb)));
        ComPtr<ID3D11RenderTargetView> rtv;
        Check(dev->CreateRenderTargetView(bb.Get(), nullptr, &rtv));
        Pass(rtv.Get(), p.w, p.h, psPanel.Get(), pr, deskSrv.Get(), blurSrv[1].Get(), p.text.Get());
        if (shot) SaveShot(bb.Get(), wr);
        Check(p.swap->Present(p.mode == 2 ? 1 : 0, 0));
    }

    std::vector<BYTE> Read(ID3D11Texture2D* t, UINT& w, UINT& h) {
        D3D11_TEXTURE2D_DESC d;
        t->GetDesc(&d);
        w = d.Width; h = d.Height;
        d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; d.MiscFlags = 0;
        ComPtr<ID3D11Texture2D> st;
        Check(dev->CreateTexture2D(&d, nullptr, &st));
        ctx->CopyResource(st.Get(), t);
        D3D11_MAPPED_SUBRESOURCE m;
        Check(ctx->Map(st.Get(), 0, D3D11_MAP_READ, 0, &m));
        std::vector<BYTE> out(w * h * 4);
        for (UINT y = 0; y < h; y++) memcpy(&out[y * w * 4], (BYTE*)m.pData + y * m.RowPitch, w * 4);
        ctx->Unmap(st.Get(), 0);
        return out;
    }

    // C는 일반 캡처에 안 찍히므로, 캡처한 뒤 화면 위에 C를 합성해 저장한다. 데모 창들이 있는 영역만 남긴다.
    void SaveShot(ID3D11Texture2D* c, const RECT& wr) {
        UINT dw, dh, cw, ch;
        auto D = Read(desk.Get(), dw, dh);
        auto C = Read(c, cw, ch);
        for (UINT y = 0; y < ch; y++) for (UINT x = 0; x < cw; x++) {
            int X = wr.left - vx + (int)x, Y = wr.top - vy + (int)y;
            if (X < 0 || Y < 0 || X >= (int)dw || Y >= (int)dh) continue;
            BYTE *s = &C[(y * cw + x) * 4], *d = &D[((size_t)Y * dw + X) * 4];
            for (int k = 0; k < 3; k++) d[k] = (BYTE)min(255, s[k] + d[k] * (255 - s[3]) / 255);
        }
        RECT u{};
        for (HWND h : { g_panel[0].hwnd, g_panel[1].hwnd, g_panel[2].hwnd, g_ctrl }) {
            RECT r; GetWindowRect(h, &r); UnionRect(&u, &u, &r);
        }
        InflateRect(&u, 20, 20);
        OffsetRect(&u, -vx, -vy);
        RECT full{ 0, 0, (LONG)dw, (LONG)dh }, crop;
        IntersectRect(&crop, &u, &full);
        wchar_t path[MAX_PATH];
        GetModuleFileNameW(nullptr, path, MAX_PATH);
        *wcsrchr(path, L'\\') = 0;
        wcscat_s(path, L"\\compare.png");
        Gdiplus::Bitmap bmp(crop.right - crop.left, crop.bottom - crop.top, dw * 4, PixelFormat32bppRGB,
                            &D[((size_t)crop.top * dw + crop.left) * 4]);
        CLSID png;
        CLSIDFromString(L"{557CF406-1A04-11D3-9A73-0000F81EF32E}", &png);
        bool ok = bmp.Save(path, &png) == Gdiplus::Ok;
        PostMessageW(g_ctrl, WM_SHOTDONE, ok, 0);
    }

    void Loop() {
        RECT last{};
        int frames = 0;
        ULONGLONG t0 = GetTickCount64();
        while (g_run) {
            RECT wr;
            GetWindowRect(g_panel[2].hwnd, &wr);
            RECT watch = wr;
            InflateRect(&watch, kPad, kPad);
            bool redraw = Grab(watch) && Differs(wr);
            if (!EqualRect(&wr, &last)) { last = wr; redraw = true; }
            if (g_dirty.exchange(false)) {
                redraw = true;
                RECT r;
                for (int i = 0; i < 2; i++) { GetWindowRect(g_panel[i].hwnd, &r); Draw(g_panel[i], r, false); }
            }
            bool shot = g_shot.exchange(false);
            if (redraw || shot) { Draw(g_panel[2], wr, shot); ctx->CopyResource(prev.Get(), desk.Get()); frames++; }
            else Sleep(3);
            ULONGLONG now = GetTickCount64();
            if (now - t0 >= 1000) { g_fps = (int)(frames * 1000 / (now - t0)); frames = 0; t0 = now; }
        }
    }
};

void RenderThread() {
    CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    try { Renderer r; r.Init(); r.Loop(); }
    catch (Failed f) { g_error = f.hr; }
    CoUninitialize();
}

// ---------------------------------------------------------------- 창
void EnableAcrylic(HWND h) {
    // 색 농도를 직접 정할 수 있는 비공개 API. 정식 앱에서는 WinUI DesktopAcrylicController 로 대체 가능.
    struct Accent { int state, flags; DWORD color; int anim; } a{ 4, 0, 0x01000000, 0 };
    struct Data { int attr; void* p; SIZE_T n; } d{ 19, &a, sizeof a };
    auto fn = (BOOL(WINAPI*)(HWND, Data*))GetProcAddress(GetModuleHandleW(L"user32"), "SetWindowCompositionAttribute");
    if (fn) fn(h, &d);
    DWM_WINDOW_CORNER_PREFERENCE c = DWMWCP_ROUND;
    DwmSetWindowAttribute(h, DWMWA_WINDOW_CORNER_PREFERENCE, &c, sizeof c);
}

LRESULT CALLBACK PanelProc(HWND h, UINT m, WPARAM w, LPARAM l) {
    switch (m) {
    case WM_NCHITTEST: return HTCAPTION;                 // 아무 데나 잡고 끌기
    case WM_NCLBUTTONDBLCLK: return 0;
    case WM_KEYDOWN: if (w == VK_ESCAPE) PostMessageW(g_ctrl, WM_CLOSE, 0, 0); return 0;
    case WM_CLOSE: PostMessageW(g_ctrl, WM_CLOSE, 0, 0); return 0;
    }
    return DefWindowProcW(h, m, w, l);
}

void ShowValue(int i) {
    wchar_t s[80];
    swprintf_s(s, L"%s  %d", kSliders[i].name, (int)g_val[i]);
    SetWindowTextW(g_label[i], s);
}

LRESULT CALLBACK CtrlProc(HWND h, UINT m, WPARAM w, LPARAM l) {
    switch (m) {
    case WM_HSCROLL:
        for (int i = 0; i < kSliderCount; i++) if ((HWND)l == g_track[i]) {
            g_val[i] = (int)SendMessageW(g_track[i], TBM_GETPOS, 0, 0);
            ShowValue(i);
            g_dirty = true;
        }
        return 0;
    case WM_COMMAND:
        if (LOWORD(w) == 1) g_shot = true;
        if (LOWORD(w) == 2) {
            for (int i = 0; i < kSliderCount; i++) {
                g_val[i] = kSliders[i].init;
                SendMessageW(g_track[i], TBM_SETPOS, TRUE, kSliders[i].init);
                ShowValue(i);
            }
            g_dirty = true;
        }
        return 0;
    case WM_SHOTDONE:
        SetWindowTextW(h, w ? L"저장됨: bin\\compare.png" : L"저장 실패");
        return 0;
    case WM_TIMER: {
        wchar_t s[120];
        if (FAILED(g_error)) swprintf_s(s, L"렌더링 오류 0x%08X", (unsigned)g_error.load());
        else swprintf_s(s, L"C 갱신: 초당 %d회", g_fps.load());
        SetWindowTextW(g_stat, s);
        return 0;
    }
    case WM_CLOSE: DestroyWindow(h); return 0;
    case WM_DESTROY: PostQuitMessage(0); return 0;
    }
    return DefWindowProcW(h, m, w, l);
}

int WINAPI wWinMain(HINSTANCE inst, HINSTANCE, PWSTR, int) {
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    INITCOMMONCONTROLSEX ic{ sizeof ic, ICC_BAR_CLASSES };
    InitCommonControlsEx(&ic);
    Gdiplus::GdiplusStartupInput gi;
    ULONG_PTR gt;
    Gdiplus::GdiplusStartup(&gt, &gi, nullptr);

    WNDCLASSW wc{};
    wc.hInstance = inst;
    wc.hCursor = LoadCursor(nullptr, IDC_ARROW);
    wc.lpfnWndProc = PanelProc;
    wc.lpszClassName = L"GlassPanel";
    RegisterClassW(&wc);
    wc.lpfnWndProc = CtrlProc;
    wc.lpszClassName = L"GlassCtrl";
    wc.hbrBackground = (HBRUSH)(COLOR_BTNFACE + 1);
    RegisterClassW(&wc);

    RECT wa;
    SystemParametersInfoW(SPI_GETWORKAREA, 0, &wa, 0);
    const int ctrlW = 760, ctrlH = 290, gap = 30;
    int total = kPanelW * 3 + gap * 2;
    int x0 = wa.left + (wa.right - wa.left - total) / 2;
    int y0 = wa.top + max(20, (int)(wa.bottom - wa.top - kPanelH - gap - ctrlH) / 2);

    const wchar_t* names[] = { L"Glass A", L"Glass B", L"Glass C" };
    for (int i = 0; i < 3; i++) {
        Panel& p = g_panel[i];
        p.mode = i;
        p.margin = i == 0 ? 0 : kMargin;
        p.w = kPanelW + p.margin * 2;
        p.h = kPanelH + p.margin * 2;
        p.hwnd = CreateWindowExW(WS_EX_NOREDIRECTIONBITMAP | WS_EX_TOPMOST, L"GlassPanel", names[i], WS_POPUP,
                                 x0 + i * (kPanelW + gap) - p.margin, y0 - p.margin, p.w, p.h,
                                 nullptr, nullptr, inst, nullptr);
    }
    EnableAcrylic(g_panel[0].hwnd);
    // 자기 자신이 다시 찍히는 것을 방지
    if (!SetWindowDisplayAffinity(g_panel[2].hwnd, WDA_EXCLUDEFROMCAPTURE)) {
        MessageBoxW(nullptr, L"C 패널을 캡처에서 제외할 수 없습니다.", L"glass-compare", MB_ICONERROR);
        return 1;
    }

    g_ctrl = CreateWindowExW(WS_EX_TOPMOST, L"GlassCtrl", L"유리 조절 (닫으면 전체 종료)",
                             WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX,
                             wa.left + (wa.right - wa.left - ctrlW) / 2, y0 + kPanelH + gap, ctrlW, ctrlH,
                             nullptr, nullptr, inst, nullptr);
    HFONT font = CreateFontW(-15, 0, 0, 0, FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Malgun Gothic");
    auto child = [&](const wchar_t* cls, const wchar_t* text, DWORD style, int x, int y, int w, int h, int id) {
        HWND c = CreateWindowExW(0, cls, text, WS_CHILD | WS_VISIBLE | style, x, y, w, h, g_ctrl, (HMENU)(INT_PTR)id, inst, nullptr);
        SendMessageW(c, WM_SETFONT, (WPARAM)font, TRUE);
        return c;
    };
    for (int i = 0; i < kSliderCount; i++) {
        int y = 14 + i * 36;
        g_val[i] = kSliders[i].init;
        g_label[i] = child(L"STATIC", L"", 0, 20, y + 4, 190, 24, 0);
        g_track[i] = child(TRACKBAR_CLASSW, L"", TBS_NOTICKS, 215, y, 510, 30, 10 + i);
        SendMessageW(g_track[i], TBM_SETRANGE, TRUE, MAKELPARAM(kSliders[i].lo, kSliders[i].hi));
        SendMessageW(g_track[i], TBM_SETPOS, TRUE, kSliders[i].init);
        ShowValue(i);
    }
    g_stat = child(L"STATIC", L"", 0, 20, 206, 300, 24, 0);
    child(L"BUTTON", L"기본값", 0, 450, 200, 110, 32, 2);
    child(L"BUTTON", L"화면 저장 (C 포함)", 0, 570, 200, 155, 32, 1);
    SetTimer(g_ctrl, 1, 500, nullptr);

    for (Panel& p : g_panel) ShowWindow(p.hwnd, SW_SHOWNOACTIVATE);
    ShowWindow(g_ctrl, SW_SHOW);

    std::thread render(RenderThread);
    MSG msg;
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (IsDialogMessageW(g_ctrl, &msg)) continue;
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    g_run = false;
    render.join();
    Gdiplus::GdiplusShutdown(gt);
    return 0;
}
