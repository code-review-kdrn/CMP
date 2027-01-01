using MusicPlayer.Localization;

namespace MusicPlayer.Library;

/// <summary>화면에 보여줄 파일 정보. 필요할 때 파일에서 읽는다.</summary>
/// <param name="Summary">재생 화면에 보여줄 짧은 정보 (MP3 · 320 kbps · 48 kHz). 언어와 상관없이 같다.</param>
public sealed record TrackInfo(string Format, string Quality, string Bitrate, string Size, string Summary)
{
    /// <summary>파일을 읽는다. 없거나 읽을 수 없으면 null.</summary>
    /// <param name="duration">곡의 길이 (<see cref="SongInfo.Duration"/>). TagLib이 길이를 어림하는 파일의 비트레이트를 구하는 데 쓴다.</param>
    public static TrackInfo? Read(string path, TimeSpan duration)
    {
        try
        {
            using var file = TagFile.Open(path);
            var sound = file.Properties;
            string extension = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            // 여러 가지 소리를 담을 수 있는 확장자는 무엇이 들었는지도 적는다
            string? codec = extension switch
            {
                "M4A" => sound.Description.Contains("alac", StringComparison.OrdinalIgnoreCase) ? "ALAC" : "AAC",
                "OGG" => sound.Description.Contains("Opus", StringComparison.OrdinalIgnoreCase) ? "Opus" : "Vorbis",
                _ => null,
            };
            bool lossless = extension is "FLAC" or "WAV" || codec == "ALAC" || sound.Description.Contains("Lossless", StringComparison.OrdinalIgnoreCase);

            var (sampleRate, bits, channels) = codec == "ALAC" && AlacFormat.Read(path) is { } alac ? alac : new(sound.AudioSampleRate, sound.BitsPerSample, sound.AudioChannels);
            if (codec == "AAC") sampleRate = HighAacRate(sound) ?? sampleRate;
            string? rate = sampleRate > 0 ? $"{sampleRate / 1000.0:0.###} kHz" : null;
            var quality = new List<string> { lossless ? Strings.Lossless : Strings.Lossy };
            if (rate is not null) quality.Add(rate);
            if (lossless && bits > 0) quality.Add(Strings.Bits(bits));
            if (channels > 0) quality.Add(Channels(channels));

            long size = new FileInfo(path).Length;
            // TagLib이 아래 형식에서는 0이나 틀린 값을 주므로 앨범아트를 뺀 크기와 길이로 구한다
            bool isCounted = extension == "AAC" || duration > TimeSpan.Zero && (sound.Duration <= TimeSpan.Zero || extension == "MP3" && duration != sound.Duration);
            bool isOgg = extension is "OGG" or "OPUS";
            // OGG와 Opus에는 앨범아트가 base64로 들어 있어 3바이트가 4바이트를 차지한다
            long art = file.Tag.Pictures.Sum(p => isOgg ? (p.Data.Count + 2L) / 3 * 4 : p.Data.Count);
            double bitrate = isCounted || isOgg || sound.AudioBitrate <= 0
                ? (size - art) * 8 / 1000.0 / (isCounted ? duration : sound.Duration).TotalSeconds
                : sound.AudioBitrate;
            string? speed = double.IsFinite(bitrate) ? $"{bitrate:0} kbps" : null;
            // 무손실은 비트레이트보다 비트 수가 음질을 잘 알려 준다
            string? detail = lossless && bits > 0 ? $"{bits}bit" : speed;

            return new(
                codec is null ? extension : $"{extension} ({codec})",
                string.Join(" · ", quality),
                speed ?? Strings.Unknown,
                Megabytes(size),
                string.Join(" · ", new[] { codec ?? extension, detail, rate }.Where(part => part is not null)));
        }
        catch (Exception) { return ReadSound(path); }
    }

    // 태그를 읽을 수 없는 파일. 재생할 수 있으면 소리에서 알 수 있는 것만 적는다. 확장자와 내용이 다를 수 있어 무손실인지는 적지 않는다
    private static TrackInfo? ReadSound(string path)
    {
        try
        {
            using var sound = SoundFile.Open(path);
            string extension = Path.GetExtension(path).TrimStart('.').ToUpperInvariant(), rate = $"{sound.WaveFormat.SampleRate / 1000.0:0.###} kHz";
            long size = new FileInfo(path).Length;
            string? speed = sound.TotalTime > TimeSpan.Zero ? $"{size * 8 / 1000.0 / sound.TotalTime.TotalSeconds:0} kbps" : null;
            return new(
                extension,
                $"{rate} · {Channels(sound.WaveFormat.Channels)}",
                speed ?? Strings.Unknown,
                Megabytes(size),
                string.Join(" · ", new[] { extension, speed, rate }.Where(part => part is not null)));
        }
        catch (Exception) { return null; }
    }

    // M4A에서 TagLib이 읽는 칸은 65535Hz까지만 담을 수 있다. AAC에서 그보다 높은 것은 둘뿐이고, 디코더 설정에 번호로 적혀 있다. 둘 다 아니면 null
    private static int? HighAacRate(TagLib.Properties sound)
    {
        var settings = sound.Codecs.OfType<TagLib.Mpeg4.IsoAudioSampleEntry>().Where(c => c.HasChildren).SelectMany(c => c.Children)
            .OfType<TagLib.Mpeg4.AppleElementaryStreamDescriptor>().FirstOrDefault()?.DecoderConfig?.Data;
        if (settings is not [var first, var second, ..]) return null;
        int kind = first >> 3, rate = (first & 7) << 1 | second >> 7;
        if (kind is 5 or 29 && settings.Length > 2) rate = (second & 7) << 1 | settings[2] >> 7;       // HE-AAC. 뒤에 적힌 것이 풀었을 때의 값이다
        return rate switch { 0 => 96000, 1 => 88200, _ => null };
    }

    private static string Channels(int count) => count switch { 1 => Strings.Mono, 2 => Strings.Stereo, _ => Strings.Channels(count) };

    private static string Megabytes(long size) => $"{size / 1048576.0:0.0} MB";
}
