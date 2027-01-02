using Microsoft.VisualStudio.TestTools.UnitTesting;
using MusicPlayer.Appearance;
using MusicPlayer.Controls;
using MusicPlayer.Playback;
using NAudio.Wave;

namespace MusicPlayer.Tests;

[TestClass]
public class VisualizerTests
{
    private const float Frame = 1 / 60f;
    private static readonly LightInk s_ink = new(new SpectrumLook(SpectrumPalettes.Get(0), true));

    // 정해 준 소리를 내는 곡. Playing을 끄면 멈춘 것과 같다
    private sealed class Sound : ISoundSource
    {
        private readonly Random _random = new(1);
        public bool Playing { get; set; } = true;
        public SoundLevel Left { get; set; } = new(0.2, 0.7);
        public SoundLevel Right { get; set; } = new(0.1, 0.5);

        public bool ReadSpectrum(float[] bars)
        {
            for (int i = 0; Playing && i < bars.Length; i++) bars[i] = _random.NextSingle();
            return Playing;
        }

        public bool ReadWave(float[] left, float[] right)
        {
            for (int i = 0; Playing && i < left.Length; i++) (left[i], right[i]) = (0.5f * MathF.Sin(i * 0.05f), 0.3f * MathF.Sin(i * 0.05f + 1));
            return Playing;
        }

        public (SoundLevel Left, SoundLevel Right)? ReadMeter() => Playing ? (Left, Right) : null;
    }

    private static (LightCanvas Canvas, uint[] Pixels) Paper(float width, float height, float scale)
    {
        int columns = (int)MathF.Ceiling(width * scale), rows = (int)MathF.Ceiling(height * scale);
        var pixels = new uint[columns * rows];
        var canvas = new LightCanvas();
        canvas.Use(pixels, columns, rows, scale);
        return (canvas, pixels);
    }

    private static NeedlePainter Settled(double left, double right, double leftPeak = 0, double rightPeak = 0)
    {
        var painter = new NeedlePainter();
        painter.Resize(620, 94, true);
        var sound = new Sound { Left = new(left, leftPeak), Right = new(right, rightPeak) };
        for (int i = 0; i < 120; i++) painter.Step(sound, Frame);
        return painter;
    }

    private static double Size(double db) => Math.Pow(10, db / 20);

    [TestMethod, Feature("화면-4")]
    public void 앞뒤로_넘기면_모두_한_번씩_나오고_처음으로_돌아온다()
    {
        foreach (int step in new[] { 1, -1 })
        {
            var seen = new List<int>();
            int id = Visualizers.Spectrum;
            do seen.Add(id = Visualizers.Beside(id, step).Id); while (id != Visualizers.Spectrum && seen.Count < 100);
            int[] order = [.. Visualizers.All.Select(v => v.Id)];
            CollectionAssert.AreEqual(step > 0 ? [.. order[1..], order[0]] : order.Reverse().ToArray(), seen);
        }
        Assert.AreEqual(Visualizers.All[1].Id, Visualizers.Beside(999, 1).Id);
    }

    [TestMethod, Feature("화면-4")]
    public void 아날로그_미터_바늘은_잰_크기가_적힌_눈금을_가리킨다()
    {
        foreach (int db in new[] { -40, -20, -10, -6, -3, 0 })
        {
            // 숫자가 적힌 자리와, 실제로 그려진 바늘 끝의 자리를 견준다
            var painter = Settled(Size(db), 0);
            var label = painter.Labels.First(l => l.Text == (db == 0 ? "0" : $"\u2212{-db}"));
            var (canvas, pixels) = Paper(620, 94, 2);
            painter.Draw(canvas, s_ink);
            // 바늘의 두 곳을 찾아 이은 선이 숫자의 가운데를 지나야 한다
            float Needle(float y)
            {
                int line = (int)(y * 2) * canvas.Columns;
                return canvas.X(Enumerable.Range(0, 620).MaxBy(x => (pixels[line + x] & 255) + (pixels[line + x] >> 8 & 255) + (pixels[line + x] >> 16 & 255)));
            }
            float near = Needle(label.Y + 16), far = Needle(label.Y + 32);
            Assert.AreEqual(label.X, near + (near - far), 2, $"{db}dB");
            Assert.AreEqual(NeedlePainter.Place(Size(db)), painter.Needles.Left, 0.001, $"{db}dB");
            Assert.AreEqual(0, painter.Needles.Right, 0.001);
        }
    }

