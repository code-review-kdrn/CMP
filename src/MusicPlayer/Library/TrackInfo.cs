using MusicPlayer.Localization;

namespace MusicPlayer.Library;

/// <summary>화면에 보여줄 파일 정보. 필요할 때 파일에서 읽는다.</summary>
public sealed record TrackInfo(string Format, string Quality, string Bitrate, string Size)
{
    /// <summary>파일을 읽는다. 없거나 읽을 수 없으면 null.</summary>
    public static TrackInfo? Read(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path);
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

            var quality = new List<string> { lossless ? Strings.Lossless : Strings.Lossy };
            if (sound.AudioSampleRate > 0) quality.Add($"{sound.AudioSampleRate / 1000.0:0.###} kHz");
            if (lossless && sound.BitsPerSample > 0) quality.Add(Strings.Bits(sound.BitsPerSample));
            if (sound.AudioChannels > 0) quality.Add(sound.AudioChannels switch { 1 => Strings.Mono, 2 => Strings.Stereo, int n => Strings.Channels(n) });

            long size = new FileInfo(path).Length;
            // TagLib이 아래 형식에서는 0이나 틀린 값을 주므로 앨범아트를 뺀 크기와 길이로 구한다
            double bitrate = extension is "AAC" or "OGG" or "OPUS" || sound.AudioBitrate <= 0
                ? (size - file.Tag.Pictures.Sum(p => (long)p.Data.Count)) * 8 / 1000.0 / sound.Duration.TotalSeconds
                : sound.AudioBitrate;

            return new(
                codec is null ? extension : $"{extension} ({codec})",
                string.Join(" · ", quality),
                double.IsFinite(bitrate) ? $"{bitrate:0} kbps" : Strings.Unknown,
                $"{size / 1048576.0:0.0} MB");
        }
        catch (Exception) { return null; }
    }
}
