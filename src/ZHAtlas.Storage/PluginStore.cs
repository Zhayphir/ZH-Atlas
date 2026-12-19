using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ZHAtlas.Core;

namespace ZHAtlas.Storage;

public sealed record PluginEntry(string Id, string Name, AssetInfo Info);
public sealed record PluginPack(string Id, string Name, string Category, IReadOnlyList<PluginEntry> Assets);
public sealed record PluginAsset(string Id, string Name, AssetInfo Info, byte[] Bytes);
public sealed record PluginError(string File, string Message);
public sealed record PluginIndex(IReadOnlyList<PluginPack> Packs, IReadOnlyList<PluginError> Errors);

/// <summary>
/// Offline, data-only stamp library. A versioned JSON descriptor stores the credits
/// specific to each collection. The shared u-*.zhpack files contain one image each.
/// Names, categories and strings from archives are never interpreted as paths.
/// </summary>
public sealed class PluginStore
{
    const int Version = 1;
    const int MaxIndexBytes = 64 * 1024 * 1024;
    static readonly JsonSerializerOptions Json = new() { MaxDepth = 12 };
    sealed record Descriptor(int Version, PluginPack Pack);

    readonly string root;
    readonly object gate = new();
    // Opening many thumbnails from the same pack need not reparse its descriptor.
    // No image bytes, file handles, or project references are kept in this cache.
    sealed record Catalog(PluginPack Pack, long Length, DateTime Written, Dictionary<string, PluginEntry> ById);
    Catalog? last;

    // Defer disk access checks to List or the requested operation so a broken
    // private folder does not prevent the bundled catalog from opening.
    public PluginStore(string folder) => root = LocalPath(folder, inspect: false);

    static string LocalPath(string path, bool inspect = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        var volume = Path.GetPathRoot(full)!;
        if (full.StartsWith(@"\\", StringComparison.Ordinal) || full.AsSpan(volume.Length).Contains(':') ||
            new DriveInfo(volume).DriveType == DriveType.Network)
            throw new InvalidDataException("A local file or folder is required.");
        if (inspect) CheckParents(full);
        return full;
    }

    static void CheckParents(string file)
    {
        var parents = new Stack<string>();
        for (string? part = file; part != null; part = Path.GetDirectoryName(part)) parents.Push(part);
        foreach (var part in parents) RejectLink(part);
    }

