using MusicPlayer.Playback;

namespace MusicPlayer.Controls;

/// <summary>오실로스코프. 지금 들리는 파형을 그대로 그린다. 좌우가 다르면 가운데 줄기에서 두 가닥이 갈라져 나온다.</summary>
public sealed class ScopePainter : LightPainter
{
    private const float Pitch = 2;              // 파형의 점 사이
    private const int Samples = 4;              // 점 하나로 묶는 샘플 수
    private const int Search = 1800, Lead = 120;        // 시작할 곳을 찾아보는 범위와, 찾은 곳보다 앞서 보여줄 샘플 수
    private const int Smooth = 56, Rise = 160;  // 시작할 곳을 찾을 때 잔물결을 지우는 길이와, 얼마나 크게 오르는지 보는 길이
    private const float Quiet = 0.03f;          // 이보다 작은 소리는 억지로 키우지 않는다
    private const int Trails = 5;
    private const float TrailSeconds = 0.036f;
    private const float ReadSeconds = 0.03f;    // 파형을 새로 읽는 사이
    private const float EaseSeconds = 0.018f;    // 새 파형으로 바뀌어 가는 빠르기. 두 번 거쳐서 출발과 도착이 모두 부드럽다

    private float[] _left = [], _right = [];
    private float[] _mid = [], _l = [], _r = [];        // 지금 모습. 점마다 -1~1
    private float[] _goalL = [], _goalR = [], _halfL = [], _halfR = [];     // 새로 읽은 파형과, 그리로 가는 중간
    private float _wait;
    private float _peak = 0.1f, _life, _since;
    private readonly List<float[]> _trail = [];         // 방금까지의 파형. 앞이 최근
    private float[] _y = [], _alpha = [];
    private uint[] _colors = [], _pale = [];
    // 칸마다 달라지지 않는 값: 눈금의 진하기, 선의 진하기, 파형의 높이
    private float[] _ruler = [], _edge = [], _open = [];
    private LightInk? _ink;

    public override (float Near, float Far) Glow => (0.75f, 1.3f);

    protected override void Arrange()
    {
        int points = Math.Max((int)(Width / Pitch) + 2, (Lead + Smooth + Rise) / Samples + 1);     // 좁아도 시작할 곳을 찾을 만큼은 읽는다
        if (points == _mid.Length) return;
        (_mid, _l, _r) = (new float[points], new float[points], new float[points]);
        (_goalL, _goalR, _halfL, _halfR) = (new float[points], new float[points], new float[points], new float[points]);
        (_left, _right) = (new float[points * Samples + Search], new float[points * Samples + Search]);
    }

    public override bool Step(ISoundSource? sound, float dt)
    {
        _wait -= dt;
        bool live = _left.Length > 0 && (_wait > 0 ? sound?.ReadMeter() is not null : sound?.ReadWave(_left, _right) == true);
        _life += ((live ? 1 : 0) - _life) * Toward(dt, 0.12f);
        _since += dt;
        if (!live) return _life >= 0.004f;
        if (_wait <= 0)
        {
            _wait = ReadSeconds;
            Read(Start());
        }
        float ease = Toward(dt, EaseSeconds), top = 0;
        for (int i = 0; i < _mid.Length; i++)
        {
            _halfL[i] += (_goalL[i] - _halfL[i]) * ease;
            _halfR[i] += (_goalR[i] - _halfR[i]) * ease;
            _l[i] += (_halfL[i] - _l[i]) * ease;
            _r[i] += (_halfR[i] - _r[i]) * ease;
            _mid[i] = (_l[i] + _r[i]) / 2;
            top = Math.Max(top, Math.Abs(_mid[i]));
        }
        _peak = Math.Max(Quiet, Math.Max(top, _peak + (top - _peak) * Toward(dt, 0.5f)));
        return true;
    }

    // 점마다 이웃한 샘플을 평균 낸다. 점 사이보다 잔 떨림은 보이지 않고 어지럽기만 하다
    private void Read(int from)
    {
        for (int i = 0; i < _goalL.Length; i++)
        {
            int begin = Math.Max(0, from + i * Samples - Samples), end = Math.Min(_left.Length, from + (i + 2) * Samples);
            float l = 0, r = 0;
            for (int k = begin; k < end; k++) { l += _left[k]; r += _right[k]; }
            (_goalL[i], _goalR[i]) = (l / (end - begin), r / (end - begin));
        }
    }

