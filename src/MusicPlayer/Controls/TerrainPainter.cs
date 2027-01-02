using MusicPlayer.Playback;

namespace MusicPlayer.Controls;

/// <summary>홀로그램 지형. 스펙트럼이 산맥이 되어 앞에서 지평선 쪽으로 밀려간다. 가운데가 낮은 음, 양 끝이 높은 음이다.</summary>
public sealed class TerrainPainter : LightPainter
{
    private const int Points = 97, Middle = Points / 2, Depth = 17, LineEvery = 4;
    private const float RowSeconds = 0.06f;
    private const float Away = 3.4f;            // 클수록 지평선이 멀어 보인다
    private static readonly float[] s_bell = [1, 3, 5, 6, 5, 3, 1];     // 합이 24

    private readonly Levels _levels = new();
    private readonly List<float[]> _rows = [.. Enumerable.Range(0, Depth + 2).Select(_ => new float[Points])];       // 앞이 가까운 것
    private float _clock;
    private float[] _y = [], _alpha = [], _floor = [];
    private uint[] _colors = [], _pale = [];
    private LightInk? _ink;
    // 맨 앞줄과 바로 뒷줄. 둘레에 빛을 두른다
    private readonly (float[] Y, float[] Alpha)[] _bright = [([], []), ([], [])];

    public override (float Near, float Far) Glow => (0.55f, 1.2f);

    public override bool Step(ISoundSource? sound, float dt)
    {
        bool moving = _levels.Step(sound, dt);
        for (_clock += dt; _clock >= RowSeconds; _clock -= RowSeconds)
        {
            var last = _rows[^1];
            _rows.RemoveAt(_rows.Count - 1);
            _rows[0].CopyTo(last, 0);
            _rows.Insert(0, last);
        }
        var front = _rows[0];
        for (int i = 0; i <= Middle; i++)
        {
            float x = (float)i / Middle, height = 0;
            for (int k = 0; k < s_bell.Length; k++) height += _levels[Math.Abs(x + (k - 3) * 0.009f)] * s_bell[k] / 24;
            front[Middle + i] = front[Middle - i] = height * Ease((1 - x) / 0.06f);
        }
        return moving || _rows.Exists(row => row.AsSpan().ContainsAnyExceptInRange(0, 0.004f));
    }

    public override void Draw(LightCanvas canvas, LightInk ink)
    {
        int n = canvas.Columns;
        if (_y.Length != n || ink != _ink)
        {
            _ink = ink;
            (_y, _alpha, _floor, _colors, _pale) = (new float[n], new float[n], new float[n], new uint[n], new uint[n]);
            for (int i = 0; i < n; i++) (_colors[i], _pale[i]) = (ink.At(canvas.X(i) / Width), ink.PaleAt(canvas.X(i) / Width));
        }
        Array.Fill(_floor, Height);
        float size = Height / 94, center = Width / 2;
        // 가까운 것부터 그리고, 뒤의 것은 그 위로 솟은 데만 그린다
        Row front = default;
        for (int k = 0; k <= Depth; k++)
        {
            var row = new Row(k == 0 ? 0 : (k - 1 + _clock / RowSeconds) / Depth, size, center);
            var heights = _rows[k];
            if (k > 0)
                for (int i = 0; i < Points; i += LineEvery)
                {
                    float from = (float)(i - Middle) / Middle;
                    canvas.Line(center + from * front.Half, front.Y - _rows[k - 1][i] * front.Tall, center + from * row.Half, row.Y - heights[i] * row.Tall,
                        0.7f, ink.At((from + 1) / 2), front.Alpha * 0.4f, front.Alpha * 0.4f, _floor);
                }
            float each = Middle / (row.Half * canvas.Scale), first = (canvas.X(0) - center) / row.Half * Middle + Middle;
            for (int i = 0; i < n; i++)
            {
                float at = first + i * each, inside = Math.Min(at, Points - 1 - at);
                if (inside <= 0) { (_y[i], _alpha[i]) = (row.Y, 0); continue; }
                int p = Math.Min((int)at, Points - 2);
                _y[i] = row.Y - Lerp(heights[p], heights[p + 1], at - p) * row.Tall;
                _alpha[i] = inside > 3 ? row.Alpha : row.Alpha * Ease(inside / 3);
            }
            canvas.Curve(_y, Lerp(0.6f, 1.5f, row.Near), _colors, _alpha, _floor);
            if (k < _bright.Length)
            {
                if (_bright[k].Y.Length != n) _bright[k] = (new float[n], new float[n]);
                _y.CopyTo(_bright[k].Y, 0);
                _alpha.CopyTo(_bright[k].Alpha, 0);
            }
            if (k < 3)
            {
                float bright = (k == 0 ? 0.95f : k == 1 ? 0.5f : 0.2f) / row.Alpha;
                for (int i = 0; i < n; i++) _alpha[i] *= bright;
                canvas.Curve(_y, k == 0 ? 1.3f : 0.9f, _pale, _alpha, _floor);
            }
            for (int i = 0; i < n; i++) if (_alpha[i] > 0) _floor[i] = Math.Min(_floor[i], _y[i]);
            front = row;
        }
    }

    public override void Shine(LightGlow glow, LightCanvas canvas, LightInk ink)
    {
        float size = Height / 94;
        glow.Shine(Width / 2, 28 * size, Width * 0.42f, 24 * size, ink.At(0.5f), 0.25f + 0.4f * _levels.Bass);
        // 맨 앞줄은 스스로 빛나는 것처럼 밝은 테와 넓게 퍼지는 빛을 겹친다
        glow.Halo(canvas, _bright[0].Y, _pale, _bright[0].Alpha, 2.6f, 0.95f);
        glow.Halo(canvas, _bright[0].Y, _colors, _bright[0].Alpha, 9, 0.7f);
        glow.Halo(canvas, _bright[1].Y, _colors, _bright[1].Alpha, 3, 0.45f);
    }

    // 지평선 쪽으로 놓인 한 줄
    private readonly struct Row
    {
        /// <param name="away">0은 바로 앞, 1은 지평선</param>
        public Row(float away, float size, float center)
        {
            Near = (1 / (1 + Away * away) - 1 / (1 + Away)) / (1 - 1 / (1 + Away));
            (Y, Half, Tall) = ((28 + 38 * Near) * size, Lerp(0.47f, 1, Near) * center, Lerp(18, 54, Near) * size);
            Alpha = (0.1f + 0.9f * MathF.Pow(Math.Max(0, 1 - away), 1.35f)) * Math.Clamp((1 - away) * 6, 0.02f, 1);
        }

        /// <summary>1은 바로 앞, 0은 지평선</summary>
        public float Near { get; }
        public float Y { get; }
        public float Half { get; }
        public float Tall { get; }
        public float Alpha { get; }
    }
}
