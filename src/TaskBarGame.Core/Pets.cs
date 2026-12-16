namespace TaskBarGame.Core;

// =====================================================================================================
// Pets: rare drops from farming and fishing. Each pet drops from one kind of work (breaking crops,
// squashing pests or catching fish), some only from certain crops, lakes or weather. You can have one
// farming pet and one fishing pet out at a time: they follow the farmer and give a bonus that grows
// as they level up from the XP you earn. Change any number here to rebalance pets.
// =====================================================================================================

public enum PetSkill { Farming, Fishing }

/// <summary>What a pet drops from.</summary>
public enum PetSource { Crops, Pests, Catches }

/// <summary>Something special a pet does on top of its stats (it grows with its level too).</summary>
public enum PetPerk
{
    None,

    /// <summary>More loot from every pest squashed (up to double).</summary>
    PestLoot,

    /// <summary>Rare finds and farming pets are more likely (up to 1.5x).</summary>
    Luck,
}

/// <summary>One pet.</summary>
/// <param name="Id">Save-file id. Never rename an id once players have saves.</param>
/// <param name="OneIn">The chance per crop broken, pest squashed or catch (that it can drop from): 1 in this many.</param>
/// <param name="Crops">Crops it can drop from (null = any crop).</param>
/// <param name="Lake">The lake it can drop on (null = any lake).</param>
/// <param name="Weather">The weather it only drops in (null = any weather).</param>
/// <param name="MaxFarming">Its farming bonus at the max level.</param>
/// <param name="MaxFishing">Its fishing bonus at the max level.</param>
/// <param name="Colours">Its colours in sprites.txt: main, dark, light, accent (the A, a, E and Z letters).</param>
public sealed record PetDef(
    string Id,
    string Name,
    PetSkill Skill,
    Rarity Rarity,
    PetSource Source,
    long OneIn,
    string Flavour,
    IReadOnlyList<string>? Crops,
    string? Lake,
    WeatherKind? Weather,
    StatBonus MaxFarming,
    FishingBonus MaxFishing,
    PetPerk Perk,
    string Shape,
    (uint A, uint a, uint E, uint Z) Colours)
{
    /// <summary>"Breaking Carrots, 1 in 20,000" and the like, for the Pets tab.</summary>
    public string DescribeSource()
    {
        string where = Source switch
        {
            PetSource.Pests => "Squashing pests",
            PetSource.Crops when Crops is { } crops => "Breaking " + string.Join(" or ", crops.Select(c => Core.Crops.Get(c).Name)),
            PetSource.Crops => "Breaking any crop",
            _ when Lake is { } lake => "Fishing on " + Places.Name(lake),
            _ => "Fishing on any lake",
        };
        if (Weather is { } weather) where += $", only in {Weathers.Get(weather).Name.ToLowerInvariant()}";
        string per = Source switch { PetSource.Pests => "pests", PetSource.Crops => "crops", _ => "catches" };
        return $"{where} · 1 in {OneIn:N0} {per}";
    }

    public string DescribePerk(double strength) => Perk switch
    {
        PetPerk.PestLoot => $"+{strength * 100:0}% loot from pests",
        PetPerk.Luck => $"Rare finds and farming pets {1 + strength * 0.5:0.##}x as likely",
        _ => "",
    };
}

/// <summary>A pet you own: its XP (its level comes from that) and how many times it dropped.</summary>
public sealed class PetState
{
    public double Xp { get; set; }
    public long Found { get; set; }
}

/// <summary>Everything about pets that's saved.</summary>
public sealed class PetsState
{
    /// <summary>Pets you've found, by pet id.</summary>
    public Dictionary<string, PetState> Owned { get; set; } = new();

    /// <summary>The farming pet that's out (null = none).</summary>
    public string? Farming { get; set; }

    /// <summary>The fishing pet that's out (null = none).</summary>
    public string? Fishing { get; set; }

    public void Normalize()
    {
        Owned ??= new();
        foreach (var id in Owned.Keys.ToList())
        {
            var pet = Owned[id];
            if (Pets.Find(id) is null || pet is null || pet.Found <= 0)
            {
                Owned.Remove(id);
                continue;
            }
            pet.Xp = double.IsFinite(pet.Xp) ? Math.Clamp(pet.Xp, 0, Pets.MaxXp(Pets.Find(id)!)) : 0;
        }
        if (Pets.Find(Farming) is not { Skill: PetSkill.Farming } || !Owned.ContainsKey(Farming!)) Farming = null;
        if (Pets.Find(Fishing) is not { Skill: PetSkill.Fishing } || !Owned.ContainsKey(Fishing!)) Fishing = null;
    }
}

