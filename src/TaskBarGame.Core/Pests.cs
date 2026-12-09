namespace TaskBarGame.Core;

// =====================================================================================================
// Pests: from Garden Level 2, pests turn up on the field now and then (more often in some weather).
// Each one sits on a crop, so the farmer can't break it, and the whole row loses a little Harvest
// Fortune while it's there. Click a pest to squash it for double loot; the farmer squashes it on
// their way past once it's been there a minute. Pest loot makes pet treats.
// Change any number here to rebalance pests.
// =====================================================================================================

/// <summary>One kind of pest.</summary>
/// <param name="Id">Save-file id. Never rename an id once players have saves.</param>
/// <param name="GardenLevel">Garden level it starts turning up at.</param>
/// <param name="Weight">How often it turns up compared with the others.</param>
/// <param name="Likes">Weather it turns up three times as often in (null = none).</param>
/// <param name="LootItemId">What it drops when squashed.</param>
/// <param name="FarmingXp">Farming XP for squashing one.</param>
/// <param name="Colours">Its colours in sprites.txt: main, dark, light, accent (the A, a, E and Z letters).</param>
public sealed record PestDef(
    string Id,
    string Name,
    int GardenLevel,
    int Weight,
    WeatherKind? Likes,
    string LootItemId,
    long FarmingXp,
    string Shape,
    (uint A, uint a, uint E, uint Z) Colours)
{
    public ItemDef Loot => Items.Get(LootItemId);
}

/// <summary>A pest sitting on a crop in the row.</summary>
public sealed class PestOnField
{
    public int Tile { get; set; }
    public string PestId { get; set; } = "";

    /// <summary>Seconds it's been there.</summary>
    public double Age { get; set; }

    public PestDef Pest => Pests.Get(PestId);
}

/// <summary>A pest was squashed. <paramref name="TileIndex"/> is -1 while the game was closed.</summary>
public sealed record PestSquash(PestDef Pest, int TileIndex, long Loot, double FarmingXp, bool ByHand);

/// <summary>Pest loot and the pet treats it makes (kept with the fishing items, as non-crop items).</summary>
public static class PestItems
{
    private static FishingItemDef Loot(string id, string name, long price, string sprite, string colour, string description) =>
        new(id, name, ItemKind.PestLoot, price, sprite, colour, description);

    private static FishingItemDef Treat(string id, string name, long price, string colour, string description) =>
        new(id, name, ItemKind.PetTreat, price, "pettreat", colour, description);

    public static readonly FishingItemDef Slime = Loot("slime", "Slime", 20, "slime", "#8BD45A", "From slugs. Makes pet treats.");
    public static readonly FishingItemDef BeetleShell = Loot("beetleshell", "Beetle Shell", 30, "beetleshell", "#5A8AF0", "From beetles. Makes pet treats.");
    public static readonly FishingItemDef MoleClaw = Loot("moleclaw", "Mole Claw", 60, "moleclaw", "#E8C8A0", "From moles. Makes big pet treats.");
    public static readonly FishingItemDef LocustWing = Loot("locustwing", "Locust Wing", 60, "locustwing", "#C4F09A", "From locusts. Makes big pet treats.");
    public static readonly FishingItemDef BlackFeather = Loot("blackfeather", "Black Feather", 80, "blackfeather", "#8A8AC0", "From crows. Makes big pet treats.");
    public static readonly FishingItemDef GoldenShell = Loot("goldenshell", "Golden Shell", 25_000, "goldenshell", "#F2C230", "From the rare Golden Beetle. Makes a Golden Treat, or sells for a lot.");

    public static readonly FishingItemDef PetTreat = Treat("pettreat", "Pet Treat", 200, "#E07A8A", "Feed it to a pet: +10,000 pet XP.");
    public static readonly FishingItemDef BigPetTreat = Treat("bigpettreat", "Big Pet Treat", 1_500, "#59C7EE", "Feed it to a pet: +50,000 pet XP.");
    public static readonly FishingItemDef GoldenTreat = Treat("goldentreat", "Golden Treat", 30_000, "#F2C230", "Feed it to a pet: +200,000 pet XP.");

