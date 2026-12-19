namespace ZHAtlas.Storage;

public static partial class BuiltInPacks
{
    private static readonly Category Civilizations = new("Civilisations", "Civilizations");
    private static readonly Category Villages = new("Villages", "Villages");
    private static readonly Category Legends = new("Merveilles et légendes", "Wonders and legends");
    private static readonly Category Travel = new("Routes et rivières", "Roads and rivers");
    private static readonly Category Rail = new("Trains et industrie", "Trains and industry");
    private static readonly Category Heraldry = new("Héraldique", "Heraldry");

    // Construct on demand, after initialization of the categories shared with the older catalogs.
    private sealed record Sheet(int Series, string Id, string Fr, string En, Category Category);
    private static IEnumerable<Sheet> NewSheets() =>
    [
        new(9, "world-wonders", "Merveilles du monde", "World wonders", Sites),
        new(10, "world-frontiers", "Frontières sauvages", "Wild frontiers", Sites),
        new(11, "nile-kingdoms", "Royaumes du Nil", "Kingdoms of the Nile", Civilizations),
        new(12, "aegean-cities", "Cités égéennes", "Aegean cities", Civilizations),
        new(13, "silk-road", "Cités de la soie", "Silk Road cities", Civilizations),
        new(14, "island-shoguns", "Provinces des shoguns", "Shogunate provinces", Civilizations),
        new(15, "guild-streets", "Rues des guildes", "Guild streets", Towns),
        new(16, "royal-quarter", "Quartier royal", "Royal quarter", Towns),
        new(17, "alpine-hamlets", "Hameaux alpins", "Alpine hamlets", Villages),
        new(18, "delta-villages", "Villages du delta", "Delta villages", Villages),
        new(19, "zh-night", "Bastions de la nuit", "Night bastions", Legends),
        new(20, "zh-blight", "Terres maudites", "Blighted lands", Legends),
        new(21, "zh-fey", "Refuges féeriques", "Faerie havens", Legends),
        new(22, "zh-bloom", "Flore enchantée", "Enchanted flora", Legends),
        new(23, "zh-star", "Savants des astres", "Star sages", Legends),
        new(24, "zh-gate", "Passages magiques", "Magic crossings", Legends),
        new(25, "zh-des", "Domaines impériaux", "Imperial domains", Legends),
        new(26, "zh-rift", "Vestiges de la faille", "Rift remnants", Legends),
        new(27, "zh-quest", "Escales d’aventure", "Adventure stops", Legends),
        new(28, "zh-wild", "Bestiaire des confins", "Frontier bestiary", Legends),
        new(29, "alpine", "Cimes alpines", "Alpine summits", Landscapes),
        new(30, "geology", "Curiosités géologiques", "Rock formations", Landscapes),
        new(31, "broadleaf", "Arbres feuillus", "Broadleaf trees", Landscapes),
        new(32, "woodlands", "Massifs forestiers", "Woodland groves", Landscapes),
        new(33, "waterways", "Fleuves et lacs", "Rivers and lakes", Landscapes),
        new(34, "wetlands", "Marais et tourbières", "Wetlands and bogs", Landscapes),
        new(35, "drylands", "Déserts et savanes", "Deserts and savannas", Landscapes),
        new(36, "polar", "Terres polaires", "Polar lands", Landscapes),
        new(37, "shores", "Littoraux sauvages", "Wild shores", Landscapes),
        new(38, "islands", "Îles et archipels", "Islands and archipelagos", Landscapes),
        new(39, "rail-stations", "Gares et dépôts", "Railway stations", Rail),
        new(40, "rail-engines", "Trains à vapeur", "Steam trains", Rail),
        new(41, "viaducts", "Ponts et passages", "Bridges and crossings", Travel),
        new(42, "highways", "Relais de voyage", "Wayside stops", Travel),
        new(43, "fluvial", "Vie fluviale", "River life", Travel),
        new(44, "farming", "Domaines agricoles", "Country estates", Villages),
        new(45, "mines", "Mines et forges", "Mines and forges", Rail),
        new(46, "airports", "Ports des nuages", "Sky ports", Rail),
        new(47, "standards", "Bannières des maisons", "House standards", Heraldry),
        new(48, "regalia", "Insignes du pouvoir", "Royal insignia", Heraldry),
    ];
}