/// <summary>A pet just dropped. <paramref name="First"/> = it's new; otherwise it turned into pet XP.</summary>
/// <param name="TileIndex">The crop it came from (-1 for fishing, pests, or while the game was closed).</param>
public sealed record PetDrop(PetDef Pet, bool First, int TileIndex, double XpGiven);

/// <summary>A pet reached a new level.</summary>
public sealed record PetLevelUp(PetDef Pet, int OldLevel, int NewLevel);

public static class Pets
{
    public const int MaxLevel = 30;

    /// <summary>XP from a pet treat or a duplicate drop.</summary>
    public const double DuplicateXpPerRarity = 20_000;

    /// <summary>Share of its max bonus a pet gives at level 1 (the rest comes as it levels).</summary>
    public const double StartingShare = 0.25;

    private static readonly (uint, uint, uint, uint) Brown = (0xFF9C7048, 0xFF6E4A30, 0xFFE8D8C0, 0xFFF0A0B0);

    public static readonly IReadOnlyList<PetDef> All = new PetDef[]
    {
        // ---------------------------------------------------------------- farming pets
        new("mouse", "Field Mouse", PetSkill.Farming, Rarity.Common, PetSource.Crops, 12_000,
            "Lives under the soil and nibbles the leftovers. Somehow the crops grow better for it.",
            null, null, null, new StatBonus(Fortune: 20), new FishingBonus(), PetPerk.None,
            "pet_mouse", (0xFFA8A0A0, 0xFF6A6262, 0xFFE8E0E0, 0xFFF0A0B0)),
        new("rabbit", "Rabbit", PetSkill.Farming, Rarity.Uncommon, PetSource.Crops, 20_000,
            "Found in the carrot patch, of course. Hops along the row ahead of you.",
            new[] { Core.Crops.Carrot.Id }, null, null, new StatBonus(Fortune: 10, Speed: 10), new FishingBonus(), PetPerk.None,
            "pet_rabbit", (0xFFF2EEE6, 0xFFB8B0A8, 0xFFFFFFFF, 0xFFF0A0B0)),
        new("bee", "Bee", PetSkill.Farming, Rarity.Rare, PetSource.Crops, 30_000,
            "Busy in the pumpkin and melon flowers. It teaches you a thing or two.",
            new[] { Core.Crops.Pumpkin.Id, Core.Crops.Melon.Id }, null, null, new StatBonus(Fortune: 10, Xp: 15), new FishingBonus(), PetPerk.None,
            "pet_bee", (0xFFF2C230, 0xFF2A1E17, 0xFFD2F6FF, 0xFFC08A10)),
        new("hedgehog", "Hedgehog", PetSkill.Farming, Rarity.Rare, PetSource.Pests, 60,
            "Follows the pests around and eats the ones you miss. More loot from every pest.",
            null, null, null, new StatBonus(Fortune: 15), new FishingBonus(), PetPerk.PestLoot,
            "pet_hedgehog", (0xFF8A6A4A, 0xFF4A3222, 0xFFE8C8A0, 0xFF2A1E17)),
        new("hen", "Golden Hen", PetSkill.Farming, Rarity.Epic, PetSource.Crops, 150_000,
            "Lays the odd golden egg. Traders pay more when she's around.",
            null, null, null, new StatBonus(Fortune: 20, Sell: 15), new FishingBonus(), PetPerk.None,
            "pet_hen", (0xFFF2C230, 0xFFC08A10, 0xFFFFF0A0, 0xFFE04A3C)),
        new("owl", "Harvest Owl", PetSkill.Farming, Rarity.Legendary, PetSource.Crops, 400_000,
            "Watches over the field at night. Lucky things keep turning up when it's near.",
            null, null, null, new StatBonus(Fortune: 40, Speed: 5), new FishingBonus(), PetPerk.Luck,
            "pet_owl", (0xFFC9A26B, 0xFF6E4A30, 0xFFF2E6C0, 0xFFF2C230)),

        // ---------------------------------------------------------------- fishing pets
        new("frog", "Frog", PetSkill.Fishing, Rarity.Common, PetSource.Catches, 300,
            "Sits on a lily pad and croaks when something's biting.",
            null, Places.WillowLake.Id, null, new StatBonus(), new FishingBonus(Speed: 15), PetPerk.None,
            "pet_frog", (0xFF6CC24A, 0xFF2E6B2E, 0xFFE8F0A0, 0xFFE04A3C)),
        new("duck", "Duck", PetSkill.Fishing, Rarity.Uncommon, PetSource.Catches, 800,
            "Paddles round the bobber. Fish come up in pairs to see what it is.",
            null, null, null, new StatBonus(), new FishingBonus(Speed: 5, DoubleCatch: 8), PetPerk.None,
            "pet_duck", (0xFFF2F2F2, 0xFFB8B8B8, 0xFF2E8A4A, 0xFFF39A3C)),
        new("crab", "Hermit Crab", PetSkill.Fishing, Rarity.Rare, PetSource.Catches, 1_500,
            "Moved out of a tin can at Driftwood Cove. Has an eye for shiny things.",
            null, Places.DriftwoodCove.Id, null, new StatBonus(), new FishingBonus(Treasure: 1.5, DoubleCatch: 5), PetPerk.None,
            "pet_crab", (0xFFE8604E, 0xFFA83A2E, 0xFFFFC8B8, 0xFFE8D0A0)),
        new("otter", "Otter", PetSkill.Fishing, Rarity.Rare, PetSource.Catches, 600,
            "Only comes out to play in the rain. Very quick in the water.",
            null, null, WeatherKind.Rain, new StatBonus(), new FishingBonus(Speed: 25, Treasure: 1), PetPerk.None,
            "pet_otter", Brown),
        new("pelican", "Pelican", PetSkill.Fishing, Rarity.Epic, PetSource.Catches, 6_000,
            "Scoops up a second fish now and then, and doesn't always eat it.",
            null, null, null, new StatBonus(), new FishingBonus(Speed: 20, Treasure: 1, DoubleCatch: 10), PetPerk.None,
            "pet_pelican", (0xFFF2F2F2, 0xFFA8B0B8, 0xFFF2C230, 0xFFF39A3C)),
        new("petrel", "Storm Petrel", PetSkill.Fishing, Rarity.Legendary, PetSource.Catches, 800,
            "Rides the thunderstorm in. Only ever seen in a storm, and it brings treasure with it.",
            null, null, WeatherKind.Thunderstorm, new StatBonus(), new FishingBonus(Speed: 30, Treasure: 3, DoubleCatch: 10), PetPerk.None,
            "pet_petrel", (0xFF4A4A6A, 0xFF22223A, 0xFFD2F6FF, 0xFFF2E05A)),
    };