    [TestMethod, Feature("화면-4")]
    public void 아날로그_미터_눈금은_오른쪽_끝이_0dB이고_무엇도_넘어가지_않는다()
    {
        var shown = Settled(0, 0).Labels.Where(l => l.Text.Any(char.IsDigit)).ToList();
        Assert.IsFalse(shown.Exists(l => l.Text.Contains('+')));
        foreach (var side in new[] { shown.Where(l => l.X < 310), shown.Where(l => l.X > 310) }) Assert.AreEqual("0", side.MaxBy(l => l.X).Text);
        // 압축을 풀면 1을 넘는 곡도 있다
        var over = Settled(1.3, 1, 1.5, 1);
        foreach (float at in new[] { over.Needles.Left, over.Needles.Right, over.Marks.Left, over.Marks.Right }) Assert.IsTrue(at is > 0.999f and <= 1, $"{at}");
    }

    [TestMethod, Feature("화면-4")]
    public void 아날로그_미터_바늘은_빠르게_다가가되_잰_값을_지나치지_않는다()
    {
        foreach (float frame in new[] { 1 / 144f, 1 / 60f, 0.1f })
        {
            var painter = new NeedlePainter();
            painter.Resize(620, 94, true);
            var sound = new Sound { Left = new(Size(-10), 1) };
            float want = NeedlePainter.Place(Size(-10)), highest = 0;
            for (float t = 0; t < 1; t += frame)
            {
                painter.Step(sound, frame);
                highest = Math.Max(highest, painter.Needles.Left);
                if (t > 0.35f) Assert.AreEqual(want, painter.Needles.Left, want * 0.02, $"{t:0.00}초");
            }
            Assert.IsTrue(highest <= want + 1e-4, $"{highest} > {want}");
        }
    }

    [TestMethod, Feature("화면-4")]
    public void 아날로그_미터의_눈금은_곡이_주로_머무는_크기를_넓게_편다()
    {
        Assert.AreEqual(0, NeedlePainter.Place(0));
        Assert.AreEqual(1, NeedlePainter.Place(1), 1e-6);
        Assert.AreEqual(1, NeedlePainter.Place(2), 1e-6, "0dB를 넘어감");
        Assert.AreEqual(0.84, NeedlePainter.Place(Size(-6)), 0.005);
        for (int db = -60; db < 0; db++) Assert.IsTrue(NeedlePainter.Place(Size(db + 1)) > NeedlePainter.Place(Size(db)), $"{db}dB");
    }

    [TestMethod, Feature("화면-4")]
    public void 아날로그_미터의_가장_큰_샘플_표시는_튀지_않고_올라가_머문다()
    {
        var painter = new NeedlePainter();
        painter.Resize(620, 94, true);
        var sound = new Sound { Left = new(0, Size(-30)) };
        for (int i = 0; i < 60; i++) painter.Step(sound, Frame);
        // 한 번만 크게 튀고 바로 조용해진다
        sound.Left = new(0, Size(-3));
        float before = painter.Marks.Left, want = NeedlePainter.Place(Size(-3));
        for (int i = 0; i < 60; i++)
        {
            painter.Step(sound, Frame);
            sound.Left = new(0, Size(-30));
            float now = painter.Marks.Left;
            Assert.IsTrue(now >= before - 1e-5 && now - before < 0.16 && now <= want + 1e-4, $"{i}: {before} -> {now}");
            before = now;
        }
        Assert.AreEqual(want, before, 0.005, "머무는 동안 실제 값을 가리키지 않음");
    }

