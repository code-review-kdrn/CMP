namespace MusicPlayer.Library;

/// <summary>목록에는 있지만 파일이 없는 곡을 찾는다.</summary>
public static class MissingFiles
{
    /// <summary>파일이 없는 곡들. 느릴 수 있으므로 UI 스레드에서 부르지 않는다.</summary>
    public static List<Track> Find(IEnumerable<Track> tracks)
    {
        // 드라이브나 네트워크 폴더가 통째로 없으면 곡마다 응답을 기다리지 않게 한 번만 확인한다
        var roots = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        return [.. tracks.Where(t => !RootExists(t.FilePath) || !File.Exists(t.FilePath))];

        bool RootExists(string path)
        {
            if (Path.GetPathRoot(path) is not { Length: > 0 } root) return true;
            if (!roots.TryGetValue(root, out bool exists)) roots[root] = exists = Directory.Exists(root);
            return exists;
        }
    }
}
