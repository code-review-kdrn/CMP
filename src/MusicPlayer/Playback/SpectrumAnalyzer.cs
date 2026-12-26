using NAudio.Dsp;

namespace MusicPlayer.Playback;

/// <summary>소리 조각을 막대 높이로 바꾼다. 왼쪽이 낮은 음, 오른쪽이 높은 음.</summary>
public sealed class SpectrumAnalyzer
{
    private const int Bits = 13, Size = 1 << Bits, Half = Size / 2;
    private const double LowHz = 25, HighHz = 13000;      // 맨 왼쪽 막대는 가늘게 그리므로, 30Hz가 제 높이로 보이게 조금 더 아래에서 시작한다
    private const double ScaleHz = 200;     // 작을수록 저음이 화면에서 넓은 자리를 차지한다
    private const float RangeDb = 42;       // 가장 큰 막대에서 이만큼 작으면 높이 0
    private const float QuietDb = -45;      // 가장 큰 막대가 이보다 작으면 억지로 키우지 않는다. 곡의 조용한 도입부는 대개 이보다 크고, 시작 전의 잡음은 작다
    private const float QuietDrop = 0.5f;   // 그런 소리는 작아진 것보다 이 비율만큼 더 낮춰서, 잡음에 막대가 솟지 않게 한다
    private const float Sharpness = 0.9f;   // 주변보다 튀는 음을 더 뾰족하게
    private const double BassHz = 160, BassEndHz = 600;     // 저음 보정이 온전히 걸리는 곳과 끝나는 곳
    private const float BassSharpness = 0.15f, BassLiftDb = 5;

    private readonly int _rate;
    private readonly float[] _hann = new float[Size];
    private readonly Complex[] _fft = new Complex[Half], _turn = new Complex[Half];
    private Bar[] _bars = [];
    private float[] _db = [], _smooth = [];
    private float _peakDb = QuietDb;
    private long _lastTick = Environment.TickCount64;

    public SpectrumAnalyzer(int sampleRate)
    {
        _rate = sampleRate;
        for (int i = 0; i < Size; i++) _hann[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Size - 1)));
        for (int i = 0; i < Half; i++)
        {
            var (sin, cos) = Math.SinCos(-2 * Math.PI * i / Size);
            _turn[i] = new Complex { X = (float)cos, Y = (float)sin };
        }
    }

    /// <summary>분석할 모노 샘플을 채워 넣는 곳.</summary>
    public float[] Window { get; } = new float[Size];

    public void Analyze(Span<float> bars)
    {
        int n = bars.Length;
        if (n == 0) return;
        if (_bars.Length != n)
        {
            _bars = Layout(n);
            _db = new float[n];
            _smooth = new float[n];
        }

        // 샘플이 실수뿐이라 두 개씩 복소수 하나로 묶으면 절반 크기로 변환할 수 있다. Power가 다시 풀어낸다
        for (int i = 0; i < Half; i++)
            _fft[i] = new Complex { X = Window[2 * i] * _hann[2 * i], Y = Window[2 * i + 1] * _hann[2 * i + 1] };
        FastFourierTransform.FFT(true, Bits - 1, _fft);

        for (int i = 0; i < n; i++)
        {
            float power = 1e-20f;
            for (int k = _bars[i].From; k < _bars[i].To; k++) power = Math.Max(power, Power(k));
            _db[i] = 10 * MathF.Log10(power) + _bars[i].LiftDb;
        }

        for (int i = 0; i < n; i++)
        {
            float sum = 0;
            int c = 0;
            for (int k = Math.Max(0, i - 5); k <= Math.Min(n - 1, i + 5); k++, c++) sum += _db[k];
            _smooth[i] = sum / c;
        }
        float loudest = -200;
        foreach (float db in _db) loudest = Math.Max(loudest, db);

        // 곡의 음량에 천천히 맞춰지는 기준 높이
        long now = Environment.TickCount64;
        float dt = Math.Min(0.25f, (now - _lastTick) / 1000f);
        _lastTick = now;
        _peakDb = Math.Max(QuietDb, Math.Max(loudest, _peakDb - 8 * dt));
        float top = _peakDb + QuietDrop * Math.Max(0, QuietDb - loudest);

        for (int i = 0; i < n; i++)
        {
            var (_, _, _, sharp, bassDb, edge) = _bars[i];
            float db = _db[i] + sharp * (_db[i] - _smooth[i]) + bassDb;
            double h = Math.Pow(Math.Max(0, (db - top + RangeDb) / RangeDb), 1.9);
            h = 1.05 * (1 - Math.Exp(-1.35 * h));       // 큰 음끼리도 높이 차이가 남도록 위쪽을 부드럽게 누른다
            bars[i] = (float)Math.Min(1, h * edge);
        }
    }

    // 묶어서 변환한 결과에서 원래 k번째 주파수의 세기를 풀어낸다
    private float Power(int k)
    {
        Complex a = _fft[k], b = _fft[(Half - k) % Half], t = _turn[k];
        float evenX = a.X + b.X, evenY = a.Y - b.Y, oddX = a.Y + b.Y, oddY = b.X - a.X;
        float x = evenX + oddX * t.X - oddY * t.Y, y = evenY + oddX * t.Y + oddY * t.X;
        return (x * x + y * y) / 16;        // 절반 크기 변환은 두 배로 나오고, 위의 합들도 두 배다
    }

    // 막대 수가 같으면 달라지지 않는 값들. 매 프레임 다시 셈하지 않는다
    private Bar[] Layout(int n)
    {
        var bars = new Bar[n];
        double low = Scale(LowHz), step = (Scale(HighHz) - low) / n, binHz = (double)_rate / Size;
        for (int i = 0; i < n; i++)
        {
            double f0 = Hz(low + step * i), f1 = Hz(low + step * (i + 1));
            int from = (int)Math.Round(f0 / binHz), to = Math.Max(from + 1, (int)Math.Round(f1 / binHz));
            // 음악은 높은 음일수록 에너지가 작아서 옥타브마다 보정한다
            double lift = 4.2 * Math.Log2(Math.Max(f0, 120) / 120);
            // 저음은 막대 몇 개만 가늘게 솟아 눈에 띄지 않으므로, 덜 뾰족하게 하고 조금 키워 덩어리로 보이게 한다
            float bass = (float)Math.Clamp(Math.Log(BassEndHz / f0) / Math.Log(BassEndHz / BassHz), 0, 1);
            double x = (i + 0.5) / n;
            double taper = Math.Min(1, Math.Min(x / 0.01, (1 - x) / 0.03));     // 양 끝만 살짝 가늘게. 왼쪽은 저음이 가려지지 않게 더 짧다
            bars[i] = new(Math.Min(from, Half), Math.Min(to, Half), (float)lift,
                Sharpness + (BassSharpness - Sharpness) * bass, BassLiftDb * bass, Math.Sin(taper * Math.PI / 2));
        }
        return bars;
    }

    /// <param name="From">이 막대가 맡는 첫 주파수 칸. To 앞까지 맡는다</param>
    /// <param name="LiftDb">높은 음 보정</param>
    /// <param name="BassDb">저음 보정</param>
    /// <param name="Edge">양 끝을 가늘게 하는 비율</param>
    private readonly record struct Bar(int From, int To, float LiftDb, float Sharp, float BassDb, double Edge);

    // 낮은 음은 고르게, 높은 음은 옥타브 단위로 나누는 가로 눈금
    private static double Scale(double hz) => Math.Log(1 + hz / ScaleHz);
    private static double Hz(double scale) => ScaleHz * (Math.Exp(scale) - 1);
}