    public static PetDef? Find(string? id) => All.FirstOrDefault(p => p.Id == id);

    public static IEnumerable<PetDef> For(PetSkill skill) => All.Where(p => p.Skill == skill);

    /// <summary>Rarer pets need more XP to level up: x1 for common up to x4 for legendary.</summary>
    public static double XpScale(Rarity rarity) => rarity switch
    {
        Rarity.Common => 1,
        Rarity.Uncommon => 1.5,
        Rarity.Rare => 2,
        Rarity.Epic => 3,
        _ => 4,
    };

    /// <summary>
    /// Total XP for a level: 300 × (level - 1)², times <see cref="XpScale"/>. Level 30 is about
    /// 250,000 XP for a common pet and 1,000,000 for a legendary one.
    /// </summary>
    public static double TotalXpFor(PetDef pet, int level) => 300.0 * (level - 1) * (level - 1) * XpScale(pet.Rarity);

    public static double MaxXp(PetDef pet) => TotalXpFor(pet, MaxLevel);

    public static int LevelForXp(PetDef pet, double xp)
    {
        int level = 1;
        while (level < MaxLevel && xp >= TotalXpFor(pet, level + 1)) level++;
        return level;
    }

    /// <summary>0..1 of the way to the next level (1 at the max level).</summary>
    public static double ProgressToNext(PetDef pet, double xp)
    {
        int level = LevelForXp(pet, xp);
        if (level >= MaxLevel) return 1;
        double from = TotalXpFor(pet, level), to = TotalXpFor(pet, level + 1);
        return Math.Clamp((xp - from) / (to - from), 0, 1);
    }

    /// <summary>0.25 at level 1 up to 1 at the max level: how much of its max bonus a pet gives.</summary>
    public static double Strength(int level) =>
        StartingShare + (1 - StartingShare) * (Math.Clamp(level, 1, MaxLevel) - 1) / (MaxLevel - 1);

