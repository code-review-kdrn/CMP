using MusicPlayer.Playback;

namespace MusicPlayer.Controls;

/// <summary>오로라. 빛의 커튼 세 겹이 겹쳐 물결치고, 그 자리의 음이 커지면 높이 솟는다. 아래에는 물에 비친 모습이 깔린다.</summary>
public sealed class AuroraPainter : LightPainter
{
    private const int Points = 156, Shades = 128;
    // 커튼마다 진하기, 바닥에서 띄운 높이, 물결치는 빠르기. 뒤의 것부터
    private static readonly (float Power, float Lift, float Speed)[] s_curtains = [(0.4f, 7, 0.55f), (0.5f, 3.5f, -0.8f), (0.85f, 0, 1)];

    private readonly Levels _levels = new();
    private readonly float[] _soft = new float[Points];     // 이웃한 음과 섞어 부드럽게 한 높이
    private readonly uint[] _shades = new uint[256 * Shades];       // 색마다, 커튼 한 줄기를 위에서 아래로
    private LightInk? _ink;
    private float _time, _life;

    public override (float Near, float Far) Glow => (0.28f, 0.75f);
    public override float MaxScale => 1;        // 윤곽이 부드러워 더 촘촘히 그려도 차이가 없다

    public override bool Step(ISoundSource? sound, float dt)
    {
        bool moving = _levels.Step(sound, dt);
        _life += ((moving ? 1 : 0) - _life) * Toward(dt, 0.25f);
        _time += dt * (0.5f + 0.9f * _levels.Bass) * _life;
        for (int i = 0; i < Points; i++)
        {
            float sum = 0;
            for (int k = -3; k <= 3; k++) sum += (4 - Math.Abs(k)) * _levels[(float)(i + k) / (Points - 1)];
            _soft[i] = sum / 16;
        }
        return moving || _life > 0.01f;
    }

    // 밑단이 가장 밝고, 위로 갈수록 이웃한 색으로 물들며 사라진다
    private void Dye(LightInk ink)
    {
        _ink = ink;
        for (int i = 0; i < Shades; i++)
        {
            float y = (i + 0.5f) / Shades, hem = y > 0.9f ? 1 - Ease((y - 0.9f) / 0.1f) : 1;
            float alpha = (y > 0.9f ? 1 : MathF.Pow(y / 0.9f, 1.7f)) * hem, white = 0.34f * Ease((y - 0.7f) / 0.2f) * hem;
            for (int hue = 0; hue < 256; hue++)
                _shades[hue * Shades + i] = LightInk.Mix(0, LightInk.Mix(ink.At(Math.Abs(hue - 46 * (1 - y)) / 255), uint.MaxValue, white), alpha);
        }
    }

    private float Soft(float x)
    {
        float at = Unit(x) * (Points - 1);
        int k = Math.Min((int)at, Points - 2);
        return Lerp(_soft[k], _soft[k + 1], at - k);
    }

    public override void Draw(LightCanvas canvas, LightInk ink)
    {
        if (ink != _ink) Dye(ink);
        float size = Height / 94, floor = 62 * size;
        for (int lay = 0; lay < s_curtains.Length; lay++)
        {
            var (power, lift, speed) = s_curtains[lay];
            float q = lay * 2.1f, t = _time * speed;
            for (int i = 0; i < canvas.Columns; i += 2)     // Strip이 두 칸씩 칠한다
            {
                float x = canvas.X(i) / Width;
                var (wave, bend) = MathF.SinCos(x * 15 + t * 0.9f + q);
                var (ripple, bendMore) = MathF.SinCos(x * 31 - t * 1.3f + q * 2);
                float fold = wave + 0.6f * ripple, turn = Math.Abs(bend * 15 + bendMore * 18.6f);
                float ray = 0.72f + 0.28f * MathF.Sin(x * 190 + 9 * MathF.Sin(x * 11 + _time * 0.5f + q) + t * 2.1f) * MathF.Sin(x * 83 - t * 1.1f + q);
                float level = Soft(x + fold * 0.011f + lay * 0.012f - 0.012f), edge = Ease(Math.Min(x, 1 - x) / 0.07f);
                float high = Math.Min(56 - lift, 7 + 74 * MathF.Pow(level, 0.85f) * (0.86f + 0.14f * ray)) * (1.08f - lay * 0.1f) * Lerp(0.55f, 1, edge) * size;
                // 천이 접힌 자리는 빛이 겹쳐 더 밝다
                float alpha = Unit(power * edge * ray * (0.16f + 0.95f * MathF.Sqrt(level)) * (0.62f + 0.38f * (1 - Math.Min(1, turn / 22))));
                var shades = _shades.AsSpan((int)(Unit(x + fold * 0.03f) * 255) * Shades, Shades);
                float hem = floor - lift * size + fold * 1.7f + 2;
                canvas.Strip(i, hem - high - 4, hem, shades, alpha);
                if (lay > 0 && Full) canvas.Strip(i, floor + 4 + 0.42f * (high + 4), floor + 4, shades, alpha * 0.3f);
            }
        }
        for (int i = 0; i < canvas.Columns; i++)
        {
            float x = canvas.X(i) / Width;
            canvas.Dot(canvas.X(i), floor + 3.4f, 1 / canvas.Scale, 0.8f, ink.PaleAt(x), 0.5f * Ease(Math.Min(x, 1 - x) / 0.12f));
        }
    }
}
