namespace MusicPlayer.Playback;

/// <summary>
/// 왼쪽과 오른쪽 채널의 소리를 0~1의 밝기로 바꾼다. 크기 그대로면 늘 큰 소리가 나는 요즘 음악에서는 계속 켜져 있으므로,
/// 방금까지의 소리보다 얼마나 튀어 오르는지를 보고 박자마다 깜빡이게 한다. 조용한 구간에서는 깜빡임도 어둡다.
/// </summary>
public sealed class ChannelMeter
{
    private const double QuietDb = -40;         // 이보다 조용한 곡은 억지로 키우지 않는다
    private const double ForgetDb = 1;          // 가장 큰 소리의 기억이 1초에 내려가는 크기
    private const double FullDb = 8, DarkDb = 26;       // 가장 큰 소리보다 이만큼 작을 때까지는 온전히 밝고, 이만큼 작으면 꺼진다
    private const double EvenDb = 4, OneSidedDb = 15;   // 반대쪽보다 이만큼 작을 때까지는 온전히 밝고, 이만큼 작으면 꺼진다. 한쪽에서만 나는 소리가 드러나게
    private const double RecentSeconds = 0.8;   // '방금까지'의 길이
    private const double MinSwingDb = 1.5;      // 길게 이어지는 소리의 잔떨림까지 깜빡임으로 키우지 않는다
    private const double DarkJump = -0.2, FullJump = 0.8;   // 평소 오르내리는 폭의 몇 배만큼 튀어야 꺼지고(그 아래) 온전히 밝은지(그 위)

    private readonly Channel _left = new(), _right = new();
    private double _loudest = QuietDb;
    private long _lastTick = Environment.TickCount64;

    /// <param name="left">왼쪽 채널의 평균 세기 (샘플 제곱의 평균)</param>
    /// <param name="right">오른쪽 채널의 평균 세기</param>
    public (double Left, double Right) Measure(double left, double right)
    {
        long now = Environment.TickCount64;
        double dt = Math.Min(0.1, (now - _lastTick) / 1000.0);
        _lastTick = now;
        double l = Db(left), r = Db(right);
        _loudest = Math.Max(Math.Max(QuietDb, _loudest - ForgetDb * dt), Math.Max(l, r));     // 좌우가 같은 기준을 써야 치우친 소리가 드러난다
        double louder = Math.Max(l, r);
        return (Light(_left, l), Light(_right, r));

        // 튕기는 기타처럼 사이가 비는 소리는 평균이 아주 작으므로, 큰지 작은지는 지금 이 순간의 크기로 본다
        double Light(Channel channel, double db) =>
            channel.Jump(db, dt) * Fade(_loudest - db, FullDb, DarkDb) * Fade(louder - db, EvenDb, OneSidedDb);
    }

    // full까지는 1, dark부터는 0
    private static double Fade(double below, double full, double dark) => Math.Clamp((dark - below) / (dark - full), 0, 1);

    private static double Db(double power) => 10 * Math.Log10(power + 1e-7);

    private sealed class Channel
    {
        private double _usual = QuietDb, _swing = MinSwingDb;       // 방금까지의 평균 크기와, 거기서 오르내린 폭

        /// <summary>방금까지의 소리에서 얼마나 튀어 올랐는지 (0~1).</summary>
        public double Jump(double db, double dt)
        {
            double keep = Math.Exp(-dt / RecentSeconds);
            _usual = db + (_usual - db) * keep;
            double off = db - _usual;
            _swing = Math.Abs(off) + (_swing - Math.Abs(off)) * keep;

            // S자로 바꿔 어중간한 밝기는 빨리 지나가고, 박자마다 온전히 밝아졌다가 꺼지게 한다
            double jump = Math.Clamp((off / Math.Max(_swing, MinSwingDb) - DarkJump) / (FullJump - DarkJump), 0, 1);
            return jump * jump * (3 - 2 * jump);
        }
    }
}
