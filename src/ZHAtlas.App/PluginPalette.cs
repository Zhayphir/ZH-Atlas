using SkiaSharp;

namespace ZHAtlas.App;

sealed partial class Studio
{
    string pluginFolder = Path.Combine(Data, "Plugins");
    PluginCatalog? pluginCatalog;
    PluginCatalog Plugins => pluginCatalog ??= new(pluginFolder, BuiltInPacks.Read(Path.Combine(Root, "assets")), En);
    bool AvailableStamp(string id) => id.Length > 0 && Plugins.Available(id) && (Map.Assets.ContainsKey(id) || names.ContainsKey(id));

    void NormalizePalette()
    {
        bool Usable(string id) => Plugins.Available(id) && (!id.StartsWith("u-", StringComparison.Ordinal) || Map.Assets.ContainsKey(id));
        if (stamp.Length == 0 || !Usable(stamp))
            stamp = Plugins.Packs.Where(p => !p.Personal && Plugins.Enabled(p)).SelectMany(p => p.Stamps)
                .FirstOrDefault() ?? Map.AssetNames.Keys.FirstOrDefault(Usable) ?? "";
        if (!Usable(texture)) texture = MapRenderer.Textures.FirstOrDefault(Plugins.Available) ?? "";
        variants.RemoveWhere(id => !Usable(id));
    }

    bool StampReady()
    {
        EnsureNames();
        if (AvailableStamp(stamp)) return true;
        status.Text = L("Active un pack dans Plugins ou importe un tampon.", "Enable a pack in Plugins or import a stamp.");
        return false;
    }

    bool PaletteAllows(string id)
    {
        if (Plugins.Available(id)) return true;
        status.Text = L("Réactive ce pack dans Plugins pour utiliser la ressource.", "Re-enable this pack in Plugins to use the asset.");
        return false;
    }

    string BundledName(string id) => names.GetValueOrDefault(id) ?? TextureTitle(id);

    // A private image becomes portable when picked. Browsing and toggling never edit the map.
    void IncludeImage(string id, ResourcePack? source = null)
    {
        if (!Plugins.Available(id) || source != null && !Plugins.Enabled(source))
            throw new InvalidOperationException(L("Pack désactivé.", "Disabled pack."));
        if (Map.Assets.ContainsKey(id) || !id.StartsWith("u-", StringComparison.Ordinal)) return;
        source ??= Plugins.FindActive(id) ?? throw new InvalidDataException(id);
        var image = Plugins.Store.LoadAsset(source.Id, id);
        vm.Edit(() =>
        {
            AtlasFile.Add(Map, image.Bytes, image.Name);
            Map.Catalog[id] = image.Info;
        });
    }

    void ChoosePackAsset(ResourcePack source, string id, bool paint)
    {
        IncludeImage(id, source);
        if (paint)
        {
            texture = id; SetTool(Tool.Paint);
        }
        else
        {
            stamp = id; variants.Clear(); collection = source.Id;
            if (Map.Catalog.TryGetValue(id, out var info)) stampSize = info.Width;
            else if (adaptiveStamps) stampSize = SuggestedSize(id);
            SetTool(Tool.Stamp);
        }
    }

    IEnumerable<KeyValuePair<string, string>> PrivateImages()
    {
        var seen = new HashSet<string>();
        foreach (var entry in Map.AssetNames.OrderByDescending(p => Map.Catalog.GetValueOrDefault(p.Key)?.Favorite == true))
            if (Plugins.Available(entry.Key) && seen.Add(entry.Key)) yield return entry;
        foreach (var p in Plugins.Packs)
            if (p.Local != null && Plugins.Enabled(p))
                foreach (var image in p.Local.Assets)
                    if (seen.Add(image.Id)) yield return new(image.Id, image.Name);
    }

    static BitmapSource ImagePreview(byte[] bytes)
    {
        using var codec = SKCodec.Create(new MemoryStream(bytes, false));
        var info = codec.Info;
        var target = codec.GetScaledDimensions(Math.Min(1, 112f / Math.Max(info.Width, info.Height)));
        using var bmp = SKBitmap.Decode(bytes, new SKImageInfo(target.Width, target.Height));
        using var png = bmp.Encode(SKEncodedImageFormat.Png, 100);
        return Decode(png.ToArray(), Math.Clamp((int)(112.0 * info.Width / Math.Max(info.Width, info.Height)), 1, 112));
    }

