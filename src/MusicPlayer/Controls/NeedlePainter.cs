using MusicPlayer.Playback;

namespace MusicPlayer.Controls;

/// <summary>
/// 아날로그 미터. 왼쪽과 오른쪽 채널의 실제 크기를 바늘로 가리킨다. 눈금은 디지털 소리가 가질 수 있는 가장 큰 값을 0으로 본 dB라서 바늘이 넘어갈 수 없다.
/// 바늘은 평균 크기, 띠 위의 짧은 막대는 방금까지 가장 컸던 샘플이다. 곡의 음량에 맞춰 키우거나 줄이지 않는다.
/// </summary>
public sealed class NeedlePainter : LightPainter
{
    private const float Stiff = 26;             // 바늘의 빠르기. 0.25초면 새 값에 거의 다다른다. 규격(0.3초)대로 하면 음량이 고른 요즘 곡에서 둔해 보인다
    private const float MarkStiff = 26;         // 작은 막대의 빠르기. 0.15초쯤에 걸쳐 올라간다
    private const float HoldSeconds = 1.2f, MarkFallDb = 20;        // 가장 큰 샘플을 보여주는 시간과, 그 뒤 1초에 내려가는 크기
    private const double FullScale = 0.9886;    // 소리가 한계에 닿았다고 보고 등을 켜는 크기 (-0.1dB)
    private const int Segments = 52, Trails = 9;
    private static readonly int[] s_ticks = [-40, -30, -20, -15, -10, -8, -6, -4, -3, -2, -1, 0], s_named = [-40, -20, -10, -6, -3, 0];

    private readonly Side[] _sides = [new(), new()];
    private float _size, _half, _radius, _angle, _top;      // 띠의 폭 절반, 반지름, 가운데에서 끝까지의 각도, 가장 높은 곳
    private float[] _y = [], _alpha = [], _hot = [];
    private uint[] _colors = [];

    public override (float Near, float Far) Glow => (0.55f, 1.1f);

    /// <summary>
    /// 크기(0~1)를 가리키는 자리. 왼쪽 끝 0이 무음, 오른쪽 끝 1이 0dB다.
    /// 큰 곡도 평균은 -6dB 언저리라서, -6dB를 띠의 84%에 두고 곡이 주로 머무는 -20~-6dB를 넓게 편다. 더 넓히면 바늘이 어지럽게 움직인다.
    /// </summary>
    public static float Place(double size)
    {
        size = Math.Clamp(size, 0, 1);
        return (float)(size * (1 + Bend) / (size + Bend));
    }
    private const double Bend = 0.2367;
    private static float PlaceDb(double db) => Place(Math.Pow(10, db / 20));

    /// <summary>왼쪽과 오른쪽 바늘의 자리 (0~1)</summary>
    public (float Left, float Right) Needles => (_sides[0].At, _sides[1].At);
    /// <summary>방금까지 가장 컸던 샘플의 자리 (0~1)</summary>
    public (float Left, float Right) Marks => (_sides[0].Mark, _sides[1].Mark);

    protected override void Arrange()
    {
        _size = Math.Min(1.2f, Height / 94);
        _top = Math.Max(17, 22 * _size);
        _half = Math.Min(Width * 0.18f, 150);
        float drop = 28 * _size * _size;        // 낮은 창에서는 띠를 더 납작하게 편다
        _radius = (_half * _half + drop * drop) / (2 * drop);
        _angle = MathF.Asin(_half / _radius);
    }

    public override bool Step(ISoundSource? sound, float dt)
    {
        var read = sound?.ReadMeter();
        bool moving = false;
        for (int i = 0; i < 2; i++)
            moving |= _sides[i].Step(read is { } level ? i == 0 ? level.Left : level.Right : null, dt);
        return moving || read is not null;
    }

    private float Middle(int side) => Width * (side == 0 ? 0.25f : 0.75f);
    private static float Hue(int side, float at) => side == 0 ? 0.55f * at : 0.45f + 0.55f * at;

