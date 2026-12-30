using MusicPlayer.Playback;
using NAudio.Wave;

namespace MusicPlayer.Library;

/// <summary>파일을 재생할 때처럼 열어, 소리가 나는 파일인지와 길이를 알아낸다. 태그로는 알 수 없을 때 쓴다.</summary>
public static class SoundFile
{
    /// <summary>재생할 때(<see cref="AudioEngine"/>)와 같은 방법으로 연다. 그래야 여기서 열리는 파일은 재생도 된다. 열 수 없으면 오류가 난다.</summary>
    public static WaveStream Open(string path) =>
        OggStream.IsOgg(path) ? OggStream.Open(path)
        : AdtsStream.IsAac(path) && AdtsStream.Open(path) is { } aac ? aac
        : FlacStream.IsFlac(path) && FlacStream.Open(path) is { } flac ? flac
        : Mp3Stream.IsMp3(path) && Mp3Stream.Open(path) is { } mp3 ? mp3
        : new MediaFoundationReader(path, new() { RequestFloatOutput = true });

    /// <summary>소리의 길이. 재생할 수 없는 파일이면 null, 재생은 되지만 길이를 알 수 없으면 0.</summary>
    public static TimeSpan? Length(string path)
    {
        try
        {
            using var sound = Open(path);
            return sound.TotalTime;
        }
        catch (Exception) { return null; }      // 디코더마다 오류의 종류가 제각각이다
    }
}