    static void RejectLink(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked plugin files and directories are not supported.");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    static bool IsId(string? id, char type) => id is { Length: 66 } && id[0] == type && id[1] == '-' &&
        id.AsSpan(2).IndexOfAnyExcept("0123456789abcdef") < 0;

    string Location(string id, char type)
    {
        if (!IsId(id, type)) throw new InvalidDataException("Invalid plugin identifier.");
        string path = Path.Combine(root, id + (type == 'p' ? ".json" : ".zhpack"));
        RejectLink(path);
        return path;
    }

    static string PackId(IEnumerable<string> ids)
    {
        // All source IDs are exactly 66 ASCII characters. A file's name, order
        // and original location have no effect on the key.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> bytes = stackalloc byte[66];
        foreach (string id in ids.Order(StringComparer.Ordinal))
        {
            if (!IsId(id, 'u')) throw new InvalidDataException("Invalid image identifier.");
            Encoding.ASCII.GetBytes(id, bytes);
            hash.AppendData(bytes);
        }
        return "p-" + Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    static string Label(string? text, bool required)
    {
        if (text == null || text.Length > 512 || text.Any(char.IsControl) ||
            (required && string.IsNullOrWhiteSpace(text)))
            throw new InvalidDataException("Invalid plugin name or category.");
        return text.Trim();
    }

    static bool Valid(AssetInfo? info) =>
        info != null && info.Author is { Length: <= 512 } && info.License is { Length: <= 1024 } &&
        info.Collection is { Length: <= 512 } && info.Tags is { Length: <= 1024 } &&
        info.Width is >= 1 and <= 1000 && info.AnchorX is >= 0 and <= 1 && info.AnchorY is >= 0 and <= 1;

    static bool DataError(Exception e) => e is InvalidDataException or JsonException or IOException or
        UnauthorizedAccessException or NotSupportedException or ArgumentException or OverflowException;

    Catalog Read(string id, bool reuse = false)
    {
        var file = new FileInfo(Location(id, 'p'));
        if (file.Length is <= 0 or > MaxIndexBytes) throw new InvalidDataException("Invalid plugin descriptor size.");
        if (reuse && last is { } cached && cached.Pack.Id == id && cached.Length == file.Length &&
            cached.Written == file.LastWriteTimeUtc) return cached;
        using var input = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var record = JsonSerializer.Deserialize<Descriptor>(input, Json);
        if (record is { Version: > Version }) throw new NotSupportedException("Unsupported plugin descriptor version.");
        if (record?.Version != Version || record.Pack is not { Assets.Count: > 0 } pack || pack.Id != id)
            throw new InvalidDataException("Invalid plugin descriptor or version.");
        var assets = new Dictionary<string, PluginEntry>(StringComparer.Ordinal);
        foreach (var entry in pack.Assets)
        {
            if (entry == null || !IsId(entry.Id, 'u') || entry.Name is not { Length: > 0 and <= 512 } ||
                !Valid(entry.Info) || !assets.TryAdd(entry.Id, entry))
                throw new InvalidDataException("Invalid plugin asset metadata.");
        }
        if (PackId(assets.Keys) != id) throw new InvalidDataException("Invalid plugin content identifier.");
        pack = pack with
        {
            Name = Label(pack.Name, true),
            Category = Label(pack.Category, false),
            Assets = Array.AsReadOnly(pack.Assets.ToArray())
        };
        var catalog = new Catalog(pack, file.Length, file.LastWriteTimeUtc, assets);
        if (reuse) last = catalog;
        return catalog;
    }

    public PluginIndex List()
    {
        lock (gate)
        {
            last = null;
            List<PluginPack> packs = [];
            List<PluginError> errors = [];
            try
            {
                CheckParents(root);
                if (File.Exists(root)) throw new IOException("The plugin location is not a directory.");
                if (!Directory.Exists(root)) return new([], []);
                foreach (var file in Directory.EnumerateFiles(root, "p-*.json", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        var pack = Read(Path.GetFileNameWithoutExtension(file)).Pack;
                        packs.Add(pack);
                        // Missing objects should be reported without blocking the
                        // intact members of a partially damaged collection.
                        var missing = pack.Assets.Count(a => !File.Exists(Location(a.Id, 'u')));
                        if (missing > 0) errors.Add(new(Path.GetFileName(file), $"{missing} missing image(s)."));
                    }
                    catch (Exception e) when (DataError(e)) { errors.Add(new(Path.GetFileName(file), e.Message)); }
                }
            }
            catch (Exception e) when (DataError(e)) { errors.Add(new(root, e.Message)); }
            return new(packs.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(p => p.Id, StringComparer.Ordinal).ToArray(), errors);
        }
    }

    static byte[] ReadImage(string file, string id)
    {
        var image = new Map();
        if (AtlasFile.LoadPack(file, image) != 1 || !image.Assets.TryGetValue(id, out var bytes))
            throw new InvalidDataException("Unexpected image in plugin store.");
        return bytes;
    }

    public PluginAsset LoadAsset(string packId, string assetId)
    {
        lock (gate)
        {
            CheckParents(root);
            var catalog = Read(packId, reuse: true);
            if (!IsId(assetId, 'u') || !catalog.ById.TryGetValue(assetId, out var entry))
                throw new InvalidDataException("This image is not part of the selected plugin.");
            var bytes = ReadImage(Location(assetId, 'u'), assetId);
            return new(entry.Id, entry.Name, entry.Info, bytes);
        }
    }

    // Editors in separate processes can read independently. Only one writer may
    // install, rename or prune shared objects at a time.
    FileStream Writer()
    {
        CheckParents(root);
        Directory.CreateDirectory(root);
        last = null;
        var path = Path.Combine(root, ".plugin-store.lock");
        RejectLink(path);
        return new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    void Publish(PluginPack pack)
    {
        string target = Location(pack.Id, 'p');
        string temp = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, new Descriptor(Version, pack), Json);
                if (output.Length > MaxIndexBytes) throw new InvalidDataException("Plugin descriptor exceeds the file budget.");
                output.Flush(true);
            }
            File.Move(temp, target, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    void StoreImage(string id, byte[] bytes, List<string> added)
    {
        string target = Location(id, 'u');
        bool exists = File.Exists(target);
        if (exists)
        {
            try { ReadImage(target, id); return; }
            catch (Exception e) when (e is InvalidDataException or JsonException or EndOfStreamException)
            {
                // A validated local reinstallation can repair a corrupt cached
                // object. Keep the old file in place until the new copy is ready.
            }
        }
        var image = new Map { Assets = { [id] = bytes }, AssetNames = { [id] = id } };
        string temp = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            AtlasFile.SavePack(temp, image);
            File.Move(temp, target, overwrite: exists);
            if (!exists) added.Add(target);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    PluginPack Install(IEnumerable<Map> sources, string name, string category)
    {
        name = Label(name, true);
        category = Label(category, false);
        lock (gate)
        {
            using var writer = Writer();
            var added = new List<string>();
            var entries = new Dictionary<string, PluginEntry>(StringComparer.Ordinal);
            try
            {
                foreach (var source in sources)
                    foreach (var (id, bytes) in source.Assets)
                    {
                        if (entries.ContainsKey(id)) continue;
                        StoreImage(id, bytes, added);
                        entries.Add(id, new PluginEntry(id, source.AssetNames[id], source.Catalog.GetValueOrDefault(id) ?? new()));
                    }
                if (entries.Count == 0) throw new InvalidDataException("Empty plugin.");
                var key = PackId(entries.Keys);
                if (File.Exists(Location(key, 'p')))
                {
                    try { return Read(key).Pack; } // Keep the user's local edits.
                    catch (Exception e) when (e is InvalidDataException or JsonException)
                    {
                        // Rebuild a broken descriptor from the validated source.
                        // Never overwrite an unsupported, newer format.
                    }
                }
                var pack = new PluginPack(key, name, category, Array.AsReadOnly(entries.Values.ToArray()));
                Publish(pack);
                return pack;
            }
            catch
            {
                // Only remove files created by this transaction. No source path
                // or previously installed object is ever a rollback candidate.
                foreach (var path in added) File.Delete(path);
                throw;
            }
        }
    }

    public PluginPack InstallPack(string file, string? name = null, string? category = null)
    {
        var path = LocalPath(file);
        if (!path.EndsWith(".zhpack", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("ZH pack expected.");
        var source = new Map();
        AtlasFile.LoadPack(path, source);
        return Install([source], name ?? Path.GetFileNameWithoutExtension(path), category ?? "");
    }

    public PluginPack InstallImages(IEnumerable<string> files, string name, string category = "")
    {
        // Read and validate one standalone input at a time, without constructing
        // a temporary project containing the entire library.
        static IEnumerable<Map> Sources(IEnumerable<string> files)
        {
            foreach (var file in files)
            {
                var path = LocalPath(file);
                if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".svg"))
                    throw new InvalidDataException("PNG, JPEG, WebP or SVG expected.");
                var source = new Map();
                AtlasFile.Import(source, path);
                yield return source;
            }
        }
        return Install(Sources(files), name, category);
    }

    public PluginPack Update(string packId, string name, string category)
    {
        lock (gate)
        {
            using var writer = Writer();
            var pack = Read(packId).Pack with { Name = Label(name, true), Category = Label(category, false) };
            Publish(pack);
            return pack;
        }
    }

    public bool Remove(string packId)
    {
        lock (gate)
        {
            using var writer = Writer();
            var path = Location(packId, 'p');
            if (!File.Exists(path)) return false;
            var removed = Read(packId).Pack;
            var index = List();
            File.Delete(path);
            // If any descriptor is damaged, preserve the objects until it is
            // known which packs still depend on them.
            if (index.Errors.Count == 0)
            {
                var shared = index.Packs.Where(p => p.Id != packId).SelectMany(p => p.Assets).Select(e => e.Id).ToHashSet();
                foreach (var asset in removed.Assets)
                    if (!shared.Contains(asset.Id)) File.Delete(Location(asset.Id, 'u'));
            }
            return true;
        }
    }
}