    private (float X, float Y) Point(int side, float at, float radius)
    {
        var (sin, cos) = MathF.SinCos((2 * at - 1) * _angle);
        return (Middle(side) + sin * radius, _top + _radius - cos * radius);
    }

    public override IEnumerable<LightLabel> Labels
    {
        get
        {
            for (int side = 0; side < 2; side++)
            {
                foreach (int db in s_named)
                {
                    if (db == -3 && _half < 90) continue;      // 좁으면 0과 겹친다
                    float at = PlaceDb(db);
                    var (x, y) = Point(side, at, _radius + 10.5f);
                    yield return new(db == 0 ? "0" : $"\u2212{-db}", x, y, 10, Hue(side, at), 0.9f);
                }
                yield return new(side == 0 ? "L" : "R", Middle(side) - _half - 12, _top + 5 * _size, 12, Hue(side, 0.5f), 0.9f);
                yield return new("dB", Middle(side), _top + _radius - MathF.Cos(_angle) * _radius + 32 * _size, 9, Hue(side, 0.5f), 0.55f);
            }
        }
    }

    public override void Draw(LightCanvas canvas, LightInk ink)
    {
        int n = canvas.Columns;
        if (_y.Length != n) (_y, _alpha, _hot, _colors) = (new float[n], new float[n], new float[n], new uint[n]);

        // 켜진 눈금띠. 바늘이 가리키는 만큼 빛나고, 마지막 6dB는 더 굵다
        float segment = 2 * _angle * _radius / Segments, edge = 1 / canvas.Scale, hot = PlaceDb(-6);
        for (int i = 0; i < n; i++)
        {
            float x = canvas.X(i);
            int side = x < Width / 2 ? 0 : 1;
            float dx = x - Middle(side);
            float inside = Math.Min(Math.Abs(dx), _half);       // 끝을 넘어서면 끝의 높이를 그대로 둬야 끝에 세로줄이 서지 않는다
            (_alpha[i], _hot[i], _y[i]) = (0, 0, _top + _radius - MathF.Sqrt(_radius * _radius - inside * inside));
            if (Math.Abs(dx) >= _half) continue;
            float at = (MathF.Asin(dx / _radius) / _angle + 1) / 2, start = MathF.Floor(at * Segments) / Segments;
            float into = (at - start) * Segments * segment;
            float cover = Unit((Math.Min(into, segment * 0.62f - into) + edge / 2) / edge);       // 마디 사이를 비운다
            float lit = Ease((_sides[side].At - start) * 14 + 0.5f);
            (start >= hot - 0.5f / Segments ? _hot : _alpha)[i] = cover * (0.17f + lit * (0.5f + 0.5f * start));
            _colors[i] = start >= hot - 0.5f / Segments ? ink.PaleAt(Hue(side, start)) : ink.At(Hue(side, start));
        }
        canvas.Curve(_y, 2.6f, _colors, _alpha);
        canvas.Curve(_y, 4, _colors, _hot);

        for (int k = 0; k < 2; k++)
        {
            var side = _sides[k];
            foreach (int db in s_ticks)
            {
                float at = PlaceDb(db), away = (at - side.At) / 0.07f, alpha = 0.6f + 0.4f * MathF.Exp(-away * away);
                bool named = Array.IndexOf(s_named, db) >= 0;
                var (x0, y0) = Point(k, at, _radius - 4);
                var (x1, y1) = Point(k, at, _radius - (named ? 10 : 7));
                canvas.Line(x0, y0, x1, y1, named ? 1.3f : 0.9f, ink.PaleAt(Hue(k, at)), alpha, alpha);
            }

            // 바늘. 아래쪽은 어둠 속으로 사라진다
            void Needle(float at, float alpha, float width, uint color)
            {
                var (x0, y0) = Point(k, at, _radius - 44 * _size);
                var (x1, y1) = Point(k, at, _radius + 2.5f);
                float xm = Lerp(x0, x1, 0.45f), ym = Lerp(y0, y1, 0.45f);
                canvas.Line(x0, y0, xm, ym, width, color, 0, alpha * 0.75f);
                canvas.Line(xm, ym, x1, y1, width, color, alpha * 0.75f, alpha);
            }
            if (Full)
                for (int i = side.Trail.Count - 1; i > 0; i--) Needle(side.Trail[i], 0.2f * (1 - (float)i / Trails), 2.4f, ink.At(Hue(k, side.Trail[i])));
            Needle(side.At, 0.9f, 2.8f, ink.At(Hue(k, side.At)));
            Needle(side.At, 1, 1.3f, uint.MaxValue);

            // 방금까지 가장 컸던 샘플
            if (side.Mark > 0.01f)
            {
                var (x0, y0) = Point(k, side.Mark, _radius - 4.5f);
                var (x1, y1) = Point(k, side.Mark, _radius + 4.5f);
                canvas.Line(x0, y0, x1, y1, 2.2f, ink.PaleAt(Hue(k, side.Mark)), 1, 1);
            }
            float lampX = Middle(k) + _half + 12, lampY = _top + 5 * _size;
            canvas.Disc(lampX, lampY, 3, ink.At(Hue(k, 1)), 0.22f + 0.78f * side.Lamp);
            canvas.Disc(lampX, lampY, 1.5f, uint.MaxValue, side.Lamp * 0.8f);
        }
    }

