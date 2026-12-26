using Windows.Graphics.Imaging;
using Color = Windows.UI.Color;

namespace MusicPlayer.Appearance;

/// <summary>앨범아트에서 고른 색. Glass는 가장 넓게 보이는 색, Spectrum은 스펙트럼용 그라데이션.</summary>
public sealed record ArtColors(Color Glass, Color[] Spectrum);

public static class ArtColor
{
    private const int Side = 64, HueBins = 24;
    private const int MaxHues = 4;              // 그라데이션에 쓸 색상대 수
    private const int Taken = 2;                // 고른 색의 양쪽 30도는 다시 고르지 않는다
    private const double MinShare = 0.05;       // 대표 색상대에 비해 이보다 적게 쓰인 색은 무시

    public static async Task<ArtColors> PickAsync(byte[] image)
    {
        using var stream = new MemoryStream(image).AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var pixels = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Rgba8, BitmapAlphaMode.Ignore,
            new BitmapTransform { ScaledWidth = Side, ScaledHeight = Side, InterpolationMode = BitmapInterpolationMode.Fant },
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        byte[] rgba = pixels.DetachPixelData();
        // 유리는 회색이라도 가장 넓은 색을, 스펙트럼은 색이 있는 것 중에서 여러 색을 쓴다
        return new(ForGlass(MostSeen(rgba)), ForSpectrum(PickHues(rgba)));
    }

    /// <summary>가장 넓게 보이는 색. 회색·검정·흰색도 센다.</summary>
    private static Hsv MostSeen(byte[] rgba)
    {
        const double near = 0.035;          // 이만큼 떨어진 색까지 거의 같은 색으로 센다
        const double shade = 0.35;          // 밝기 차이는 덜 따진다. 명암이 진 한 색이 여러 색으로 나뉘지 않게
        const double vivid = 0.6;           // 넓이가 비슷하면 진한 색이 더 눈에 띄므로 이만큼까지 더 쳐준다
        const double cell = 0.015;

        // 점마다 견주면 느리므로 거의 같은 색끼리 먼저 묶는다
        var cells = new Dictionary<(int, int, int), (int Count, double R, double G, double B)>();
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            var (r, g, b) = (rgba[i] / 255.0, rgba[i + 1] / 255.0, rgba[i + 2] / 255.0);
            var (light, x, y) = Lab((r, g, b));
            var key = ((int)Math.Round(light * shade / cell), (int)Math.Round(x / cell), (int)Math.Round(y / cell));
            var sum = cells.GetValueOrDefault(key);
            cells[key] = (sum.Count + 1, sum.R + r, sum.G + g, sum.B + b);
        }

