namespace TaskBarGame.Core;

// =====================================================================================================
// Lake creatures: now and then, instead of a fish, something big takes the bait. The farmer fights it
// on the line for a few seconds and lands its loot: a lot of Fishing XP, a creature drop, and sometimes
// a great treasure. How often depends on Creature Chance (rods, Rumble Bait, fog and storms).
// Change any number here to rebalance them.
// =====================================================================================================

/// <summary>One kind of lake creature.</summary>
/// <param name="Id">Save-file id. Never rename an id once players have saves.</param>
/// <param name="LakeId">The lake it lives in (null = any lake).</param>
/// <param name="FishingLevel">Fishing level it starts turning up at.</param>
/// <param name="Weight">How often it turns up compared with the other creatures that can.</param>
/// <param name="Weather">The weather it only turns up in (null = any weather).</param>
/// <param name="Xp">Fishing XP for landing it.</param>
/// <param name="LootItemId">What it always drops.</param>
/// <param name="LootMin">The fewest of its drop.</param>
/// <param name="LootMax">The most of its drop.</param>
/// <param name="RareItemId">A rarer extra drop (null = none).</param>
/// <param name="RareOneIn">The rarer drop comes with 1 in this many.</param>
/// <param name="Shape">Its picture in sprites.txt.</param>
/// <param name="Colours">Its colours in sprites.txt: main, dark, light, accent (the A, a, E and Z letters).</param>
public sealed record LakeCreatureDef(
    string Id,
    string Name,
    Rarity Rarity,
    string? LakeId,
    int FishingLevel,
    int Weight,
    WeatherKind? Weather,
    double Xp,
    string LootItemId,
    int LootMin,
    int LootMax,
    string? RareItemId,
    int RareOneIn,
    string Shape,
    (uint A, uint a, uint E, uint Z) Colours,
    string Description)
{
    public ItemDef Loot => Items.Get(LootItemId);
    public ItemDef? RareLoot => RareItemId is null ? null : Items.Get(RareItemId);

    /// <summary>"Willow Lake", "any lake".</summary>
    public string Where => Places.FindLake(LakeId)?.Name ?? "any lake";
}

/// <summary>A creature was landed: what it was and what it dropped.</summary>
public sealed record CreatureCatch(LakeCreatureDef Creature, long LootCount, ItemDef? RareDrop, bool FirstTime);

/// <summary>The creatures, and their drops (kept with the fishing items).</summary>
public static class LakeCreatures
{
    /// <summary>Creatures start turning up at this Fishing level.</summary>
    public const int FishingLevel = 5;

    /// <summary>Creature Chance everyone has once they reach <see cref="FishingLevel"/>, in percent.</summary>
    public const double BaseChance = 4;

    /// <summary>Seconds the farmer spends fighting a creature on the line before it's landed.</summary>
    public const double FightSeconds = 3.5;

    private static FishingItemDef Drop(string id, string name, long price, string sprite, string colour, string description) =>
        new(id, name, ItemKind.CreatureLoot, price, sprite, colour, description);

    // ---------------------------------------------------------------- creature drops
    public static readonly FishingItemDef LurkerHide = Drop("lurkerhide", "Lurker Hide", 300, "loot_hide", "#7A8A5A",
        "From Bog Lurkers. Makes Rumble Bait.");
    public static readonly FishingItemDef ReedScale = Drop("reedscale", "Reed Scale", 600, "loot_scale", "#6CC24A",
        "From Reed Serpents.");
    public static readonly FishingItemDef GnarledWhisker = Drop("gnarledwhisker", "Gnarled Whisker", 4_000, "loot_fang", "#C9A24A",
        "From Old Gnarlwhisker, the oldest thing in Willow Lake.");
    public static readonly FishingItemDef BarnacleCluster = Drop("barnacle", "Barnacle Cluster", 400, "loot_hide", "#B0A890",
        "From Barnacle Brutes. Makes Rumble Bait.");
    public static readonly FishingItemDef KelpCord = Drop("kelpcord", "Kelp Cord", 800, "loot_scale", "#3A8A6A",
        "From Kelpbacks.");
    public static readonly FishingItemDef DriftmawFang = Drop("driftmawfang", "Driftmaw Fang", 10_000, "loot_fang", "#E8E0D0",
        "From the Driftmaw, the terror of Driftwood Cove.");
    public static readonly FishingItemDef WispEssence = Drop("wispessence", "Wisp Essence", 1_500, "loot_orb", "#D8E4F0",
        "From Mistwisps, which only rise in fog.");
    public static readonly FishingItemDef ChargedFin = Drop("chargedfin", "Charged Fin", 2_500, "loot_scale", "#F2E05A",
        "From Thunderjaws, which only rise in a thunderstorm.");

