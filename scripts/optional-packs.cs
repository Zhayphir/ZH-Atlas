#:project ../src/ZHAtlas.Storage/ZHAtlas.Storage.csproj
#:property PublishAot=false

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using ZHAtlas.Core;
using ZHAtlas.Storage;

// Run from the repository root, with the reviewed source archive already on disk.
// Only the listed original Retina PNGs and the archive's notice are read.
if (args.Length is < 1 or > 2)
    throw new ArgumentException("Usage: dotnet run --file scripts/optional-packs.cs -- SOURCE.zip [OUTPUT]");
const string archiveHash = "5e0c41c70a4bf54fb7607520efda9a1d03a92082e258ec83c6f95c6730b27d85";
const string source = "https://opengameart.org/content/cartography-pack";
const string collection = "Kenney · Cartography Pack";
const string license = "CC0-1.0";
static string Digest(byte[] b) => Convert.ToHexStringLower(SHA256.HashData(b));
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}

using var input = File.OpenRead(args[0]);
Check(Convert.ToHexStringLower(SHA256.HashData(input)) == archiveHash, "Unexpected source SHA-256.");
input.Position = 0;
using var archive = new ZipArchive(input, ZipArchiveMode.Read);
byte[] Read(string entry)
{
    using var stream = (archive.GetEntry(entry) ?? throw new InvalidDataException(entry)).Open();
    using var memory = new MemoryStream();
    stream.CopyTo(memory);
    return memory.ToArray();
}

var packs = new Pack[]
{
    new("Chemins à l’encre", "Ink paths", "chemin, route, encre, path, road, ink",
    [
        new("pathStraight", "Chemin droit", "Straight path"),
        new("pathCorner", "Virage du chemin", "Path bend"),
        new("pathSplit", "Bifurcation en T", "T-junction"),
        new("pathCrossing", "Carrefour à quatre voies", "Four-way crossing"),
        new("pathEnd", "Place en bout de chemin", "Round dead end")
    ]),
    new("Flèches tactiques", "Tactical arrows", "flèche, tactique, itinéraire, arrow, tactical, route",
    [
        new("arrowHead", "Pointe de flèche", "Arrowhead"),
        new("arrowStraight", "Segment droit", "Straight segment"),
        new("arrowCorner", "Virage arrondi", "Rounded bend"),
        new("arrowCornerSquare", "Virage à angle droit", "Square bend"),
        new("arrowSplit", "Embranchement tactique", "Branch"),
        new("arrowCrossing", "Croisement tactique", "Crossing"),
        new("arrowEnd", "Terminaison en pointe", "Pointed end"),
        new("arrowSmall", "Flèche courte", "Short arrow")
    ])
};

var stamps = new HashSet<string>(StringComparer.Ordinal);
var output = Path.GetFullPath(args.Length > 1 ? args[1] : "optional-packs");
var files = new Dictionary<string, byte[]> { ["LICENSE-Kenney.txt"] = Read("License.txt") };
var entries = new List<object>();
var expected = new Dictionary<string, Map>();
var work = Directory.CreateTempSubdirectory("AtlasOptional-");
try
{
    var storePath = Path.Combine(work.FullName, "Plugins");
    var store = new PluginCatalog(storePath, [], false).Store;
    foreach (var pack in packs)
    {
        string filename = pack.Fr + ".zhpack";
        string path = Path.Combine(work.FullName, filename);
        var map = new Map();
        var items = new List<object>();
        foreach (var item in pack.Items)
        {
            string src = "PNG/Retina/" + item.Key + ".png";
            byte[] bytes = Read(src);
            string hash = Digest(bytes);
            Check(stamps.Add(hash), $"Duplicate stamp {src}");
            string id = AtlasFile.Add(map, bytes, item.Fr);
            map.Catalog[id] = new("Kenney", license, collection, $"{pack.Tags}, {item.En}, {item.Key}", Width: 128);
            items.Add(new
            {
                id, nameFr = item.Fr, nameEn = item.En, author = "Kenney", collection, source, sourceEntry = src,
                sha256 = hash, license, redistributionAllowed = true, commercialUseAllowed = true, attributionRequired = false,
                width = 128, height = 128, anchorX = .5, anchorY = .5
            });
        }
        AtlasFile.SavePack(path, map, map.Assets.Keys);
        // Stable ZIP timestamps make the two artifacts reproducible on one SDK.
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
            foreach (var entry in zip.Entries)
                entry.LastWriteTime = new DateTimeOffset(2020, 6, 16, 0, 0, 0, TimeSpan.Zero);
        byte[] data = File.ReadAllBytes(path);
        files.Add(filename, data);
        var installed = store.InstallPack(path);
        Check(installed.Name == pack.Fr && installed.Assets.Count == pack.Items.Length, filename);
        Check(store.InstallPack(path).Id == installed.Id, "Duplicate installation");
        expected.Add(installed.Id, map);
        entries.Add(new
        {
            id = installed.Id, nameFr = pack.Fr, nameEn = pack.En, file = filename, sha256 = Digest(data),
            count = pack.Items.Length, assets = items
        });
        Console.WriteLine($"{filename}  {installed.Assets.Count}  {data.Length} B  {Digest(data)}");
    }

    var catalog = new PluginCatalog(storePath, [], false);
    Check(catalog.Packs.Count == packs.Length && catalog.Errors.Count == 0, "Plugin catalog reload failed.");
    foreach (var pack in catalog.Packs)
    {
        var map = expected[pack.Id];
        Check(pack.Stamps.Length == map.Assets.Count, "Incomplete plugin");
        foreach (var id in pack.Stamps)
        {
            var restored = catalog.Store.LoadAsset(pack.Id, id);
            Check(restored.Bytes.SequenceEqual(map.Assets[id]) && restored.Name == map.AssetNames[id] &&
                restored.Info == map.Catalog[id], $"Plugin mismatch {id}");
        }
        catalog.SetEnabled([pack], false);
        Check(!pack.Stamps.Any(catalog.Available), "Disable failed.");
        catalog.SetEnabled([pack], true);
        Check(pack.Stamps.All(catalog.Available), "Enable failed.");
    }
    foreach (var pack in catalog.Packs) Check(catalog.Store.Remove(pack.Id), "Removal failed.");
    catalog.Reload(false);
    Check(catalog.Packs.Count == 0 && catalog.Errors.Count == 0, "Removal incomplete.");
    Console.WriteLine("Verified install, reinstall, catalog reload, exact PNG and credit round trip, toggle and removal.");
}
finally
{
    work.Delete(true);
}

files.Add("catalog.json", JsonSerializer.SerializeToUtf8Bytes(new
{
    source, archive = "https://opengameart.org/sites/default/files/cartographypack.zip",
    archiveSha256 = archiveHash, license, licenseFile = "LICENSE-Kenney.txt", packs = entries
}, new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

Directory.CreateDirectory(output);
foreach (var (name, bytes) in files)
{
    string path = Path.Combine(output, name);
    if (File.Exists(path)) Check(File.ReadAllBytes(path).SequenceEqual(bytes), $"Different existing file {path}");
    else File.WriteAllBytes(path, bytes);
}

record Pack(string Fr, string En, string Tags, Stamp[] Items);
record Stamp(string Key, string Fr, string En);
