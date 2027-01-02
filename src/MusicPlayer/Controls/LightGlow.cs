using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Microsoft.UI.Composition;

namespace MusicPlayer.Controls;

/// <summary>
/// <see cref="LightCanvas"/>에 그린 것을 뿌옇게 번지게 한 빛. 그림을 아주 작게 줄여 흐린 다음 GPU로 늘려 뒤에 깐다.
/// 가까운 빛과, 그것을 한 번 더 줄이고 흐린 멀리 퍼지는 빛을 겹친다.
/// </summary>
public sealed class LightGlow
{
    private const float Cell = 2;           // 가까운 빛의 칸 하나가 맡는 크기(화면 단위). 배율에 따라 조금 달라진다
    private const int Shrink = 3;           // 먼 빛의 칸 하나는 가까운 빛의 칸 몇 개인지
    private const float NearBlur = 2.4f, FarBlur = 7.2f;       // 흐린 정도(화면 단위)
    private const float Margin = 24;        // 그림 밖으로 빛이 퍼질 자리

    private readonly Layer _near, _far;
    private int _step;                      // 칸 하나로 줄일 그림의 칸 수
    private float _cell;                    // 칸 하나의 실제 크기(화면 단위)
    private int _edge;                      // 그림 밖으로 더 둔 칸 수
    private ushort[] _sums = [];

    public LightGlow(Compositor compositor)
    {
        Visual = compositor.CreateContainerVisual();
        (_far, _near) = (new Layer(compositor), new Layer(compositor));
        Visual.Children.InsertAtTop(_far.Visual);
        Visual.Children.InsertAtTop(_near.Visual);
    }

    /// <summary>그림 뒤에 깔 것</summary>
    public ContainerVisual Visual { get; }

    public void Resize(LightCanvas from)
    {
        _step = Math.Max(1, (int)MathF.Round(Cell * from.Scale));
        _cell = _step / from.Scale;
        _edge = (int)MathF.Ceiling(Margin / _cell / Shrink) * Shrink;
        int Cells(int size) => ((size + _step - 1) / _step + 2 * _edge + Shrink - 1) / Shrink * Shrink;
        int columns = Cells(from.Columns), rows = Cells(from.Rows);
        _near.Resize(columns, rows, _cell, NearBlur / _cell, -_edge * _cell);
        _far.Resize(columns / Shrink, rows / Shrink, _cell * Shrink, FarBlur / (_cell * Shrink), -_edge * _cell);
        _sums = new ushort[((from.Columns + _step - 1) / _step * _step + 8) * 4];
    }

    /// <summary>쓰던 메모리를 돌려준다.</summary>
    public void Release()
    {
        _near.Release();
        _far.Release();
        _sums = [];
    }

    /// <summary>그림을 줄이고 흐린다. 이 뒤에 <see cref="Shine"/>을 더하고 <see cref="Upload"/>로 내보낸다.</summary>
    public void Read(uint[] pixels, LightCanvas from)
    {
        Shrunk(pixels, from);
        _near.Blur();
        for (int y = 0; y < _far.Rows; y++)
            for (int x = 0; x < _far.Columns; x++)
            {
                var sum = Vector128<float>.Zero;
                for (int k = 0; k < Shrink; k++)
                {
                    int at = (y * Shrink + k) * _near.Columns + x * Shrink;
                    for (int j = 0; j < Shrink; j++) sum += _near.Light[at + j];
                }
                _far.Light[y * _far.Columns + x] = sum / (Shrink * Shrink);
            }
        _far.Blur();
    }

    /// <summary>뒤에서 비추는 타원 모양의 빛. 가운데가 가장 밝다.</summary>
    /// <param name="lean">오른쪽으로 갈수록 내려가는 비율</param>
    public void Shine(float x, float y, float halfWidth, float halfHeight, uint color, float alpha, float lean = 0)
    {
        var light = Unpack(color) * alpha;
        var lights = _near.Light;
        int from = Column(x - halfWidth), to = Column(x + halfWidth);
        for (int column = Math.Max(0, from); column <= Math.Min(_near.Columns - 1, to); column++)
        {
            float dx = Place(column) - x, across = dx / halfWidth, middle = y + dx * lean;
            for (int row = Math.Max(0, Column(middle - halfHeight)); row <= Math.Min(_near.Rows - 1, Column(middle + halfHeight)); row++)
            {
                float down = (Place(row) - middle) / halfHeight, away = across * across + down * down;
                if (away >= 1) continue;
                float near = 1 - MathF.Sqrt(away);
                lights[row * _near.Columns + column] += light * (near * near);
            }
        }

        int Column(float at) => (int)MathF.Floor(at / _cell) + _edge;
        float Place(int cell) => (cell - _edge + 0.5f) * _cell;
    }

    /// <summary>선 하나를 감싸는 빛. 선에 붙은 곳이 가장 밝고 reach만큼 멀어지면 절반이 된다. 번짐이 그림 전체에 고르게 걸리는 것과 달리, 앞에 있는 선만 빛나게 할 때 쓴다.</summary>
    /// <param name="y">그림의 가로 칸마다 선의 높이</param>
    /// <param name="alpha">그림의 가로 칸마다 진하기</param>
    public void Halo(LightCanvas from, ReadOnlySpan<float> y, ReadOnlySpan<uint> colors, ReadOnlySpan<float> alpha, float reach, float strength)
    {
        int count = (from.Columns + _step - 1) / _step;
        for (int i = 0; i < count; i++)
        {
            int at = Math.Min(i * _step + _step / 2, from.Columns - 1), before = Math.Max(0, at - 3 * _step), after = Math.Min(from.Columns - 1, at + 3 * _step);
            if (!(alpha[at] > 0)) continue;
            // 가파른 곳에서는 세로로 잰 거리보다 선에 가깝다. 이웃과 크게 달라지면 세로줄이 보이므로 넓게 보고 적당히만 고친다
            float slope = Math.Clamp((y[after] - y[before]) * from.Scale / (after - before), -0.7f, 0.7f), closer = 1 / ((1 + slope * slope) * reach * reach);
            var light = Unpack(colors[at]) * (strength * alpha[at]);
            for (int row = 0; row < _near.Rows; row++)
            {
                float away = (row - _edge + 0.5f) * _cell - y[at], fade = 1 / (1 + away * away * closer);
                _near.Light[row * _near.Columns + _edge + i] += light * (fade * fade);
            }
        }
    }