        double most = 0;
        (double Count, double R, double G, double B) best = default;
        foreach (var (l, x, y) in cells.Keys)
        {
            (double Count, double R, double G, double B) around = default;
            foreach (var ((l2, x2, y2), c) in cells)
            {
                double far = ((l - l2) * (l - l2) + (x - x2) * (x - x2) + (y - y2) * (y - y2)) * cell * cell;
                double w = Math.Exp(-far / (2 * near * near));
                around = (around.Count + w * c.Count, around.R + w * c.R, around.G + w * c.G, around.B + w * c.B);
            }
            double score = around.Count * (1 + vivid * Colorfulness(Math.Sqrt(x * x + y * y) * cell));
            if (score > most) (most, best) = (score, around);
        }
        return Hsv.From(best.R / best.Count, best.G / best.Count, best.B / best.Count);
    }

    /// <summary>눈에 띄는 색상대를 넓이와 색의 세기 순서로 고르고, 각 색상대의 평균색을 돌려준다.</summary>
    private static List<ArtHue> PickHues(byte[] rgba)
    {
        const int spread = 2;       // 한 무리로 셀 색조의 폭(양쪽 30도). 연한 색일수록 이웃한 색조로 넓게 퍼진다
        var weight = new double[HueBins];
        var pixels = new List<(Hsv C, double Chroma, double W)>(rgba.Length / 4);
        double gray = 0;
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            var (r, g, b) = (rgba[i] / 255.0, rgba[i + 1] / 255.0, rgba[i + 2] / 255.0);
            var c = Hsv.From(r, g, b);
            double chroma = Perceive((r, g, b)).Chroma, w = Colorfulness(chroma);
            pixels.Add((c, chroma, w));
            weight[Bin(c.H)] += w;
            gray += c.V;
        }
        if (weight.Sum() / pixels.Count < 0.002) return [new(new(0, 0, gray / pixels.Count), 0)];     // 흑백 그림

        // 고른 무리는 빼고 남은 것에서 다음 색을 찾는다
        var picked = new List<ArtHue>();
        double most = 0;
        while (picked.Count < MaxHues)
        {
            var score = Enumerable.Range(0, HueBins).Select(i => Enumerable.Range(-spread, 2 * spread + 1)
                .Sum(d => weight[(i + d + HueBins) % HueBins] * (1 - Math.Abs(d) / (spread + 1.0)))).ToArray();
            int best = Array.IndexOf(score, score.Max());
            most = Math.Max(most, score[best]);
            if (score[best] < most * MinShare) break;
            picked.Add(Average(pixels, best));
            for (int d = -Taken; d <= Taken; d++) weight[(best + d + HueBins) % HueBins] = 0;
        }
        return picked;
    }

    private static ArtHue Average(List<(Hsv C, double Chroma, double W)> pixels, int bin)
    {
        double x = 0, y = 0, s = 0, v = 0, sum = 1e-9;
        var near = new List<(double Chroma, double W)>();
        foreach (var (c, chroma, w) in pixels)
        {
            if (Distance(Bin(c.H), bin) > 1) continue;
            x += Math.Cos(c.H * 2 * Math.PI) * w;
            y += Math.Sin(c.H * 2 * Math.PI) * w;
            s += c.S * w; v += c.V * w; sum += w;
            near.Add((chroma, w));
        }
        double hue = Math.Atan2(y, x) / (2 * Math.PI);
        return new(new(hue < 0 ? hue + 1 : hue, s / sum, v / sum), Strongest(near, sum * 0.1));
    }

    // 진한 쪽부터 세어 share만큼 찼을 때의 색 세기. 평균은 그늘과 옅은 가장자리에 묻혀서, 눈에 띄는 색보다 훨씬 흐리다
    private static double Strongest(List<(double Chroma, double W)> pixels, double share)
    {
        foreach (var (chroma, w) in pixels.OrderByDescending(p => p.Chroma))
            if ((share -= w) <= 0) return chroma;
        return 0;
    }

    // 흰 글씨가 읽히는 밝기로 맞춘다. 어둡게 하면 색이 흐려 보이므로 그만큼 진하게 하되, 회색은 회색으로 남긴다
    private static Color ForGlass(Hsv c)
    {
        var (r, g, b) = new Hsv(c.H, Math.Min(c.S * 1.4, Math.Max(c.S, 0.78)), Math.Clamp(c.V, 0.12, 0.62)).ToRgb();
        double luma = 0.299 * r + 0.587 * g + 0.114 * b;
        double k = luma > 0.42 ? 0.42 / luma : 1;       // 노랑·초록은 같은 밝기 값이어도 더 밝아 보인다
        return Color.FromArgb(255, (byte)(r * k * 255), (byte)(g * k * 255), (byte)(b * k * 255));
    }

    // 유리도 같은 앨범아트 색일 수 있으므로 형광색으로 올려 구분되게 한다. 색이 적으면 이웃한 색으로 채운다
    private static Color[] ForSpectrum(List<ArtHue> hues)
    {
        var first = hues[0];
        if (first.Color.S < 0.02) return [Neon(first), Neon(first, 0.5), Neon(first)];
        if (hues.Count == 1) return [Neon(first.Turn(-10)), Neon(first, 0.1), Neon(first.Turn(10), 0.3), Neon(first, 0.6)];
        // 두 색 사이가 탁해지지 않게 밝은 색을 거쳐 간다
        if (hues.Count == 2) return [Neon(first), Neon(first, 0.35), Neon(hues[1], 0.35), Neon(hues[1])];

        // 색상환에서 가장 넓은 빈틈 다음 색부터 차례로 이어야 이웃한 색끼리 자연스럽다
        var sorted = hues.OrderBy(c => c.Color.H).ToList();
        int start = Enumerable.Range(0, sorted.Count)
            .MaxBy(i => (sorted[i].Color.H - sorted[(i + sorted.Count - 1) % sorted.Count].Color.H + 1) % 1);
        return Enumerable.Range(0, sorted.Count).Select(i => Neon(sorted[(start + i) % sorted.Count])).ToArray();
    }

    // 그림에서 보이는 세기에 맞춰 선명하게 올린다. 옅은 색은 배경에 묻히지 않게 더 올리되 원색까지는 가지 않는다.
    // 빨강·파랑·보라는 그래도 어두우므로 가까운 형광색(노랑·하늘·자홍) 쪽으로 조금 돌리고,
    // 모자란 밝기는 흰색을 섞어 채운다. lighten: 흰색을 최소한 섞을 비율
    private static Color Neon(ArtHue hue, double lighten = 0)
    {
        const double maxSaturation = 0.8;
        const int maxTurn = 10;
        const double bright = 0.5, brightEnough = 0.25;
        var c = hue.Color;
        bool gray = c.S < 0.02;
        c = gray ? new(0, 0, 0.88) : new(c.H, maxSaturation, 1);
        if (!gray)
        {
            double chroma = 0.63 * Math.Pow(hue.Chroma, 0.6);       // 0.05 → 0.10, 0.17 → 0.22, 0.25 → 0.27
            while (c.S > 0 && Perceive(c.ToRgb()).Chroma > chroma) c = c with { S = c.S - 0.01 };
            // 옅은 색은 가장 밝게 두면 희게 떠 버린다
            double lightest = 0.8 + 0.6 * chroma;
            while (Perceive(c.ToRgb()).Lightness > lightest) c = c with { V = c.V - 0.01 };
            double toNeon = new[] { 60, 180, 300 }.Select(h => Math.IEEERemainder(h - c.H * 360, 360)).MinBy(Math.Abs);
            for (int i = 0; i < maxTurn && i < Math.Abs(toNeon) && Luminance(c.ToRgb()) < bright; i++) c = c.Turn(Math.Sign(toNeon));
        }
        var rgb = c.ToRgb();
        while (Luminance(Lighten(rgb, lighten)) < brightEnough) lighten += 0.01;
        var (r, g, b) = Lighten(rgb, lighten);
        return Color.FromArgb(255, (byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
    }

    private static (double R, double G, double B) Lighten((double R, double G, double B) c, double t) =>
        (c.R + (1 - c.R) * t, c.G + (1 - c.G) * t, c.B + (1 - c.B) * t);

    // 눈에 보이는 밝기 (0~1)
    private static double Luminance((double R, double G, double B) c) =>
        0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

    private static double Linear(double x) => x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);

    // 색이 있는 정도 (0~1). 넓게 칠한 연한 머리색도 작고 진한 색에 묻히지 않게,
    // 회색과 검정은 0이고, 어느 정도 색이 보이면 더 진해도 크게 더 세지 않는다
    private static double Colorfulness(double chroma)
    {
        const double none = 0.02, full = 0.16;
        return Math.Clamp((chroma - none) / (full - none), 0, 1);
    }

    // 눈에 보이는 밝기(0~1)와 색의 세기. 세기는 회색이 0, 피부색이 0.05쯤, 원색이 0.2~0.3이다
    private static (double Lightness, double Chroma) Perceive((double R, double G, double B) c)
    {
        var (light, x, y) = Lab(c);
        return (light, Math.Sqrt(x * x + y * y));
    }

    // OKLab. 두 색 사이의 거리가 눈에 보이는 차이와 비슷하다
    private static (double Lightness, double X, double Y) Lab((double R, double G, double B) c)
    {
        var (r, g, b) = (Linear(c.R), Linear(c.G), Linear(c.B));
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        double light = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s;
        double x = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s;
        double y = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
        return (light, x, y);
    }

    private static int Bin(double h) => (int)(h * HueBins) % HueBins;
    private static int Distance(int a, int b) => Math.Min(Math.Abs(a - b), HueBins - Math.Abs(a - b));

    /// <param name="Color">그 색상대의 평균색</param>
    /// <param name="Chroma">그 색이 그림에서 눈에 보이는 세기. <see cref="Perceive"/> 참고</param>
    private readonly record struct ArtHue(Hsv Color, double Chroma)
    {
        public ArtHue Turn(double degrees) => this with { Color = Color.Turn(degrees) };
    }

    private readonly record struct Hsv(double H, double S, double V)
    {
        public static Hsv From(double r, double g, double b)
        {
            double max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b));
            if (d == 0) return new(0, 0, max);
            double h = max == r ? (g - b) / d : max == g ? 2 + (b - r) / d : 4 + (r - g) / d;
            return new((h / 6 + 1) % 1, d / max, max);
        }

        /// <summary>색상환에서 돌린다 (도).</summary>
        public Hsv Turn(double degrees) => this with { H = (H + degrees / 360 + 1) % 1 };

        public (double R, double G, double B) ToRgb()
        {
            var (h, s, v) = this;
            double F(double n)
            {
                double k = (n + h * 6) % 6;
                return v - v * s * Math.Clamp(Math.Min(k, 4 - k), 0, 1);
            }
            return (F(5), F(3), F(1));
        }
    }
}
