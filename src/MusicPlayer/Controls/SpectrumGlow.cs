using System.Numerics;
using System.Runtime.Intrinsics;
using Microsoft.UI.Composition;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary>
/// 스펙트럼 막대와 반사를 뿌옇게 번지게 한 빛. 막대마다 빛을 겹쳐 그리면 GPU를 많이 쓰므로,
/// 막대 하나가 한 칸인 아주 작은 그림에 흐린 결과를 직접 셈해 넣고 GPU는 그 한 장만 늘려 그린다.
/// </summary>
public sealed class SpectrumGlow
{
    private const int Lanes = 8;                    // 한 번에 셈하는 칸 수
    private const int Levels = 256;                 // 미리 셈해 두는 막대 높이의 가짓수
    private const float NearBlur = 2.45f, FarBlur = 6.3f;       // 막대에 붙은 또렷한 빛과 멀리 퍼지는 옅은 빛의 흐린 정도(픽셀)
    private const float Brightest = 0.77f;          // 아무리 빛이 모여도 이보다 진해지지 않는다
    private const float MirrorLight = 0.3f;         // 바로 밑 반사가 내는 빛. 막대 밑동을 1로 본 비율

    private readonly float _cell, _barWidth;        // 칸 하나의 크기와 막대 폭(픽셀)
    private readonly int _reach;                    // 빛이 옆으로 퍼지는 칸 수
    private readonly float[] _nearSpread, _farSpread;
    private readonly SpriteVisual _visual;
    private readonly PixelSurface _picture;

    private float _floor, _height;
    private int _rows, _columns;                    // _rows는 Lanes의 배수
    private float[] _near = [], _far = [];          // 막대 높이마다 세로로 번진 모양 _rows칸
    private float[] _light = [];                    // 그림의 칸마다 모인 빛. 세로줄끼리 이어져 있다
    private Vector128<float>[] _colors = [];        // 세로줄의 색
    private float _strength;

    public SpectrumGlow(Compositor compositor, float pitch, float barWidth)
    {
        (_cell, _barWidth) = (pitch, barWidth);
        _reach = (int)MathF.Ceiling(FarBlur * 2.7f / pitch);
        _nearSpread = Spread(NearBlur);
        _farSpread = Spread(FarBlur);
        _picture = new PixelSurface(compositor, CompositionBitmapInterpolationMode.Linear);
        _picture.Brush.Stretch = CompositionStretch.Fill;
        _visual = compositor.CreateSpriteVisual();
        _visual.Brush = _picture.Brush;
    }

    /// <summary>막대 뒤에 깔 그림</summary>
    public Visual Visual => _visual;

    /// <summary>false면 아무 일도 하지 않고, 그리는 데 쓰던 메모리도 돌려준다.</summary>
    public bool Enabled
    {
        get;
        set
        {
            if (value == field) return;
            _visual.IsVisible = field = value;
            if (!value) _picture.Release();
        }
    } = true;

    /// <param name="left">첫 막대의 왼쪽 끝</param>
    /// <param name="floor">바닥선의 높이. 막대는 여기까지 자란다</param>
    /// <param name="height">반사까지 더한 전체 높이</param>
    public void Resize(int bars, float left, float floor, float height)
    {
        if (floor != _floor || height != _height)
        {
            (_floor, _height) = (floor, height);
            _rows = ((int)MathF.Ceiling(height / _cell) + 2 * _reach + Lanes - 1) / Lanes * Lanes;
            _near = Shapes(NearBlur, NearLight);
            _far = Shapes(FarBlur, FarLight);
            _columns = 0;
        }
        int columns = bars + 2 * _reach;
        if (columns != _columns)
        {
            _columns = columns;
            _light = new float[columns * _rows];
            _picture.Resize(columns, _rows);
            _visual.Size = new Vector2(columns, _rows) * _cell;
        }
        _visual.Offset = new Vector3(left + _barWidth / 2 - (_reach + 0.5f) * _cell, -_reach * _cell, 0);      // 칸의 가운데가 막대의 가운데
    }

