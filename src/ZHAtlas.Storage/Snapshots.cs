using ZHAtlas.Core;
namespace ZHAtlas.Storage;

public static class Snapshots
{
    public static string Folder(string project) => Path.GetFullPath(project) + ".versions";
    static string Check(string project)
    {
        var folder = Folder(project);
        if (Directory.Exists(folder) && File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Invalid versions folder.");
        return folder;
    }
    public static string[] List(string project)
    {
        string folder = Check(project);
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "*.zhatlas", SearchOption.TopDirectoryOnly)
            .Where(f => !File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint))
            .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
    }
    public static string Save(string project, string name, Map map, byte[] thumbnail)
    {
        if (!File.Exists(project)) throw new FileNotFoundException("Missing original project", project);
        name = name.Trim();
        if (name.Length is 0 or > 80 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "." or "..")
            throw new InvalidDataException("Invalid snapshot name.");
        string folder = Check(project);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"{DateTime.Now:yyyy-MM-dd HH-mm-ss-fff} {name} {Guid.NewGuid().ToString("N")[..6]}.zhatlas");
        AtlasFile.Save(path, map, thumbnail);
        return path;
    }
}
