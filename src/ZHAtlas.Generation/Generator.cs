using ZHAtlas.Core;

namespace ZHAtlas.Generation;

/// <summary>Turns a seed into an ordinary editable project. No renderer or UI dependency.</summary>
public static class Generator
{
    public static Map Generate(string name, int width, int height, int seed = 42,
        int continents = 3, int landPercent = 45, int islands = 9, int forests = 60,
        int cities = 8, int kingdoms = 3, int temperature = 50, int humidity = 50,
        int seaLevel = 50, int relief = 50, bool worldbuilding = true, int erosion = 0)
    {
        return Build(name, width, height, seed, continents, landPercent, islands, forests,
            cities, kingdoms, temperature, humidity, seaLevel, relief, false, worldbuilding && kingdoms > 0, erosion);
    }

    public static Map Descordia(int width = 2400, int height = 1600) =>
        Build("Descordia", width, height, 42, 3, 43, 20, 77, 12, 4, 50, 50, 50, 76, true);

    static Map Build(string name, int width, int height, int seed, int continents, int landPercent,
        int islands, int forests, int cities, int kingdoms, int temperature, int humidity,
        int seaLevel, int relief, bool demo, bool worldbuilding = false, int erosion = 0)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 256) throw new ArgumentException("Invalid map name.", nameof(name));
        Require(width, 64, 16384);
        Require(height, 64, 16384);
        Require(continents, 1, 64);
        Require(islands, 0, 1024);
        Require(cities, 0, 500);
        Require(kingdoms, 0, 100);
        Require(landPercent, 0, 100);
        Require(forests, 0, 100);
        Require(temperature, 0, 100);
        Require(humidity, 0, 100);
        Require(seaLevel, 0, 100);
        Require(relief, 0, 100);
        Require(erosion, 0, 100);

        var map = new Map
        {
            Name = name,
            Seed = seed,
            Width = width,
            Height = height,
            Layers = [],
            Cell = Math.Max(8, width / 24f),
            UnitsPerCell = 100,
            Vignette = demo ? .43f : .15f,
            Sepia = demo ? .12f : 0
        };
        var random = new Random(seed ^ 0x71f84);
        float unit = Math.Min(width / 2400f, height / 1600f);
        int target = Math.Clamp(landPercent + 50 - seaLevel, 0, 100);
        var field = new Geography(map, continents, islands, target, temperature, humidity, relief, demo, erosion);
        Layer Layer(string title, bool sort = false)
        {
            Layer layer = new() { Name = title, SortY = sort };
            map.Layers.Add(layer);
            return layer;
        }
        var terrain = Layer("Terrain");
        int climateIndex = map.Layers.Count;
        var climate = Layer("Biomes");
        var streams = Layer("Fleuves");
        var borders = Layer("Frontières");
        var roads = Layer("Routes");
        var nature = Layer("Relief et végétation", true);
        var towns = Layer("Cités", true);
        var labels = Layer("Toponymie");
        var ornaments = Layer("Ornements");

        foreach (var (points, hole) in field.Contours())
            terrain.Items.Add(new()
            {
                Kind = hole ? Kind.Water : Kind.Land,
                Points = points,
                Size = 0,
                Roughness = .24f * Math.Min(1, unit)
            });

        void Biome(string texture, float intensity, Func<int, bool> test)
        {
            foreach (var (polygon, hole) in field.Contours(test))
                if (!hole) climate.Items.Add(new()
                {
                    Kind = Kind.Paint,
                    Asset = texture,
                    Points = polygon,
                    Clip = Clip.Land,
                    Size = 0,
                    Opacity = intensity,
                    Roughness = .12f
                });
        }
        Biome("sand", .45f, i => field.Inland(i) < 3 && field.Temperature(i) > .53f);
        Biome("desert", .76f, i => field.Temperature(i) > .56f && field.Moisture(i) < .42f);
        Biome("forest", .55f, i => field.Moisture(i) > .58f && field.Temperature(i) > .22f);
        Biome("jungle", .6f, i => field.Temperature(i) > .7f && field.Moisture(i) > .66f);
        Biome("rock", .35f, i => field.Height(i) > 1.24f && relief > 0);
        Biome("snow", .86f, i => field.Temperature(i) < .23f);

        List<int> sources = [];
        foreach (int i in field.LandCells.OrderByDescending(field.Height))
        {
            if (sources.Count >= continents * 2 + 2) break;
            if (field.Inland(i) < 10 || sources.Any(j => field.Position(i).Distance(field.Position(j)) < 310 * unit)) continue;
            sources.Add(i);
            streams.Items.Add(Path(Kind.River, field.River(i), 6 * unit, "#478AA2"));
        }

        // Each label and its symbol reserve a rectangle so a forest brush cannot bury a town.
        List<(Pt Center, float Width, float Height)> occupied = [];
        bool Fits(Pt p, float w, float h) =>
            p.X > w / 2 && p.X + w / 2 < width && p.Y > h / 2 && p.Y + h / 2 < height &&
            !occupied.Any(box => Math.Abs(p.X - box.Center.X) < (w + box.Width) / 2 &&
                                 Math.Abs(p.Y - box.Center.Y) < (h + box.Height) / 2);

        if (demo)
        {
            Pt title = new(width * .18f, height * .087f);
            labels.Items.Add(Label(title, "DESCORDIA", 90 * unit, true));
            labels.Items.Add(Label(title + new Pt(0, 78 * unit), "L E S   T E R R E S   B R I S É E S", 30 * unit, false)
                with
            { Color = "#F7DCAC", Outline = false });
            occupied.Add((title, 760 * unit, 242 * unit));
            Pt compass = new(.104f * width, .87f * height);
            ornaments.Items.Add(Stamp(compass, "zh-compass", 256 * unit));
            occupied.Add((compass, 290 * unit, 290 * unit));
        }

        List<int> seats = [];
        HashSet<int> network = [];
        var candidates = field.LandCells.Where(i => field.Inland(i) >= 4).ToArray();
        var names = new Names(seed, demo);
        for (int n = 0; n < Math.Max(kingdoms, cities) && candidates.Length > 0; ++n)
        {
            bool capital = n < kingdoms;
            float size = (capital ? 114 : n % 3 == 0 ? 89 : 66) * unit;
            float font = (capital ? 36 : 30) * unit;
            var nameOfPlace = names.Next(capital);
            float boxWidth = Math.Max(size, font * nameOfPlace.Length * .7f) + 18 * unit;
            int site = -1;
            float best = -1;
            for (int attempt = 0; attempt < 100; ++attempt)
            {
                int i = candidates[random.Next(candidates.Length)];
                Pt p = field.Position(i);
                if (!Fits(p + new Pt(0, font * .6f), boxWidth, size + 2 * font)) continue;
                float separation = seats.Count == 0 ? field.Inland(i) :
                    seats.Min(j => p.Distance(field.Position(j))) / unit;
                float score = separation + (capital ? 3 : -2) * field.Inland(i);
                if (score > best) (best, site) = (score, i);
            }
            if (site < 0) break;
            Pt point = field.Position(site);
            seats.Add(site);
            occupied.Add((point + new Pt(0, font), boxWidth + 34 * unit, size + 3 * font));
            if (n < cities)
            {
                Pt[] route = field.Road(site, network);
                if (route.Length >= 2) roads.Items.Add(Path(Kind.Road, route, 5 * unit, "#965C37"));
                network.Add(site);
                towns.Items.Add(Stamp(point, capital ? "zh-castle" : n % 3 == 0 ? "zh-city" : "zh-village", size));
            }
            labels.Items.Add(Label(point + new Pt(0, n < cities ? size * .58f + font * .4f : 0), nameOfPlace, font, capital));
            if (demo)
                map.World.Add(new(capital ? "Royaume" : "Ville", nameOfPlace,
                    "Lieu de démonstration à adapter à ta campagne.", point, false, 0));
        }
        var capitals = seats.Take(kingdoms).ToList();
        int[]? division = worldbuilding && capitals.Count > 0 ? field.DivideKingdoms(capitals) : null;
        foreach (Pt[] border in field.Borders(capitals, division))
            borders.Items.Add(Path(Kind.Border, border, 5.5f * unit, "#8D3746"));
        foreach (Pt p in streams.Items.Concat(roads.Items).SelectMany(i => i.Points))
            occupied.Add((p, 14 * unit, 14 * unit));

        void Scatter(int count, bool trees)
        {
            if (candidates.Length == 0) return;
            for (int n = 0, attempts = 0; n < count && attempts < count * 45; ++attempts)
            {
                int i = candidates[random.Next(candidates.Length)];
                Pt p = field.Position(i);
                float heat = field.Temperature(i);
                if (trees ? field.Moisture(i) < .5f || heat < .17f : field.Height(i) < 1.04f) continue;
                string id = trees
                    ? heat > .79f ? "zh-palm" : heat < .37f ? "zh-fir" : n % 4 == 0 ? "zh-oak" : "zh-forest"
                    : n % 19 == 0 ? "zh-volcano" : n % 4 == 0 ? "zh-hills" : n % 3 == 0 ? "zh-ridge" : "zh-peak";
                float size = (trees ? 32 + random.Next(30) : 66 + random.Next(55)) * unit;
                if (!Fits(p, size * .61f, size * .54f)) continue;
                occupied.Add((p, size * .61f, size * .54f));
                nature.Items.Add(Stamp(p, id, size));
                n++;
            }
        }
        Scatter(relief, false);
        Scatter(forests * 3, true);
        if (demo)
        {
            int boats = 0;
            for (int i = 0; i < 120 && boats < 4; ++i)
            {
                int index = random.Next(field.CellCount);
                Pt p = field.Position(index);
                if (field.Inland(index) > 0 || !Fits(p, 165 * unit, 165 * unit)) continue;
                if (field.LandCells.Any(j => p.Distance(field.Position(j)) < 90 * unit)) continue;
                occupied.Add((p, 310 * unit, 300 * unit));
                ornaments.Items.Add(Stamp(p, "zh-ship", 104 * unit) with { FlipX = boats++ % 2 == 0 });
            }
        }

        // Stable object identities keep identical recipes byte-for-byte reproducible in the model.
        var ids = new Random(seed ^ 0x6E9A9);
        Span<byte> bytes = stackalloc byte[16];
        for (int l = 0; l < map.Layers.Count; ++l)
        {
            ids.NextBytes(bytes);
            Layer layer = map.Layers[l] = map.Layers[l] with { Id = new Guid(bytes) };
            for (int i = 0; i < layer.Items.Count; ++i)
            {
                ids.NextBytes(bytes);
                layer.Items[i] = layer.Items[i] with { Id = new Guid(bytes) };
            }
        }
        // Preserve the historical demo and its pixel reference. New generated
        // worlds use editable soil, with the same deterministic mark IDs.
        if (!demo)
        {
            var soil = map.Layers[climateIndex];
            soil.Ground = soil.Items;
            soil.Items = [];
        }
        if (division != null)
            PopulateKingdoms(map, field, division, capitals, seats, labels, towns, borders);
        return map;
    }

    static void PopulateKingdoms(Map map, Geography field, int[] owners, List<int> capitals,
        List<int> sites, Layer labels, Layer towns, Layer borders)
    {
        string[] colors = ["#B24555", "#4189C1", "#D6A034", "#52854C", "#9666B1",
            "#389890", "#D16B38", "#634D99", "#ADA93C", "#B86384"];
        var parcels = field.LandCells.ToLookup(i => owners[i]);
        var state = map.Campaign;
        double cellArea = (double)map.Width * map.Height / field.CellCount *
            Math.Pow(map.UnitsPerCell / map.Cell, 2);
        static int Percent(float value) => (int)Math.Round(100 * Math.Clamp(value, 0, 1));
        for (int n = 0; n < sites.Count; ++n)
        {
            int site = sites[n];
            bool capital = n < capitals.Count;
            var label = labels.Items[n];
            state.Subjects[label.Id] = n;
            if (n < towns.Items.Count) state.Subjects[towns.Items[n].Id] = n;
            // Avoid copying another record's name into public notes. Links obey both
            // records' disclosure settings even after a GM reclassifies a kingdom.
            string notes;
            if (capital)
            {
                var land = parcels[site];
                int heat = Percent(land.Average(field.Temperature)), rain = Percent(land.Average(field.Moisture));
                double area = Math.Round(land.Count() * cellArea);
                notes = FormattableString.Invariant($"Superficie / Area ≈ {area} {map.Unit}²\nChaleur / Heat {heat} % · Humidité / Moisture {rain} %");
                foreach (var (points, hole) in field.Contours(i => owners[i] == site, minArea: 1))
                    if (!hole)
                        state.Territories.Add(new(n, AtlasTheme.Politics, 0, colors[n % colors.Length], points, LandOnly: true));
            }
            else
            {
                int heat = Percent(field.Temperature(site)), rain = Percent(field.Moisture(site));
                notes = FormattableString.Invariant($"Chaleur / Heat {heat} % · Humidité / Moisture {rain} %");
                state.Relations.Add(new(n, capitals.IndexOf(owners[site]), TreatyKind.Jurisdiction, 0));
            }
            map.World.Add(new(capital ? "Royaume" : "Ville", label.Text, notes, field.Position(site), false, 0));
        }
        state.InitialBorders = borders.Items.Select(i => i.Id).ToHashSet();
    }

    static Item Path(Kind kind, Pt[] points, float width, string color) =>
        new()
        {
            Kind = kind, Points = points, Size = width, Color = color, Shadow = false, Clip = Clip.Land,
            Style = kind == Kind.River ? PathStyle.River : kind == Kind.Road ? PathStyle.Dirt : PathStyle.Frontier,
            Pressure = kind == Kind.River ? PathStyles.Taper(points) : null
        };
    static Item Label(Pt center, string text, float size, bool bold) =>
        new() { Kind = Kind.Text, Points = [center], Text = text, Size = size, Bold = bold, Color = "#382836" };
    static Item Stamp(Pt center, string id, float size) =>
        new() { Kind = Kind.Stamp, Points = [center], Asset = id, Size = size, Outline = false };
    static void Require(int value, int min, int max, [System.Runtime.CompilerServices.CallerArgumentExpression("value")] string? parameter = null)
    {
        if (value < min || value > max) throw new ArgumentOutOfRangeException(parameter);
    }

    sealed class Names(int seed, bool demo)
    {
        readonly Random random = new(seed ^ 0x371);
        readonly HashSet<string> used = [];
        static readonly string[] Prefix = ["Tal", "Il", "Vel", "Az", "Khar", "Cer", "Mir", "Kor", "Ys", "Nor", "Va", "El", "Ost", "Ur"];
        static readonly string[] Middle = ["a", "or", "al", "i", "ev", "un", "en", "é", "u"];
        static readonly string[] End = ["th", "ris", "dan", "nor", "ne", "veil", "ys", "gard", "ia", "ol", "dal", "ane"];
        static readonly string[] Demo = ["AURÉLIE", "NÉRÉVAL", "KHORAN", "VELDRA", "Astelle", "Elmir", "Vauclair",
            "Mironde", "Erval", "Kérys", "Varan", "Sélène"];

        public string Next(bool capital)
        {
            if (demo && used.Count < Demo.Length)
            {
                string text = Demo[used.Count];
                used.Add(text);
                return text;
            }
            string name;
            do
                name = Prefix[random.Next(Prefix.Length)] + Middle[random.Next(Middle.Length)] + End[random.Next(End.Length)];
            while (!used.Add(name));
            return capital ? name.ToUpperInvariant() : name;
        }
    }
}
