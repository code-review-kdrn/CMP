using System.Runtime.CompilerServices;

namespace MusicPlayer.Controls;

/// <summary>
/// 빛으로 그리는 그림판. 겹친 자리는 빛이 더해져 밝아진다. 자리와 굵기는 화면 단위(배율 100%의 픽셀)로 받는다.
/// 선은 가로 한 칸마다 세로로 덮는 만큼만 셈해서, 매 프레임 처음부터 다시 그려도 가볍다.
/// </summary>
public sealed class LightCanvas
{
    private const float Faint = 0.004f;     // 이보다 옅은 것은 보이지 않는다

    private uint[] _pixels = [];

    public int Columns { get; private set; }
    public int Rows { get; private set; }
    /// <summary>화면 단위 하나가 차지하는 칸 수</summary>
    public float Scale { get; private set; } = 1;

    /// <param name="pixels">그릴 곳. 윗줄부터 차례로 이어져 있다</param>
    public void Use(uint[] pixels, int columns, int rows, float scale) => (_pixels, Columns, Rows, Scale) = (pixels, columns, rows, scale);

    public void Clear() => Array.Clear(_pixels);

    /// <summary>그 칸의 가운데가 왼쪽에서 얼마나 떨어져 있는지</summary>
    public float X(int column) => (column + 0.5f) / Scale;

    /// <summary>왼쪽에서 오른쪽으로 끝까지 이어진 선.</summary>
    /// <param name="y">가로 칸마다 선의 높이</param>
    /// <param name="alpha">가로 칸마다 진하기. 0이면 그리지 않는다</param>
    /// <param name="floor">있으면 그 높이 아래는 가려져 그리지 않는다</param>
    public void Curve(ReadOnlySpan<float> y, float width, ReadOnlySpan<uint> colors, ReadOnlySpan<float> alpha, ReadOnlySpan<float> floor = default)
    {
        for (int i = 0; i < Columns; i++)
        {
            if (!(alpha[i] > Faint)) continue;
            // 이 칸을 지나는 동안 선이 오르내린 범위
            float at = y[i], before = i > 0 ? (at + y[i - 1]) / 2 : at, after = i < Columns - 1 ? (at + y[i + 1]) / 2 : at;
            float high = Math.Min(at, Math.Min(before, after)) * Scale, low = Math.Max(at, Math.Max(before, after)) * Scale;
            var band = new Band((high + low) / 2, low - high, width * Scale);
            float limit = floor.IsEmpty ? Rows : Math.Min(Rows, floor[i] * Scale);
            int from = Math.Max(0, band.From), to = Math.Min((int)MathF.Ceiling(limit) - 1, band.To);
            uint color = colors[i];
            float strength = Math.Min(1, alpha[i]) * 256;
            for (int row = from, pixel = from * Columns + i; row <= to; row++, pixel += Columns)
            {
                float part = band.At(row) * strength;
                if (row + 1 > limit) part *= limit - row;       // 가려지는 경계에 걸친 칸
                Add(ref _pixels[pixel], color, (uint)part);
            }
        }
    }

    /// <summary>곧은 선. 진하기는 처음에서 끝까지 고르게 변한다.</summary>
    /// <param name="floor">있으면 가로 칸마다 그 높이 아래는 가려져 그리지 않는다</param>
    public void Line(float x0, float y0, float x1, float y1, float width, uint color, float alpha0, float alpha1, ReadOnlySpan<float> floor = default)
    {
        (x0, y0, x1, y1, width) = (x0 * Scale, y0 * Scale, x1 * Scale, y1 * Scale, width * Scale);
        bool steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
        if (steep) (x0, y0, x1, y1) = (y0, x0, y1, x1);
        if (x0 > x1) (x0, y0, x1, y1, alpha0, alpha1) = (x1, y1, x0, y0, alpha1, alpha0);
        float slope = x1 - x0 < 1e-3f ? 0 : (y1 - y0) / (x1 - x0);
        int last = Math.Min((steep ? Rows : Columns) - 1, (int)MathF.Floor(x1)), edge = (steep ? Columns : Rows) - 1;
        for (int i = Math.Max(0, (int)MathF.Floor(x0)); i <= last; i++)
        {
            float cover = Math.Min(i + 1, x1) - Math.Max(i, x0), t = Math.Clamp((i + 0.5f - x0) / Math.Max(x1 - x0, 1e-3f), 0, 1);
            float alpha = (alpha0 + (alpha1 - alpha0) * t) * cover;
            if (!(alpha > Faint)) continue;
            var band = new Band(y0 + (y1 - y0) * t, Math.Abs(slope), width);
            for (int k = Math.Max(0, band.From); k <= Math.Min(edge, band.To); k++)
            {
                var (column, row) = steep ? (k, i) : (i, k);
                float seen = floor.IsEmpty ? 1 : Math.Clamp(floor[column] * Scale - row, 0, 1);
                Add(ref _pixels[row * Columns + column], color, band.At(k) * alpha * seen);
            }
        }
    }

