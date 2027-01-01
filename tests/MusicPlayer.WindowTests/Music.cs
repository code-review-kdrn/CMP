using MusicPlayer.Tests;
using TagLib;

namespace MusicPlayer.WindowTests;

/// <summary>소리가 없는 곡. 음량을 올리는 시험에서도 조용하다. tone은 소리가 있는 곡이라 음량을 0으로 둘 때만 쓴다.</summary>
internal static class Music
{
    private const int Rate = 8000;

    public static string Silent(this TempFolder folder, string title, string? artist = "가수", int seconds = 60, string? lyrics = null, (byte R, byte G, byte B)? art = null, bool tone = false, int artSide = 64)
    {
        string path = folder[title + ".wav"];
        using (var file = new BinaryWriter(System.IO.File.Create(path)))
        {
            int size = Rate * seconds;
            file.Write("RIFF"u8); file.Write(36 + size); file.Write("WAVEfmt "u8); file.Write(16); file.Write((short)1); file.Write((short)1);
            file.Write(Rate); file.Write(Rate); file.Write((short)1); file.Write((short)8); file.Write("data"u8); file.Write(size);
            var sound = new byte[size];
            for (int i = 0; i < size; i++) sound[i] = tone ? (byte)(128 + 90 * Math.Sin(i * (0.1 + 0.6 * (i % Rate) / Rate))) : (byte)128;
            file.Write(sound);
        }
        using var tagged = TagLib.File.Create(path);
        tagged.Tag.Title = title;
        tagged.Tag.Performers = artist is null ? [] : [artist];
        tagged.Tag.Lyrics = lyrics;
        if (art is { } color) tagged.Tag.Pictures = [new Picture(new ByteVector(Picture(color, artSide)))];
        tagged.Save();
        return path;
    }

    /// <summary>제목이 이름인 곡 여러 개.</summary>
    public static string[] Silents(this TempFolder folder, string titles) => [.. titles.Split(' ').Select(t => folder.Silent(t))];

    private static byte[] Picture((byte R, byte G, byte B) color, int side)     // side는 4의 배수
    {
        var file = new byte[54 + side * side * 3];
        var write = new BinaryWriter(new MemoryStream(file));
        write.Write("BM"u8); write.Write(file.Length); write.Write(0); write.Write(54);
        write.Write(40); write.Write(side); write.Write(side); write.Write((short)1); write.Write((short)24); write.Write(new byte[24]);
        for (int i = 54; i < file.Length; i += 3) (file[i], file[i + 1], file[i + 2]) = (color.B, color.G, color.R);
        return file;
    }
}
