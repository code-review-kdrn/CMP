using MusicPlayer.Appearance;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary>시각화에 쓰는 색. 왼쪽 0에서 오른쪽 1까지 이어지는 그라데이션을 256칸으로 펴 둔다.</summary>
public sealed class LightInk
{
    private const float PaleWhite = 0.35f, NeonWhite = 0.5f;      // 밝은 곳에 섞는 흰색

    private readonly uint[] _plain = new uint[256], _pale = new uint[256];

    public LightInk(SpectrumLook look)
    {
        var colors = look.Colors;
        for (int i = 0; i < 256; i++)
        {
            float at = i / 255f * (colors.Length - 1);
            int k = Math.Min((int)at, colors.Length - 2);
            _plain[i] = Mix(Opaque(colors[k]), Opaque(colors[k + 1]), at - k);
            _pale[i] = Mix(_plain[i], uint.MaxValue, look.Neon ? NeonWhite : PaleWhite);
        }
        Strength = look.Neon ? 1 : 0.75f;
    }

    /// <summary>둘레로 번지는 빛의 세기</summary>
    public float Strength { get; }

    public uint At(float hue) => _plain[Index(hue)];
    /// <summary>흰색을 섞어 더 밝은 색</summary>
    public uint PaleAt(float hue) => _pale[Index(hue)];

    private static int Index(float hue) => (int)(Math.Clamp(hue, 0, 1) * 255 + 0.5f);
    private static uint Opaque(Color c) => 0xFF000000 | (uint)c.R << 16 | (uint)c.G << 8 | c.B;

    /// <summary>네 값을 따로 섞는다.</summary>
    public static uint Mix(uint a, uint b, float t)
    {
        uint mixed = 0;
        for (int shift = 0; shift < 32; shift += 8)
        {
            float from = a >> shift & 255, to = b >> shift & 255;
            mixed |= (uint)(from + (to - from) * t + 0.5f) << shift;
        }
        return mixed;
    }
}