    /// <summary>가운데의 자리와 크기로 그리는 작은 네모. 한 칸보다 작아도 그만큼 옅게 나온다.</summary>
    public void Dot(float x, float y, float width, float height, uint color, float alpha)
    {
        float left = (x - width / 2) * Scale, right = (x + width / 2) * Scale, top = (y - height / 2) * Scale, bottom = (y + height / 2) * Scale;
        int x0 = Math.Max(0, (int)MathF.Floor(left)), x1 = Math.Min(Columns - 1, (int)MathF.Floor(right));
        int y0 = Math.Max(0, (int)MathF.Floor(top)), y1 = Math.Min(Rows - 1, (int)MathF.Floor(bottom));
        for (int row = y0; row <= y1; row++)
        {
            float cover = (Math.Min(row + 1, bottom) - Math.Max(row, top)) * alpha;
            for (int column = x0; column <= x1; column++)
                Add(ref _pixels[row * Columns + column], color, cover * (Math.Min(column + 1, right) - Math.Max(column, left)));
        }
    }

    public void Disc(float x, float y, float radius, uint color, float alpha)
    {
        (x, y, radius) = (x * Scale, y * Scale, radius * Scale);
        for (int row = Math.Max(0, (int)(y - radius - 1)); row <= Math.Min(Rows - 1, (int)(y + radius + 1)); row++)
            for (int column = Math.Max(0, (int)(x - radius - 1)); column <= Math.Min(Columns - 1, (int)(x + radius + 1)); column++)
                Add(ref _pixels[row * Columns + column], color, alpha * Math.Clamp(radius + 0.5f - MathF.Sqrt((column + 0.5f - x) * (column + 0.5f - x) + (row + 0.5f - y) * (row + 0.5f - y)), 0, 1));
    }

    /// <summary>가로 두 칸을 위에서 아래로 물들인다.</summary>
    /// <param name="shades">top에서 bottom까지 고르게 늘려 쓸 색. 진하기가 곱해져 있다. top이 bottom보다 아래면 뒤집혀 그려진다</param>
    public void Strip(int column, float top, float bottom, ReadOnlySpan<uint> shades, float alpha)
    {
        if (!(alpha > Faint)) return;
        uint part = (uint)(Math.Min(1, alpha) * 256);
        bool pair = column + 1 < Columns;
        float step = shades.Length / ((bottom - top) * Scale), high = Math.Min(top, bottom) * Scale, low = Math.Max(top, bottom) * Scale;
        for (int row = Math.Max(0, (int)MathF.Round(high)), to = Math.Min(Rows, (int)MathF.Round(low)); row < to; row++)
        {
            uint shade = shades[Math.Clamp((int)((row + 0.5f - top * Scale) * step), 0, shades.Length - 1)];
            if (shade >> 24 < 3) continue;
            ref uint pixel = ref _pixels[row * Columns + column];
            Add(ref pixel, shade, part);
            if (pair) Add(ref Unsafe.Add(ref pixel, 1), shade, part);
        }
    }

    // 색에 진하기를 곱해 더한다. 네 색을 두 개씩 묶어 한 번에 셈하고, 넘치면 255에서 멈춘다
    private static void Add(ref uint to, uint color, float alpha) => Add(ref to, color, (uint)(Math.Clamp(alpha, 0, 1) * 256));

    /// <param name="a">0~256</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Add(ref uint to, uint color, uint a)
    {
        uint even = ((color & 0xFF00FF) * a >> 8 & 0xFF00FF) + (to & 0xFF00FF), odd = ((color >> 8 & 0xFF00FF) * a >> 8 & 0xFF00FF) + (to >> 8 & 0xFF00FF);
        uint evenOver = even & 0x1000100, oddOver = odd & 0x1000100;
        to = (even | evenOver - (evenOver >> 8)) & 0xFF00FF | ((odd | oddOver - (oddOver >> 8)) & 0xFF00FF) << 8;
    }

    // 선이 한 칸을 지나며 덮는 범위. 가운데는 온전히, 끝으로 갈수록 조금만 덮는다
    private readonly struct Band
    {
        private readonly float _middle, _outer, _ramp, _peak;

        public Band(float middle, float climb, float width)
        {
            float tall = width * MathF.Sqrt(1 + climb * climb), spread = Math.Max(1, climb);
            (_middle, _outer, _ramp, _peak) = (middle, (tall + spread) / 2, Math.Min(tall, spread), Math.Min(1, tall / spread));
        }

        public int From => (int)MathF.Floor(Math.Clamp(_middle - _outer, -1e6f, 1e6f));
        public int To => (int)MathF.Ceiling(Math.Clamp(_middle + _outer, -1e6f, 1e6f)) - 1;
        public float At(int i) => Math.Clamp((_outer - Math.Abs(i + 0.5f - _middle)) / _ramp, 0, 1) * _peak;
    }
}
