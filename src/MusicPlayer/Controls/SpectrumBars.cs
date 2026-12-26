using System.Numerics;
using System.Runtime.Intrinsics;
using Microsoft.UI.Composition;
using Color = Windows.UI.Color;

namespace MusicPlayer.Controls;

/// <summary>막대 그라데이션의 한 점.</summary>
/// <param name="White">흰색을 섞는 비율</param>
public readonly record struct FadeStop(float At, byte Alpha, float White = 0);

/// <summary>
/// 스펙트럼의 막대와 그 반사. 수백 개를 따로 움직이면 그것만으로 부하가 커서 그림 한 장에 그린다.
/// 그림에서 막대 하나는 가로 한 칸이고, 막대 폭과 사이 틈은 한 번만 만들어 두는 틀(_comb)로 잘라 낸다.
/// </summary>
public sealed class SpectrumBars
{
    private const float Rest = 0.02f;           // 소리가 없어도 남는 높이
    private const int FadeSteps = 256;

    private readonly float _pitch, _barWidth;
    private readonly PixelSurface _columns, _comb;
    private readonly SpriteVisual _visual;

    private int _bars, _rows;
    private float _floor, _gap, _height, _scale;
    private Vector128<float>[] _colors = [];
    private (float Color, float White)[] _fade = [], _mirrorFade = [];

    public SpectrumBars(Compositor compositor, float pitch, float barWidth)
    {
        (_pitch, _barWidth) = (pitch, barWidth);
        _columns = new PixelSurface(compositor, CompositionBitmapInterpolationMode.NearestNeighbor);
        _comb = new PixelSurface(compositor, CompositionBitmapInterpolationMode.NearestNeighbor);
        foreach (var brush in new[] { _columns.Brush, _comb.Brush })
        {
            brush.Stretch = CompositionStretch.None;
            brush.HorizontalAlignmentRatio = brush.VerticalAlignmentRatio = 0;
        }
        var cut = compositor.CreateMaskBrush();
        cut.Source = _columns.Brush;
        cut.Mask = _comb.Brush;
        _visual = compositor.CreateSpriteVisual();
        _visual.Brush = cut;
    }

    public Visual Visual => _visual;

    /// <param name="left">첫 막대의 왼쪽 끝</param>
    /// <param name="floor">바닥선의 높이. 막대는 여기까지 자란다</param>
    /// <param name="gap">바닥선과 반사 사이 틈</param>
    /// <param name="height">반사까지 더한 전체 높이</param>
    /// <param name="scale">화면 배율. 막대 끝이 또렷하도록 실제 픽셀에 맞춰 그린다</param>
    public void Resize(int bars, float left, float floor, float gap, float height, float scale)
    {
        (_bars, _floor, _gap, _height, _scale) = (bars, floor * scale, gap * scale, height * scale, scale);
        _rows = (int)MathF.Ceiling(_height);
        _columns.Resize(bars, _rows);

        // 칸의 경계가 막대 사이 틈의 가운데에 오게 놓는다
        float start = left - (_pitch - _barWidth) / 2, edge = MathF.Floor(start * scale) / scale;
        int width = (int)MathF.Ceiling((start - edge + bars * _pitch) * scale);
        _visual.Offset = new Vector3(edge, 0, 0);
        _visual.Size = new Vector2(width, _rows) / scale;
        _columns.Brush.Offset = new Vector2(start - edge, 0);
        _columns.Brush.Scale = new Vector2(_pitch, 1 / scale);

        _comb.Resize(width, 1);
        _comb.Brush.Scale = new Vector2(1 / scale, _rows / scale);
        for (int x = 0; x < width; x++)
        {
            float from = (edge - left) * scale + x, to = from + 1, covered = 0;       // 첫 막대에서 잰 픽셀의 양 끝
            for (int bar = Math.Max(0, (int)(from / (_pitch * scale)) - 1); bar < bars && bar * _pitch * scale < to; bar++)
                covered += Math.Max(0, Math.Min(to, (bar * _pitch + _barWidth) * scale) - Math.Max(from, bar * _pitch * scale));
            _comb.Pixels[x] = PixelSurface.Pack(Vector128.Create(covered * 255));
        }
        _comb.Upload();
    }

    /// <param name="colorAt">왼쪽 0에서 오른쪽 1까지의 색</param>
    /// <param name="fade">막대의 위에서 아래로</param>
    /// <param name="mirrorFade">반사의 위에서 아래로. 비어 있으면 반사를 그리지 않는다</param>
    public void Paint(Func<float, Color> colorAt, FadeStop[] fade, FadeStop[] mirrorFade)
    {
        _colors = new Vector128<float>[_bars];
        for (int i = 0; i < _bars; i++)
        {
            var c = colorAt((i + 0.5f) / _bars);
            _colors[i] = Vector128.Create(c.B, c.G, c.R, 255f);
        }
        (_fade, _mirrorFade) = (Steps(fade), Steps(mirrorFade));
    }

    /// <summary>막대 높이(0~1)에 맞춰 다시 그린다.</summary>
    public void Draw(ReadOnlySpan<float> levels)
    {
        if (levels.Length != _colors.Length) return;
        if (_comb.Lost) _comb.Upload();
        Array.Clear(_columns.Pixels);
        for (int i = 0; i < levels.Length; i++)
        {
            float level = Math.Clamp(levels[i], Rest, 1);
            Fill(i, _floor * (1 - level), _floor, _fade);
            if (_mirrorFade.Length > 0) Fill(i, _floor + _gap, _floor + _gap + (_height - _floor - _gap) * level, _mirrorFade);
        }
        _columns.Upload();
    }

    // 끝이 픽셀 중간에 걸치면 걸친 만큼만 옅게 칠한다
    private void Fill(int bar, float from, float to, (float Color, float White)[] fade)
    {
        var pixels = _columns.Pixels;
        var color = _colors[bar];
        float step = (FadeSteps - 1) / (to - from);
        int end = Math.Min(_rows, (int)MathF.Ceiling(to));
        for (int y = (int)from; y < end; y++)
        {
            float covered = Math.Min(y + 1, to) - Math.Max(y, from);
            var (tone, white) = fade[(int)Math.Clamp((y + 0.5f - from) * step, 0, FadeSteps - 1)];
            pixels[y * _bars + bar] = PixelSurface.Pack(color * (tone * covered) + Vector128.Create(255 * white * covered));
        }
    }

    private static (float Color, float White)[] Steps(FadeStop[] fade)
    {
        if (fade.Length == 0) return [];
        var steps = new (float, float)[FadeSteps];
        for (int i = 0, k = 0; i < FadeSteps; i++)
        {
            float at = (float)i / (FadeSteps - 1);
            while (k < fade.Length - 2 && at > fade[k + 1].At) k++;
            float t = (at - fade[k].At) / (fade[k + 1].At - fade[k].At);
            float alpha = float.Lerp(fade[k].Alpha, fade[k + 1].Alpha, t) / 255, white = float.Lerp(fade[k].White, fade[k + 1].White, t);
            steps[i] = (alpha * (1 - white), alpha * white);
        }
        return steps;
    }
}