    public override void Shine(LightGlow glow, LightCanvas canvas, LightInk ink)
    {
        for (int i = 0; i < 2; i++)
            glow.Shine(Middle(i), 62 * _size, _half * 1.2f, 36 * _size, ink.At(i == 0 ? 0.27f : 0.73f), 0.24f + 0.36f * _sides[i].At);
    }

    private sealed class Side
    {
        private float _speed, _hold, _top, _markSpeed;     // _top은 작은 막대가 다가갈 크기

        public float At { get; private set; }
        public float Mark { get; private set; }
        public float Lamp { get; private set; }
        public List<float> Trail { get; } = [];     // 방금까지 바늘의 자리. 앞이 최근

        /// <returns>재생이 멈췄고 바늘도 다 내려왔으면 false</returns>
        public bool Step(SoundLevel? level, float dt)
        {
            // 목표를 지나치지 않게 다가가서, 잰 것보다 큰 값을 가리키지 않는다
            float want = Place(level?.Average ?? 0);
            (At, _speed) = Follow(At, _speed, want, Stiff, dt);

            float top = (float)Math.Min(1, level?.Peak ?? 0);
            _hold -= dt;
            if (top >= _top) (_top, _hold) = (top, HoldSeconds);
            else if (level is null) _top *= MathF.Exp(-6 * dt);
            else if (_hold <= 0) _top = Math.Max(top, _top * MathF.Pow(10, -MarkFallDb * dt / 20));
            // 새로 잰 값으로 바로 옮기면 튀어 보인다. 머무는 동안 다 따라가므로 가리키는 값은 그대로다
            (Mark, _markSpeed) = Follow(Mark, _markSpeed, Place(_top), MarkStiff, dt);
            Lamp = level?.Peak >= FullScale ? 1 : Lamp * MathF.Exp(-dt / 0.3f);

            if (dt > 0) Trail.Insert(0, At);
            if (Trail.Count > Trails) Trail.RemoveAt(Trails);
            return At > 0.002f || Mark > 0.002f || Lamp > 0.01f;
        }

        // 부드럽게 출발해 부드럽게 멎는다
        private static (float At, float Speed) Follow(float at, float speed, float want, float stiff, float dt)
        {
            float gap = at - want, turn = (speed + stiff * gap) * dt, keep = MathF.Exp(-stiff * dt);
            return (Unit(want + (gap + turn) * keep), (speed - stiff * turn) * keep);
        }
    }
}