    public void Upload(float near, float far)
    {
        _near.Upload(near);
        _far.Upload(far);
    }

    // 그림의 _step x _step 칸을 평균 내어 가까운 빛의 칸 하나로
    private void Shrunk(uint[] pixels, LightCanvas from)
    {
        var lights = _near.Light;
        Array.Clear(lights);
        float share = 1f / (_step * _step);
        for (int top = 0, row = _edge; top < from.Rows; top += _step, row++)
        {
            Array.Clear(_sums);
            ref ushort sums = ref MemoryMarshal.GetArrayDataReference(_sums);
            for (int y = top; y < Math.Min(top + _step, from.Rows); y++)
            {
                var line = MemoryMarshal.AsBytes(pixels.AsSpan(y * from.Columns, from.Columns));
                int i = 0;
                for (; i <= line.Length - 16; i += 16)
                {
                    var (low, high) = Vector128.Widen(Vector128.Create<byte>(line.Slice(i, 16)));
                    (Vector128.LoadUnsafe(ref sums, (nuint)i) + low).StoreUnsafe(ref sums, (nuint)i);
                    (Vector128.LoadUnsafe(ref sums, (nuint)i + 8) + high).StoreUnsafe(ref sums, (nuint)i + 8);
                }
                for (; i < line.Length; i++) _sums[i] += line[i];
            }
            for (int left = 0, at = row * _near.Columns + _edge; left < from.Columns; left += _step, at++)
            {
                var sum = Vector128<uint>.Zero;
                for (int k = 0; k < _step; k++) sum += Vector128.WidenLower(Vector128.LoadUnsafe(ref sums, (nuint)((left + k) * 4)));
                lights[at] = Vector128.ConvertToSingle(sum.AsInt32()) * share;
            }
        }
    }

    private static Vector128<float> Unpack(uint c) => Vector128.Create(c & 255, c >> 8 & 255, c >> 16 & 255, (float)(c >> 24));

    private sealed class Layer
    {
        private readonly PixelSurface _picture;
        private Vector128<float>[] _between = [];
        private float[] _bell = [];

        public Layer(Compositor compositor)
        {
            _picture = new PixelSurface(compositor, CompositionBitmapInterpolationMode.Linear);
            _picture.Brush.Stretch = CompositionStretch.Fill;
            Visual = compositor.CreateSpriteVisual();
            Visual.Brush = _picture.Brush;
        }

        public SpriteVisual Visual { get; }
        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public Vector128<float>[] Light { get; private set; } = [];

        public void Resize(int columns, int rows, float cell, float blur, float offset)
        {
            (Columns, Rows) = (columns, rows);
            (Light, _between) = (new Vector128<float>[columns * rows], new Vector128<float>[columns * rows]);
            _picture.Resize(columns, rows);
            Visual.Size = new Vector2(columns, rows) * cell;
            Visual.Offset = new Vector3(offset, offset, 0);
            int reach = (int)MathF.Ceiling(blur * 2.5f);
            _bell = [.. Enumerable.Range(-reach, 2 * reach + 1).Select(d => MathF.Exp(-d * d / (2 * blur * blur)))];
            float sum = _bell.Sum();
            for (int i = 0; i < _bell.Length; i++) _bell[i] /= sum;
        }

        public void Release()
        {
            (Light, _between) = ([], []);
            _picture.Resize(0, 0);
            _picture.Release();
        }

        public void Blur()
        {
            Along(Light, _between, 1);
            Along(_between, Light, Columns);
        }

        // 한 방향으로 흐린다. 이웃이 next칸 떨어져 있다. 둘레는 어둡게 비어 있으므로 줄이 바뀌는 곳을 따로 살피지 않고 통째로 셈한다
        private void Along(Vector128<float>[] from, Vector128<float>[] to, int next)
        {
            int reach = _bell.Length / 2, edge = reach * next;
            if (from.Length <= 2 * edge) return;
            Array.Clear(to);
            ref float source = ref Unsafe.As<Vector128<float>, float>(ref MemoryMarshal.GetArrayDataReference(from));
            ref float target = ref Unsafe.As<Vector128<float>, float>(ref MemoryMarshal.GetArrayDataReference(to));
            int end = (from.Length - edge) * 4;
            for (int i = edge * 4; i < end; i += 8)
            {
                if (i + 8 > end) i = end - 8;       // 마지막에 한 칸만 남으면 앞 칸과 함께 다시 셈한다
                var sum = Vector256.LoadUnsafe(ref source, (nuint)i) * _bell[reach];
                for (int d = 1; d <= reach; d++)
                    sum += (Vector256.LoadUnsafe(ref source, (nuint)(i - d * next * 4)) + Vector256.LoadUnsafe(ref source, (nuint)(i + d * next * 4))) * _bell[reach + d];
                sum.StoreUnsafe(ref target, (nuint)i);
            }
        }

        public void Upload(float strength)
        {
            var pixels = _picture.Pixels;
            var full = Vector128.Create(255f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = PixelSurface.Pack(Vector128.Min(Light[i] * strength, full));
            _picture.Upload();
        }
    }
}