    /// <param name="colorAt">왼쪽 0에서 오른쪽 1까지의 색</param>
    /// <param name="strength">빛의 세기</param>
    public void Paint(Func<float, Color> colorAt, float strength)
    {
        int bars = _columns - 2 * _reach;
        if (bars <= 0) return;
        _colors = new Vector128<float>[_columns];
        for (int x = 0; x < _columns; x++)
        {
            var c = colorAt((x - _reach + 0.5f) / bars);
            _colors[x] = Vector128.Create(c.B, c.G, c.R, 255f);
        }
        _strength = strength;
    }

    /// <summary>막대 높이(0~1)에 맞춰 다시 그린다.</summary>
    public void Draw(ReadOnlySpan<float> levels)
    {
        if (!Enabled || levels.Length != _columns - 2 * _reach) return;
        Array.Clear(_light);
        for (int i = 0; i < levels.Length; i++)
        {
            int shape = (int)(Math.Clamp(levels[i], 0, 1) * (Levels - 1) + 0.5f) * _rows;
            var near = _near.AsSpan(shape, _rows);
            var far = _far.AsSpan(shape, _rows);
            for (int d = 0; d <= 2 * _reach; d++)
            {
                var light = _light.AsSpan((i + d) * _rows, _rows);
                if (_nearSpread[d] > 0) Add(light, near, _nearSpread[d]);
                Add(light, far, _farSpread[d]);
            }
        }

        var pixels = _picture.Pixels;
        for (int x = 0; x < _columns; x++)
        {
            var color = _colors[x];
            for (int y = 0; y < _rows; y++)
            {
                float light = _light[x * _rows + y] * _strength;
                // 막대가 빽빽한 곳은 덜 밝아지게 눌러서, 홀로 솟은 막대의 빛도 묻히지 않게 한다
                pixels[y * _columns + x] = PixelSurface.Pack(color * (Brightest * light / (1 + light)));
            }
        }
        _picture.Upload();
    }

    private static void Add(Span<float> to, ReadOnlySpan<float> shape, float share)
    {
        for (int y = 0; y < to.Length; y += Lanes)
            (Vector256.Create<float>(to[y..]) + Vector256.Create<float>(shape[y..]) * share).CopyTo(to[y..]);
    }

    // 막대 하나의 빛이 옆 칸들로 나뉘는 비율. 멀어서 보이지 않는 칸은 0
    private float[] Spread(float blur)
    {
        var spread = new float[2 * _reach + 1];
        for (int d = -_reach; d <= _reach; d++)
        {
            float away = MathF.Abs(d) * _cell;
            spread[d + _reach] = away > blur * 3 ? 0 : _barWidth * Bell(away, blur);
        }
        return spread;
    }

    // 바닥에서 높이 올라갈수록(0~1) 덜 감싼다. 멀리 퍼지는 빛이 먼저 사라져서, 낮은 곳은 넓고 뿌옇고 솟은 끝은 좁고 옅다
    private static float NearLight(float up) => 0.45f * (1 - 0.75f * up);
    private static float FarLight(float up) => 0.7f * (1 - up) * (1 - up);

    // 막대 높이마다, 막대와 반사가 세로로 번진 모양
    private float[] Shapes(float blur, Func<float, float> lightAt)
    {
        var shapes = new float[Levels * _rows];
        for (int level = 0; level < Levels; level++)
        {
            float bar = Math.Max(_floor * level / (Levels - 1), 1), mirror = bar * (_height - _floor) / _floor;
            for (int row = 0; row < _rows; row++)
            {
                float y = (row + 0.5f - _reach) * _cell - _floor;       // 바닥선에서 아래로
                float sum = 0;
                for (float at = 0.5f; at < bar; at++) sum += lightAt(at / _floor) * Bell(y + at, blur);
                for (float at = 0.5f; at < mirror; at++) sum += lightAt(0) * MirrorLight * (1 - at / mirror) * Bell(y - at, blur);
                shapes[level * _rows + row] = sum;
            }
        }
        return shapes;
    }

    private static float Bell(float away, float blur) => MathF.Exp(-away * away / (2 * blur * blur)) / (blur * MathF.Sqrt(2 * MathF.PI));
}
