using System.Buffers.Binary;

namespace MusicPlayer.Library;

/// <summary>
/// M4A에 든 ALAC의 형식. ALAC 설정 상자에서 읽는다.
/// TagLib이 읽는 칸은 65535Hz까지만 담을 수 있어 96kHz가 48kHz로, 192kHz가 0.001kHz로 적혀 있기도 하고, 비트 수는 TagLib이 알려 주지 않는다.
/// </summary>
public sealed record AlacFormat(int SampleRate, int Bits, int Channels)
{
    private const int SettingsSize = 36, LargestTable = 1 << 16;

    private static readonly string[] Boxes = ["moov", "trak", "mdia", "minf", "stbl", "stsd"];      // 설정이 든 상자까지 차례로 들어간다

    /// <summary>파일에서 읽는다. ALAC 설정이 없으면 null.</summary>
    public static AlacFormat? Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Find(file, 0, file.Length, 0);
    }

    private static AlacFormat? Find(FileStream file, long at, long end, int depth)
    {
        Span<byte> head = stackalloc byte[16];
        while (at + 8 <= end)
        {
            file.Position = at;
            int read = file.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
            if (read < 8) break;
            long size = BinaryPrimitives.ReadUInt32BigEndian(head);
            int start = 8;
            if (size == 0) size = end - at;         // 끝까지
            else if (size == 1 && read == head.Length) (size, start) = (BinaryPrimitives.ReadInt64BigEndian(head[8..]), 16);
            if (size < start || size > end - at) break;

            if (System.Text.Encoding.ASCII.GetString(head[4..8]) == Boxes[depth]
                && (depth < Boxes.Length - 1 ? Find(file, at + start, at + size, depth + 1) : ReadTable(file, at + start, size - start)) is { } found) return found;
            at += size;
        }
        return null;
    }

    private static AlacFormat? ReadTable(FileStream file, long at, long size)
    {
        if (size > LargestTable) return null;
        var bytes = new byte[size];
        file.Position = at;
        file.ReadExactly(bytes);
        // 소리의 종류도, 그 안의 설정 상자도 이름이 alac이다. 사이에 든 것의 크기가 버전마다 달라 이름으로 찾고, 앞에 적힌 크기로 가린다
        const int first = 16;       // 버전과 개수(8), 첫 소리의 크기와 이름(8)
        for (int i = first + 4; i + SettingsSize - 4 <= bytes.Length; i++)
        {
            if (!bytes.AsSpan(i, 4).SequenceEqual("alac"u8)) continue;
            uint own = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(i - 4));
            if (own < SettingsSize || own > bytes.Length - (i - 4)) continue;
            var settings = bytes.AsSpan(i + 8);     // 이름과 버전 다음
            int rate = BinaryPrimitives.ReadInt32BigEndian(settings[20..]);
            if (rate > 0) return new(rate, settings[5], settings[9]);
        }
        return null;
    }
}