    public static readonly IReadOnlyList<FishingItemDef> All = new[]
    {
        Slime, BeetleShell, MoleClaw, LocustWing, BlackFeather, GoldenShell, PetTreat, BigPetTreat, GoldenTreat,
    };

    public static readonly IReadOnlyList<FishingItemDef> Treats = new[] { PetTreat, BigPetTreat, GoldenTreat };

    /// <summary>Pet XP from one of a treat, or null if it isn't a treat.</summary>
    public static double? TreatXp(string? id) => id switch
    {
        "pettreat" => 10_000,
        "bigpettreat" => 50_000,
        "goldentreat" => 200_000,
        _ => null,
    };
}

public static class Pests
{
    /// <summary>Pests start turning up at this Garden level.</summary>
    public const int GardenLevel = 2;

    /// <summary>The chance per crop broken that a pest turns up: 1 in this many (times the weather's).</summary>
    public const double OneInBreaks = 2_000;

    /// <summary>At most this many pests on the field at once.</summary>
    public const int MaxOnField = 3;

    /// <summary>Harvest Fortune lost for every pest on the field.</summary>
    public const int FortunePenalty = 15;

    /// <summary>The farmer squashes a pest on their way past once it's been there this long.</summary>
    public const double FarmerSquashSeconds = 60;

    /// <summary>Squashing it yourself gives this many times the loot.</summary>
    public const int HandLootMultiplier = 2;

    /// <summary>Weather a pest likes makes it this many times as likely to be the one that turns up.</summary>
    public const int LikedWeatherWeight = 3;

    public static readonly IReadOnlyList<PestDef> All = new PestDef[]
    {
        new("slug", "Slug", 2, 40, WeatherKind.Rain, PestItems.Slime.Id, 50, "pest_slug",
            (0xFF8BD45A, 0xFF4A8A2E, 0xFFC4F09A, 0xFF2A1E17)),
        new("beetle", "Beetle", 3, 30, null, PestItems.BeetleShell.Id, 60, "pest_beetle",
            (0xFF5A8AF0, 0xFF22406A, 0xFFB8D0FF, 0xFF2A1E17)),
        new("mole", "Mole", 6, 22, WeatherKind.Clear, PestItems.MoleClaw.Id, 120, "pest_mole",
            (0xFF4A4A5A, 0xFF22222A, 0xFFF0A0B0, 0xFFE8C8A0)),
        new("locust", "Locust", 9, 20, WeatherKind.Windy, PestItems.LocustWing.Id, 150, "pest_locust",
            (0xFF8DB255, 0xFF4E7A2E, 0xFFE8F0A0, 0xFFC99A2E)),
        new("crow", "Crow", 12, 16, WeatherKind.Fog, PestItems.BlackFeather.Id, 200, "pest_crow",
            (0xFF3A3A4A, 0xFF1A1A22, 0xFF8A8AC0, 0xFFF2C230)),
        new("goldbeetle", "Golden Beetle", 4, 1, WeatherKind.Thunderstorm, PestItems.GoldenShell.Id, 1_000, "pest_beetle",
            (0xFFF2C230, 0xFFA87B16, 0xFFFFF0A0, 0xFF6E4A30)),
    };

    public static PestDef? Find(string? id) => All.FirstOrDefault(p => p.Id == id);

    public static PestDef Get(string id) => Find(id) ?? All[0];

    /// <summary>How often a pest turns up in some weather, compared with the others.</summary>
    public static int WeightIn(PestDef pest, WeatherKind weather) =>
        pest.Weight * (pest.Likes == weather ? LikedWeatherWeight : 1);
}

/// <summary>Pests on the field: turning up, getting in the way, and being squashed.</summary>
public sealed partial class GameEngine
{
    /// <summary>A pest turned up on a crop (not raised while the game was closed).</summary>
    public event Action<PestOnField>? PestAppeared;

    /// <summary>A pest was squashed, by you or the farmer (not raised while the game was closed).</summary>
    public event Action<PestSquash>? PestSquashed;

    public bool PestsUnlocked => GardenLevel >= Pests.GardenLevel;

    public IReadOnlyList<PestOnField> PestsOnField => State.Field.Pests;