    public static StatBonus FarmingBonus(PetDef pet, int level)
    {
        double s = Strength(level);
        var max = pet.MaxFarming;
        return new StatBonus(
            (int)Math.Round(max.Fortune * s), (int)Math.Round(max.Speed * s),
            (int)Math.Round(max.Sell * s), (int)Math.Round(max.Xp * s));
    }

    public static FishingBonus FishingBonus(PetDef pet, int level)
    {
        double s = Strength(level);
        var max = pet.MaxFishing;
        return new FishingBonus((int)Math.Round(max.Speed * s), Math.Round(max.Treasure * s, 2), Math.Round(max.DoubleCatch * s, 1),
            Math.Round(max.Creature * s, 2));
    }

    /// <summary>What a pet gives at a level, in words.</summary>
    public static string Describe(PetDef pet, int level)
    {
        var parts = new List<string>();
        if (pet.Skill == PetSkill.Farming && !FarmingBonus(pet, level).IsEmpty) parts.Add(FarmingBonus(pet, level).Describe());
        if (pet.Skill == PetSkill.Fishing && !FishingBonus(pet, level).IsEmpty) parts.Add(FishingBonus(pet, level).Describe());
        if (pet.Perk != PetPerk.None) parts.Add(pet.DescribePerk(Strength(level)));
        return string.Join(", ", parts);
    }

    /// <summary>XP a duplicate drop gives the pet: more for rarer pets.</summary>
    public static double DuplicateXp(PetDef pet) => DuplicateXpPerRarity * (1 + (int)pet.Rarity);
}

/// <summary>Pets: rolling for them, leveling them, the one that's out, and their bonuses.</summary>
public sealed partial class GameEngine
{
    /// <summary>A pet dropped (not raised for ones found while the game was closed).</summary>
    public event Action<PetDrop>? PetFound;

    /// <summary>A pet leveled up (not raised while the game was closed).</summary>
    public event Action<PetLevelUp>? PetLeveledUp;

    public bool OwnsPet(PetDef pet) => State.Pets.Owned.ContainsKey(pet.Id);

    public PetState? PetState(PetDef pet) => State.Pets.Owned.GetValueOrDefault(pet.Id);

    public int PetLevel(PetDef pet) => PetState(pet) is { } state ? Pets.LevelForXp(pet, state.Xp) : 0;

    /// <summary>The pet that's out for a skill, or null.</summary>
    public PetDef? ActivePet(PetSkill skill) =>
        Pets.Find(skill == PetSkill.Farming ? State.Pets.Farming : State.Pets.Fishing) is { } pet && OwnsPet(pet) ? pet : null;

    /// <summary>The pet that's following the farmer now: the fishing pet on a lake, the farming pet at the field.</summary>
    public PetDef? FollowingPet => ActivePet(IsFishing ? PetSkill.Fishing : PetSkill.Farming);

    public int PetsOwned => Pets.All.Count(OwnsPet);

    /// <summary>Takes a pet out (or puts it away if it's out already). Returns false if you don't own it.</summary>
    public bool TogglePet(string id)
    {
        if (Pets.Find(id) is not { } pet || !OwnsPet(pet)) return false;
        bool isOut = ActivePet(pet.Skill)?.Id == pet.Id;
        if (pet.Skill == PetSkill.Farming) State.Pets.Farming = isOut ? null : pet.Id;
        else State.Pets.Fishing = isOut ? null : pet.Id;
        RaiseChanged();
        return true;
    }

    /// <summary>The farming pet's bonus (none if no farming pet is out).</summary>
    public StatBonus PetFarmingBonus =>
        ActivePet(PetSkill.Farming) is { } pet ? Pets.FarmingBonus(pet, PetLevel(pet)) : new StatBonus();

    /// <summary>The fishing pet's bonus (none if no fishing pet is out).</summary>
    public FishingBonus PetFishingBonus =>
        ActivePet(PetSkill.Fishing) is { } pet ? Pets.FishingBonus(pet, PetLevel(pet)) : new FishingBonus();

    /// <summary>How strong an active pet's perk is (0 if no pet with it is out).</summary>
    public double PerkStrength(PetPerk perk) =>
        ActivePet(PetSkill.Farming) is { } pet && pet.Perk == perk ? Pets.Strength(PetLevel(pet)) : 0;