    [TestMethod, Feature("소리-8")]
    public Task 재생하는_소리의_실제_크기를_잰다() => Ui.Run(async () =>
    {
        Wait.NeedsDevice();
        // 왼쪽은 가장 큰 샘플이 -6dB, 오른쪽은 -20dB인 사인파. 사인파의 평균 크기는 가장 큰 샘플보다 3.01dB 작다
        string path = new TempFolder()["tone.wav"];
        using (var file = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(48000, 2)))
            for (int i = 0; i < 48000 * 4; i++)
            {
                float sine = (float)Math.Sin(2 * Math.PI * 997 * i / 48000);
                file.WriteSample((float)Size(-6) * sine);
                file.WriteSample((float)Size(-20) * sine);
            }
        using var engine = await AudioEngine.OpenAsync(path, default, Task.CompletedTask, default);
        engine.Volume = 0;      // 재는 것은 음량을 적용하기 전의 소리다
        engine.Play(false);
        await Wait.Until(() => engine.Position > TimeSpan.FromSeconds(0.5), "재생");
        engine.ReadMeter();
        for (int i = 0; i < 10; i++)
        {
            await Task.Delay(40);
            var (left, right) = engine.ReadMeter();
            Assert.AreEqual(-9.01, SoundLevel.Db(left.Average), 0.05);
            Assert.AreEqual(-23.01, SoundLevel.Db(right.Average), 0.05);
            Assert.AreEqual(-6, SoundLevel.Db(left.Peak), 0.05);
            Assert.AreEqual(-20, SoundLevel.Db(right.Peak), 0.05);
        }
        float[] l = new float[3000], r = new float[3000];
        engine.ReadWave(l, r);
        Assert.AreEqual(Size(-6), l.Max(), 0.005);
        Assert.AreEqual(Size(-20), r.Max(), 0.005);
    });

    [TestMethod, Feature("화면-4")]
    public void 모든_시각화가_어떤_크기에서도_그려지고_멈추면_쉰다()
    {
        foreach (var visualizer in Visualizers.All)
        {
            if (visualizer.Painter is null) continue;
            foreach (bool full in new[] { true, false })
                foreach (var (width, height, scale) in new[] { (620f, 94f, 1f), (620, 94, 2), (301.3f, 58, 1.25f), (60, 20, 1), (1900, 94, 1.5f) })
                {
                    string what = $"{visualizer.Name()} {width}x{height} {scale}배 {full}";
                    var painter = visualizer.Painter();
                    painter.Resize(width, height, full);
                    var (canvas, pixels) = Paper(width, height, Math.Min(scale, painter.MaxScale));
                    var sound = new Sound();
                    for (int i = 0; i < 40; i++)
                    {
                        Assert.IsTrue(painter.Step(sound, Frame), what);
                        canvas.Clear();
                        painter.Draw(canvas, s_ink);
                    }
                    Assert.IsTrue(pixels.Count(p => p >> 24 > 40) > pixels.Length / 200, $"{what}: 아무것도 그리지 않음");
                    // 색에는 불투명도가 곱해져 있어야 한다. 더 크면 화면에서 엉뚱한 색이 된다
                    Assert.IsTrue(pixels.All(p => (p & 255) <= (p >> 24) + 3 && (p >> 8 & 255) <= (p >> 24) + 3 && (p >> 16 & 255) <= (p >> 24) + 3), $"{what}: 색이 불투명도보다 진함");
                    sound.Playing = false;
                    int frames = 0;
                    while (painter.Step(sound, Frame)) Assert.IsTrue(++frames < 200, $"{what}: 멈춰도 쉬지 않음");
                }
        }
    }
}
