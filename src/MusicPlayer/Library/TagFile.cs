namespace MusicPlayer.Library;

/// <summary>음악 파일의 태그를 읽는다.</summary>
public static class TagFile
{
    /// <summary>
    /// 파일을 연다. 앨범아트는 꺼내 볼 때 읽으므로 닫기 전에 꺼내야 한다.
    /// 제목이나 가사만 볼 때도 수 MB짜리 앨범아트를 읽으면, 그 메모리를 정리하느라 화면이 끊긴다.
    /// </summary>
    public static TagLib.File Open(string path) => TagLib.File.Create(path, TagLib.ReadStyle.Average | TagLib.ReadStyle.PictureLazy);
}