    /// <summary>How much more likely rare finds and farming pets are now (weather and the Harvest Owl).</summary>
    public double LuckMultiplier => Weather.LuckMultiplier * (1 + 0.5 * PerkStrength(PetPerk.Luck));

    /// <summary>Gives XP to the pet that's out for a skill.</summary>
    private void GivePetXp(PetSkill skill, double xp)
    {
        if (xp <= 0 || ActivePet(skill) is not { } pet) return;
        AddPetXp(pet, xp);
    }

    private void AddPetXp(PetDef pet, double xp)
    {
        var state = PetState(pet)!;
        int before = Pets.LevelForXp(pet, state.Xp);
        state.Xp = Math.Min(state.Xp + xp, Pets.MaxXp(pet));
        int after = Pets.LevelForXp(pet, state.Xp);
        if (after > before && !_quiet) PetLeveledUp?.Invoke(new PetLevelUp(pet, before, after));
    }

    /// <summary>Can this pet drop right now, from this crop / on this lake?</summary>
    public bool CanDrop(PetDef pet, CropDef? crop = null, LakeDef? lake = null)
    {
        if (pet.Weather is { } weather && Weather.Kind != weather) return false;
        return pet.Source switch
        {
            PetSource.Crops => crop is not null && (pet.Crops is null || pet.Crops.Contains(crop.Id)),
            PetSource.Catches => lake is not null && (pet.Lake is null || pet.Lake == lake.Id),
            _ => true,
        };
    }

    /// <summary>The chance (0..1) a pet drops on the next crop, pest or catch it can drop from.</summary>
    public double PetChance(PetDef pet) =>
        1.0 / pet.OneIn * (pet.Skill == PetSkill.Farming ? LuckMultiplier : Weather.LuckMultiplier);

    /// <summary>One roll per crop broken, pest squashed or catch: at most one pet, the rarest checked first.</summary>
    private void RollPet(PetSource source, int tile, CropDef? crop = null, LakeDef? lake = null)
    {
        double roll = _rng.NextDouble();
        double chance = 0;
        foreach (var pet in Pets.All.Where(p => p.Source == source).OrderByDescending(p => p.OneIn))
        {
            if (!CanDrop(pet, crop, lake)) continue;
            chance += PetChance(pet);
            if (roll >= chance) continue;
            GivePet(pet, tile);
            return;
        }
    }

    /// <summary>Gives you a pet: new ones go in your collection (and out, if that skill has none out); duplicates become pet XP.</summary>
    public void GivePet(PetDef pet, int tile = -1)
    {
        var pets = State.Pets;
        bool first = !pets.Owned.TryGetValue(pet.Id, out var state);
        double xp = 0;
        if (first)
        {
            pets.Owned[pet.Id] = state = new PetState { Found = 1 };
            if (ActivePet(pet.Skill) is null)
            {
                if (pet.Skill == PetSkill.Farming) pets.Farming = pet.Id;
                else pets.Fishing = pet.Id;
            }
        }
        else
        {
            state!.Found++;
            xp = Pets.DuplicateXp(pet);
            AddPetXp(pet, xp);
        }
        if (!_quiet) PetFound?.Invoke(new PetDrop(pet, first, tile, xp));
        RaiseChanged();
    }

    // ================================================================= pet treats

    /// <summary>Feeds a pet treats from your inventory. Returns how many it ate.</summary>
    public long FeedPet(string petId, string treatId, long count, out string reason)
    {
        reason = "";
        if (Pets.Find(petId) is not { } pet || !OwnsPet(pet))
        {
            reason = "You don't have that pet";
            return 0;
        }
        if (PestItems.TreatXp(treatId) is not { } xpEach)
        {
            reason = "That isn't a pet treat";
            return 0;
        }
        if (PetLevel(pet) >= Pets.MaxLevel)
        {
            reason = $"{pet.Name} is already level {Pets.MaxLevel}";
            return 0;
        }
        long have = GetItem(treatId);
        if (have <= 0)
        {
            reason = $"You have no {Items.Get(treatId).Name}";
            return 0;
        }
        // Don't waste treats past the max level.
        double needed = Pets.MaxXp(pet) - PetState(pet)!.Xp;
        long useful = (long)Math.Ceiling(needed / xpEach);
        long eaten = Math.Min(Math.Min(count, have), useful);
        AddItem(Items.Get(treatId), -eaten);
        AddPetXp(pet, eaten * xpEach);
        RaiseChanged();
        return eaten;
    }
}
