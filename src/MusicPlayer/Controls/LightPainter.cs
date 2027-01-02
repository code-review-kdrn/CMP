using MusicPlayer.Playback;

namespace MusicPlayer.Controls;

/// <summary>시각화에 적는 글자. 자리는 글자의 가운데.</summary>
/// <param name="Hue">색의 자리. <see cref="LightInk"/> 참고</param>
public readonly record struct LightLabel(string Text, float X, float Y, float Size, float Hue, float Opacity);

/// <summary>
/// 시각화 하나. 소리를 읽어 움직이고 <see cref="LightCanvas"/>에 그린다. 화면에 내보내는 것은 <see cref="LightView"/>가 맡는다.
/// 새 시각화는 이것을 이어받아 만들고 <see cref="Appearance.Visualizers"/>에 한 줄 더한다.
/// </summary>
public abstract class LightPainter
{
    protected float Width { get; private set; }
    protected float Height { get; private set; }
    /// <summary>false면 부하를 줄여 그린다.</summary>
    protected bool Full { get; private set; } = true;

    /// <summary>둘레로 번지는 빛의 세기. 가까운 것과 먼 것</summary>
    public abstract (float Near, float Far) Glow { get; }
    /// <summary>화면의 배율이 높아도 이보다 촘촘하게 그리지 않는다.</summary>
    public virtual float MaxScale => 2;
    public virtual IEnumerable<LightLabel> Labels => [];

    public void Resize(float width, float height, bool full)
    {
        (Width, Height, Full) = (width, height, full);
        Arrange();
    }

    protected virtual void Arrange() { }

    /// <summary>소리를 읽어 dt초만큼 움직인다.</summary>
    /// <returns>재생이 멈췄고 더 움직일 것도 없으면 false</returns>
    public abstract bool Step(ISoundSource? sound, float dt);

    public abstract void Draw(LightCanvas canvas, LightInk ink);

    /// <summary>그림 뒤에서 비추는 빛을 더한다. canvas는 방금 <see cref="Draw"/>로 그린 것</summary>
    public virtual void Shine(LightGlow glow, LightCanvas canvas, LightInk ink) { }

    protected static float Lerp(float a, float b, float t) => a + (b - a) * t;
    protected static float Unit(float x) => Math.Clamp(x, 0, 1);
    protected static float Ease(float x) { x = Unit(x); return x * x * (3 - 2 * x); }
    /// <summary>목표까지 dt초 동안 다가가는 비율. seconds가 길수록 느리다.</summary>
    protected static float Toward(float dt, float seconds) => 1 - MathF.Exp(-dt / seconds);

    /// <summary>스펙트럼을 부드럽게 따라가는 값. 높이가 <see cref="SpectrumView"/>와 같게 움직인다.</summary>
    protected sealed class Levels
    {
        private const int Count = 206;
        private const float RiseSeconds = 0.025f, FallSeconds = 0.13f;
        private const int BassCount = 23;       // 저음으로 치는 막대 수. 150Hz쯤까지

        private readonly float[] _target = new float[Count], _now = new float[Count];

        /// <summary>저음의 크기 (0~1)</summary>
        public float Bass { get; private set; }

        /// <summary>왼쪽 0(낮은 음)에서 오른쪽 1(높은 음)까지의 높이 (0~1)</summary>
        public float this[float x]
        {
            get
            {
                float at = Math.Clamp(x, 0, 1) * (Count - 1);
                int k = Math.Min((int)at, Count - 2);
                return _now[k] + (_now[k + 1] - _now[k]) * (at - k);
            }
        }

        /// <returns>재생이 멈췄고 다 가라앉았으면 false</returns>
        public bool Step(ISoundSource? sound, float dt)
        {
            bool live = sound?.ReadSpectrum(_target) == true;
            if (!live) Array.Clear(_target);
            float rise = Toward(dt, RiseSeconds), fall = Toward(dt, FallSeconds), highest = 0, bass = 0;
            for (int i = 0; i < Count; i++)
            {
                float gap = _target[i] - _now[i];
                _now[i] += gap * (gap > 0 ? rise : fall);
                highest = Math.Max(highest, _now[i]);
                if (i < BassCount) bass += _now[i];
            }
            Bass = Math.Min(1, bass / BassCount * 1.25f);
            return live || highest >= 0.004f;
        }
    }
}
