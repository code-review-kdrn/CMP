using MusicPlayer.Playback;

namespace MusicPlayer.Controls;

/// <summary>은하. 별마다 맡은 음이 있어서 그 음이 나면 떠오르고 밝아진다. 가운데가 낮은 음이고, 저음이 튀면 빛의 고리가 퍼져 나간다.</summary>
public sealed class GalaxyPainter : LightPainter
{
    private const int Count = 2800, FewCount = 900;
    private const float Tilt = 0.084f, Lean = -0.022f;      // 옆에서 내려다보는 각도와, 비스듬히 기운 정도
    private const float RingSeconds = 1 / 1.15f, RingWidth = 0.045f, RingEnd = 1.25f;

    private readonly Levels _levels = new();
    private readonly Star[] _stars = new Star[Count];
    private readonly List<float> _rings = [];       // 퍼지는 고리의 반지름. 1이 은하의 끝
    private float _spin, _usual, _rest, _life;

    public override (float Near, float Far) Glow => (1, 2.4f);

    public GalaxyPainter()
    {
        var random = new Random(11);        // 켤 때마다 같은 모양
        float Next() => random.NextSingle();
        float Bell() => (Next() + Next() + Next() + Next() - 2) / 2;
        for (int i = 0; i < Count; i++)
        {
            float away = 0.035f + 0.965f * MathF.Pow(Next(), 1.05f);
            // 두 팔을 따라 모여 있고, 다섯 중 하나는 아무 데나 흩어져 있다
            float turn = i % 5 == 0 ? Next() * MathF.Tau : i % 2 * MathF.PI + MathF.Log(away + 0.07f) * 2.5f + Bell() * (0.55f + 0.35f * away);
            var (sin, cos) = MathF.SinCos(turn);
            _stars[i] = new(away, cos * away, sin * away, Bell(), MathF.Pow(Next(), 7), 0.25f + 0.75f * MathF.Pow(Next(), 2), Unit(away * 1.02f + Bell() * 0.1f));
        }
    }

    public override bool Step(ISoundSource? sound, float dt)
    {
        bool moving = _levels.Step(sound, dt);
        _life += ((moving ? 1 : 0) - _life) * Toward(dt, 0.25f);
        float bass = _levels.Bass;
        _spin = (_spin + dt * (0.1f + 0.3f * bass) * _life) % MathF.Tau;
        _usual += (bass - _usual) * Toward(dt, 0.35f);
        _rest -= dt;
        for (int i = _rings.Count - 1; i >= 0; i--)
            if ((_rings[i] += dt / RingSeconds) > RingEnd) _rings.RemoveAt(i);
        if (bass > _usual + 0.085f && _rest <= 0)
        {
            _rings.Add(0);
            _rest = 0.24f;
        }
        return moving || _rings.Count > 0 || _life > 0.01f;
    }

    public override void Draw(LightCanvas canvas, LightInk ink)
    {
        float size = Height / 94, center = Width / 2, middle = 40 * size, wide = Width * 0.49f, tall = wide * size * Math.Min(1, 620 / Width);
        var (sin, cos) = MathF.SinCos(_spin);
        foreach (ref readonly var star in _stars.AsSpan(0, Full ? Count : FewCount))
        {
            float x = star.X * cos - star.Y * sin, depth = star.X * sin + star.Y * cos, level = _levels[star.Away * 0.96f], ring = 0;
            foreach (float at in _rings)
            {
                float off = (star.Away - at) / RingWidth;
                if (Math.Abs(off) < 3) ring = Math.Max(ring, MathF.Exp(-off * off) * (1.1f - at * 0.8f));
            }
            float sx = center + x * wide, sy = middle + (depth * Tilt + x * Lean) * tall - star.Up * (3 + 5 * (1 - star.Away) + 34 * level + 6 * ring) * size;
            float near = 0.72f + 0.38f * depth, alpha = Unit((0.55f + 1.3f * level + 0.85f * ring) * star.Bright * near * (1.12f - 0.45f * star.Away) + 0.1f);
            float side = (1 + 1.25f * star.Size + 0.8f * level * star.Bright + 0.5f * ring) * near;
            uint color = ring > 0.5f || star.Size > 0.6f || star.Away < 0.1f ? ink.PaleAt(star.Hue) : ink.At(star.Hue);
            canvas.Dot(sx, sy, side, side, color, alpha);
            if (star.Size <= 0.72f || alpha <= 0.3f) continue;
            float ray = 1.5f + 5 * alpha;       // 큰 별은 십자로 반짝인다
            canvas.Dot(sx, sy, 2 * ray, 0.6f, color, alpha * 0.5f);
            canvas.Dot(sx, sy, 0.6f, 1.2f * ray, color, alpha * 0.5f);
        }
    }

    public override void Shine(LightGlow glow, LightCanvas canvas, LightInk ink)
    {
        float size = Height / 94, bass = _levels.Bass, x = Width / 2, y = 40 * size, light = 0.42f + 0.55f * bass;
        uint color = ink.At(0.12f);
        glow.Shine(x, y, Width * 0.435f, 23 * size, color, light * 0.55f, Lean);
        glow.Shine(x, y, 70 + 40 * bass, (17 + 9 * bass) * size, color, light * 0.9f, Lean);
        glow.Shine(x, y, 20 + 13 * bass, (8.5f + 5.5f * bass) * size, ink.PaleAt(0.08f), Math.Min(1, light * 1.1f), Lean);
    }

    /// <param name="Away">가운데에서 떨어진 거리. 맡은 음이기도 하다</param>
    /// <param name="Up">원반에서 위(+)나 아래(-)로 벗어난 정도</param>
    private readonly record struct Star(float Away, float X, float Y, float Up, float Size, float Bright, float Hue);
}