    public PestOnField? PestAt(int tile) => State.Field.Pests.FirstOrDefault(p => p.Tile == tile);

    /// <summary>How many of a pest you've ever squashed.</summary>
    public long PestsSquashed(PestDef pest) => State.PestsSquashed.GetValueOrDefault(pest.Id);

    /// <summary>The chance (0..1) per crop broken that a pest turns up, now.</summary>
    public double PestChance => PestsUnlocked ? Weather.PestMultiplier / Pests.OneInBreaks : 0;

    /// <summary>Pests that could turn up at your Garden level.</summary>
    public IEnumerable<PestDef> UnlockedPests => Pests.All.Where(p => p.GardenLevel <= GardenLevel);

    /// <summary>Harvest Fortune lost to the pests on the field now (a negative number).</summary>
    public int PestFortune => -Pests.FortunePenalty * State.Field.Pests.Count;

    /// <summary>One roll per crop broken. Away from the game, the farmer squashes it straight away.</summary>
    private void RollPest(int tile)
    {
        if (!PestsUnlocked || _rng.NextDouble() >= PestChance) return;
        var options = UnlockedPests.ToList();
        var pest = Pick(options, p => Pests.WeightIn(p, Weather.Kind));

        if (tile < 0)
        {
            // While the game was closed: the farmer deals with it on the next lap.
            SquashInternal(pest, -1, byHand: false);
            return;
        }

        var field = State.Field;
        if (field.Pests.Count >= Pests.MaxOnField) return;
        var free = Enumerable.Range(0, FieldLength).Where(i => PestAt(i) is null).ToList();
        if (free.Count == 0) return;
        var onField = new PestOnField { Tile = free[_rng.Next(free.Count)], PestId = pest.Id };
        field.Pests.Add(onField);
        if (!_quiet) PestAppeared?.Invoke(onField);
    }

    /// <summary>Adds a pest to the field (for tests and the screenshot tour).</summary>
    public PestOnField? AddPest(string pestId, int tile)
    {
        if (Pests.Find(pestId) is not { } pest || tile < 0 || tile >= FieldLength || PestAt(tile) is not null) return null;
        var onField = new PestOnField { Tile = tile, PestId = pest.Id };
        State.Field.Pests.Add(onField);
        if (!_quiet) PestAppeared?.Invoke(onField);
        RaiseChanged();
        return onField;
    }

    /// <summary>
    /// Squashes the pest on a crop. By hand (clicking it) gives double loot; the farmer only squashes
    /// one that's been there <see cref="Pests.FarmerSquashSeconds"/>. Returns null if nothing was squashed.
    /// </summary>
    public PestSquash? SquashPest(int tile, bool byHand)
    {
        if (PestAt(tile) is not { } onField) return null;
        if (!byHand && onField.Age < Pests.FarmerSquashSeconds) return null;
        State.Field.Pests.Remove(onField);
        var result = SquashInternal(onField.Pest, tile, byHand);
        RaiseChanged();
        return result;
    }

    private PestSquash SquashInternal(PestDef pest, int tile, bool byHand)
    {
        int farmingBefore = FarmingLevel;
        double lootMultiplier = (byHand ? Pests.HandLootMultiplier : 1) * (1 + PerkStrength(PetPerk.PestLoot));
        long loot = (long)Math.Floor(lootMultiplier);
        if (_rng.NextDouble() < lootMultiplier - loot) loot++;
        AddItem(pest.Loot, loot);
        double xp = pest.FarmingXp * (1 + XpPercent / 100.0);
        State.FarmingXp += xp;
        GivePetXp(PetSkill.Farming, xp);
        State.PestsSquashed[pest.Id] = PestsSquashed(pest) + 1;

        var result = new PestSquash(pest, tile, loot, xp, byHand);
        if (!_quiet) PestSquashed?.Invoke(result);
        RollPet(PetSource.Pests, tile);
        if (FarmingLevel > farmingBefore) OnFarmingLevelUp(farmingBefore, FarmingLevel);
        return result;
    }

    /// <summary>Pests get older (the farmer squashes old ones on their way past).</summary>
    private void PestTick(double seconds)
    {
        foreach (var pest in State.Field.Pests) pest.Age += seconds;
    }
}