    public static readonly IReadOnlyList<FishingItemDef> Drops = new[]
    {
        LurkerHide, ReedScale, GnarledWhisker, BarnacleCluster, KelpCord, DriftmawFang, WispEssence, ChargedFin,
    };

    // ---------------------------------------------------------------- the creatures
    public static readonly LakeCreatureDef BogLurker = new(
        "boglurker", "Bog Lurker", Rarity.Common, Places.WillowLake.Id, 5, 50, null, 200,
        LurkerHide.Id, 1, 2, null, 0, "creature_lump",
        (0xFF7A8A5A, 0xFF4A5A30, 0xFFC8D090, 0xFFF2C230),
        "A lump of weed and mud with eyes. It hides under the lily pads.");
    public static readonly LakeCreatureDef ReedSerpent = new(
        "reedserpent", "Reed Serpent", Rarity.Uncommon, Places.WillowLake.Id, 10, 28, null, 450,
        ReedScale.Id, 1, 2, null, 0, "creature_serpent",
        (0xFF6CC24A, 0xFF2E6B2E, 0xFFE8F0A0, 0xFFE04A3C),
        "Long, green and quick. It wraps itself around the line.");
    public static readonly LakeCreatureDef Gnarlwhisker = new(
        "gnarlwhisker", "Old Gnarlwhisker", Rarity.Epic, Places.WillowLake.Id, 18, 6, null, 2_000,
        GnarledWhisker.Id, 1, 1, FishingItems.RiverPearl.Id, 4, "creature_maw",
        (0xFF8A7A5A, 0xFF4A3E2A, 0xFFE8D8A8, 0xFFC9A24A),
        "A catfish older than the farm. Sometimes it has a pearl in its mouth.");
    public static readonly LakeCreatureDef BarnacleBrute = new(
        "barnaclebrute", "Barnacle Brute", Rarity.Common, Places.DriftwoodCove.Id, 8, 50, null, 300,
        BarnacleCluster.Id, 1, 2, null, 0, "creature_crab",
        (0xFFC0703A, 0xFF7A3E1A, 0xFFE8D8C0, 0xFFB0A890),
        "A crab the size of a crate, crusted in barnacles.");
    public static readonly LakeCreatureDef Kelpback = new(
        "kelpback", "Kelpback", Rarity.Uncommon, Places.DriftwoodCove.Id, 13, 28, null, 650,
        KelpCord.Id, 1, 3, null, 0, "creature_lump",
        (0xFF3A8A6A, 0xFF1A4A3A, 0xFF9AE0C0, 0xFFE8604E),
        "A turtle so slow that a kelp forest grows on its back.");
    public static readonly LakeCreatureDef Driftmaw = new(
        "driftmaw", "Driftmaw", Rarity.Legendary, Places.DriftwoodCove.Id, 22, 3, null, 5_000,
        DriftmawFang.Id, 1, 1, FishingItems.TideGem.Id, 3, "creature_maw",
        (0xFF4A5A7A, 0xFF22283A, 0xFFE8E0D0, 0xFFE04A3C),
        "A huge jaw full of driftwood teeth. Old sailors swear it swallowed a boat.");
    public static readonly LakeCreatureDef Mistwisp = new(
        "mistwisp", "Mistwisp", Rarity.Rare, null, 10, 30, WeatherKind.Fog, 750,
        WispEssence.Id, 1, 2, null, 0, "creature_serpent",
        (0xFFD8E4F0, 0xFF8A9AB0, 0xFFFFFFFF, 0xFF4AD9C8),
        "A pale shape that rises out of the fog and drifts above the water.");
    public static readonly LakeCreatureDef Thunderjaw = new(
        "thunderjaw", "Thunderjaw", Rarity.Epic, null, 12, 25, WeatherKind.Thunderstorm, 1_250,
        ChargedFin.Id, 1, 2, FishingItems.TideGem.Id, 12, "creature_maw",
        (0xFF5A5A8A, 0xFF2A2A4A, 0xFFF2E05A, 0xFFF2E05A),
        "It only rises when lightning hits the water. Its fins still crackle.");

    public static readonly IReadOnlyList<LakeCreatureDef> All = new[]
    {
        BogLurker, ReedSerpent, Gnarlwhisker, BarnacleBrute, Kelpback, Driftmaw, Mistwisp, Thunderjaw,
    };

    public static LakeCreatureDef? Find(string? id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>The creatures that live in a lake (and those of any lake).</summary>
    public static IEnumerable<LakeCreatureDef> In(LakeDef lake) => All.Where(c => c.LakeId is null || c.LakeId == lake.Id);
}