    // 지금 보이는 모습과 가장 닮은 곳에서 시작해서, 파형이 흐르거나 뒤집히지 않고 그 자리에서 모양만 바뀌게 한다
    private int Start()
    {
        const int apart = 4, shift = 3;     // 견줄 점 사이와, 시작할 곳을 옮겨 보는 간격
        float best = 0;
        int start = -1;
        for (int from = 0; from < Search; from += shift)
        {
            float alike = 0, size = 1e-6f;
            for (int i = 0; i < _mid.Length; i += apart)
            {
                float v = _left[from + i * Samples] + _right[from + i * Samples];
                alike += v * _mid[i];
                size += v * v;
            }
            if ((alike /= MathF.Sqrt(size)) > best) (best, start) = (alike, from);
        }
        return start >= 0 ? start : Rising();
    }

    // 아직 보이는 것이 없을 때. 소리가 아래에서 위로 가장 크게 넘어가는 곳
    private int Rising()
    {
        float sum = 0, best = 0;
        int start = Search / 2, first = Lead - Smooth / 2;
        for (int i = 0; i < Smooth; i++) sum += _left[first + i] + _right[first + i];
        for (int i = 1; i < Search; i++)
        {
            float before = sum;
            int added = first + i + Smooth - 1, gone = first + i - 1;
            sum += _left[added] + _right[added] - _left[gone] - _right[gone];
            if (before >= 0 || sum < 0) continue;
            float rise = 0;
            for (int k = Lead + i; k < Math.Min(Lead + i + Rise, _left.Length); k += 8) rise += _left[k] + _right[k];
            if (rise > best) (best, start) = (rise, i);
        }
        return start;
    }

    private void Prepare(LightCanvas canvas, LightInk ink)
    {
        int n = canvas.Columns;
        _ink = ink;
        if (_y.Length != n)
        {
            (_y, _alpha, _colors, _pale) = (new float[n], new float[n], new uint[n], new uint[n]);
            (_ruler, _edge, _open) = (new float[n], new float[n], new float[n]);
            _trail.Clear();
        }
        for (int i = 0; i < n; i++)
        {
            float x = canvas.X(i), inside = Math.Min(x, Width - x);
            (_colors[i], _pale[i]) = (ink.At(x / Width), ink.PaleAt(x / Width));
            (_ruler[i], _edge[i], _open[i]) = (0.3f * Ease(inside / (Width * 0.08f)), Ease(inside / (Width * 0.05f)), Ease(inside / 40));
        }
    }

    public override void Draw(LightCanvas canvas, LightInk ink)
    {
        int n = canvas.Columns;
        if (_y.Length != n || ink != _ink) Prepare(canvas, ink);
        float size = Height / 94, middle = 40 * size, tall = 30 * size, gain = 32 * size / _peak * _life;

        // 가운데 눈금
        Array.Fill(_y, middle);
        canvas.Curve(_y, 0.75f, _pale, _ruler);
        for (int i = -36; i <= 36; i++)
        {
            float x = Width / 2 + i * Width / 74;
            canvas.Dot(x, middle, 0.75f, i % 6 == 0 ? 6 : 3, ink.PaleAt(x / Width), 0.34f * Ease(Math.Min(x, Width - x) / (Width * 0.08f)));
        }

        void Shade(float alpha)
        {
            for (int i = 0; i < n; i++) _alpha[i] = alpha * _edge[i];
        }
        float[] Place(float[] wave, float[] to)
        {
            for (int i = 0; i < n; i++)
            {
                float at = canvas.X(i) / Pitch;
                int k = Math.Min((int)at, wave.Length - 2);
                to[i] = middle - tall * MathF.Tanh(Lerp(wave[k], wave[k + 1], at - k) * gain * _open[i] / tall);
            }
            return to;
        }

        if (Full)
            for (int i = 0; i < _trail.Count; i++)
            {
                Shade(0.36f * MathF.Pow(0.68f, i) * _life);
                canvas.Curve(_trail[i], 1.2f + i * 0.35f, _colors, _alpha);
            }
        Shade(0.5f);
        canvas.Curve(Place(_l, _y), 0.9f, _colors, _alpha);
        canvas.Curve(Place(_r, _y), 0.9f, _colors, _alpha);
        Shade(0.9f);
        canvas.Curve(Place(_mid, _y), 1.8f, _colors, _alpha);
        // 빔이 천천히 지나는 곳일수록 밝다
        for (int i = 0; i < n; i++)
        {
            float climb = i == 0 ? 0 : Math.Abs(_y[i] - _y[i - 1]) * canvas.Scale * Pitch, slow = 1 / (1 + climb * 0.22f);
            _alpha[i] *= 1.05f * Unit((slow - 0.1f) / 0.75f);
        }
        canvas.Curve(_y, 1.1f, _pale, _alpha);

        if (!Full || _since < TrailSeconds) return;
        _since = 0;
        var oldest = _trail.Count == Trails ? _trail[^1] : new float[n];
        if (_trail.Count == Trails) _trail.RemoveAt(Trails - 1);
        _y.CopyTo(oldest, 0);
        _trail.Insert(0, oldest);
    }
}