    static BitmapSource DecodeBundled(string id)
    {
        if (!MapRenderer.Textures.Contains(id))
            return Decode(File.ReadAllBytes(Path.Combine(Library, id + ".png")), 112);
        using var bmp = MapRenderer.TexturePreview(id);
        using var png = bmp.Encode(SKEncodedImageFormat.Png, 100);
        return Decode(png.ToArray());
    }

    // Only frozen thumbnail bitmaps cross back from the workers. All cache
    // operations run on the WPF dispatcher, including eviction and invalidation.
    const int PreviewLimit = 512;
    readonly LinkedList<string> recentIcons = [];
    readonly Dictionary<string, LinkedListNode<string>> iconOrder = [];
    readonly SemaphoreSlim imageWorkers = new(2);
    readonly Dictionary<string, Task<BitmapSource>> pendingIcons = [];

    BitmapSource? CachedIcon(string id)
    {
        if (!previews.TryGetValue(id, out var bitmap)) return null;
        var node = iconOrder[id];
        recentIcons.Remove(node);
        recentIcons.AddLast(node);
        return bitmap;
    }

    BitmapSource RememberIcon(string id, BitmapSource bitmap)
    {
        // Opening another project may have purged private preview bitmaps.
        if (iconOrder.Remove(id, out var old)) recentIcons.Remove(old);
        if (recentIcons.Count >= PreviewLimit)
        {
            var oldest = recentIcons.First!.Value;
            recentIcons.RemoveFirst();
            iconOrder.Remove(oldest);
            previews.Remove(oldest);
        }
        iconOrder[id] = recentIcons.AddLast(id);
        return previews[id] = bitmap;
    }

    BitmapSource BundledPreview(string id) => CachedIcon(id) ?? RememberIcon(id, DecodeBundled(id));

    async Task<BitmapSource> DecodeIconAsync(string id, string? packId)
    {
        bool personal = id.StartsWith("u-", StringComparison.Ordinal);
        byte[]? bytes = personal && !home ? Map.Assets.GetValueOrDefault(id) : null;
        var store = personal ? Plugins.Store : null;
        await imageWorkers.WaitAsync();
        try
        {
            return await Task.Run(() => personal
                ? ImagePreview(bytes ?? store!.LoadAsset(packId ?? "", id).Bytes)
                : DecodeBundled(id));
        }
        finally { imageWorkers.Release(); }
    }

    async Task SupplyIcon(Image image, string id, string? owner)
    {
        if (CachedIcon(id) is { } cached) { image.Source = cached; return; }
        bool first = !pendingIcons.TryGetValue(id, out var pending);
        if (first) pendingIcons[id] = pending = DecodeIconAsync(id, owner);
        try
        {
            var result = await pending!;
            if (first && pendingIcons.GetValueOrDefault(id) == pending) RememberIcon(id, result);
            image.Source = result;
        }
        catch (Exception error)
        {
            image.Source = new DrawingImage(new GeometryDrawing(null, new Pen(Brush("#952D39"), 2), Geometry.Parse("M1 1L15 15M1 15L15 1")));
            image.ToolTip = error.Message;
        }
        finally
        {
            if (first && pendingIcons.GetValueOrDefault(id) == pending) pendingIcons.Remove(id);
        }
    }

    FrameworkElement AssetIcon(string id, double size)
    {
        if (!id.StartsWith("u-", StringComparison.Ordinal)) return Pic(BundledPreview(id), size, size);
        if (CachedIcon(id) is { } icon) return Pic(icon, size, size);
        var image = new Image { Width = size, Height = size };
        string? owner = Plugins.FindActive(id)?.Id;
        image.Loaded += async (_, _) =>
        {
            if (image.Source == null) await SupplyIcon(image, id, owner);
        };
        return image;
    }
}
