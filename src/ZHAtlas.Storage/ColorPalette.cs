using System.Text.Json;

namespace ZHAtlas.Storage;

/// <summary>Personal swatches, independent of the current map and its undo history.</summary>
public sealed class ColorPalette
{
    readonly string file;
    public IReadOnlyList<string> Colors { get; private set; }

    public ColorPalette(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        file = Path.GetFullPath(filePath);
        Colors = Read().AsReadOnly();
    }

    static string? Canonical(string? hex) =>
        hex is { Length: 7 } && hex[0] == '#' && hex.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0
            ? hex.ToUpperInvariant() : null;

    List<string> Read()
    {
        try
        {
            // A reader can finish its previous snapshot while another window replaces the file.
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var values = JsonSerializer.Deserialize<string?[]>(stream) ?? throw new InvalidDataException("Invalid color palette.");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            List<string> colors = [];
            foreach (string? value in values)
            {
                string color = Canonical(value) ?? throw new InvalidDataException("Invalid palette color. Expected #RRGGBB.");
                if (seen.Add(color)) colors.Add(color);
            }
            return colors;
        }
        catch (FileNotFoundException) { return []; }
        catch (DirectoryNotFoundException) { return []; }
        catch (JsonException ex) { throw new InvalidDataException("Invalid color palette.", ex); }
    }

    public bool Add(string hex) => Change(hex, add: true);
    public bool Remove(string hex) => Change(hex, add: false);

    FileStream Writer()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        // Keep the lock independent of the file being replaced. Only wait for a
        // transient Windows sharing violation, never for an access or disk error.
        const int sharingViolation = 32;
        for (int attempt = 0; ; attempt++)
        {
            try { return new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException e) when ((e.HResult & 0xffff) == sharingViolation && attempt < 40) { Thread.Sleep(10); }
        }
    }

    bool Change(string hex, bool add)
    {
        string color = Canonical(hex) ?? throw new ArgumentException("Expected #RRGGBB.", nameof(hex));
        using var guard = Writer();
        // Merge against the current disk contents, even when this window has an old snapshot.
        var next = Read();
        bool changed = add ? !next.Contains(color) : next.Remove(color);
        if (changed)
        {
            if (add) next.Add(color);
            string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(output, next);
                    output.Flush(true);
                }
                File.Move(temporary, file, overwrite: true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        Colors = next.AsReadOnly();
        return changed;
    }
}
