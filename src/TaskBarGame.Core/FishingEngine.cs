namespace TaskBarGame.Core;

/// <summary>What came up on one catch.</summary>
/// <param name="Count">How many (2 on a double catch).</param>
/// <param name="Treasure">A treasure catch (a crafting material).</param>
/// <param name="Great">A rare "Great catch!" treasure.</param>
/// <param name="First">The first one ever caught: new in the catch log.</param>
/// <param name="Bait">The bait used up on this catch, or null.</param>
/// <param name="BaitRanOut">That was the last of the chosen bait.</param>
/// <param name="AutoSoldCoins">Coins from selling it straight away (auto-sell is on for it).</param>
/// <param name="Creature">A lake creature was landed: <paramref name="Item"/> is its drop.</param>
/// <param name="Quality">How good the fish is (Normal for everything that isn't a fish).</param>
/// <param name="QualityCoins">The collector's coin bonus for a Fine, Prize or Record fish.</param>
/// <param name="NewTrophy">The first fish of this grade (or better) of its kind: it goes on the trophy wall.</param>
public sealed record CatchResult(
    ItemDef Item,
    long Count,
    double FishingXp,
    bool Treasure,
    bool Great,
    bool First,
    ItemDef? Bait,
    bool BaitRanOut = false,
    long AutoSoldCoins = 0,
    CreatureCatch? Creature = null,
    CatchQuality Quality = CatchQuality.Normal,
    long QualityCoins = 0,
    bool NewTrophy = false);

/// <summary>A fish collection reached a new tier.</summary>
public sealed record FishCollectionTierUp(FishingItemDef Fish, int NewTier);

/// <summary>A lake creature, and its chance per catch on a lake right now (0 when it can't turn up).</summary>
public sealed record CreatureChance(LakeCreatureDef Creature, double Percent, bool Unlocked);

/// <summary>One line of "What's biting": an item, its chance per catch and the level it needs.</summary>
public sealed record BiteChance(CatchEntry Entry, double Percent, bool Unlocked);

/// <summary>Fishing: where the farmer is, catching, treasure, bait, the Fishing skill, trades and boat trips.</summary>
public sealed partial class GameEngine
{
    /// <summary>Average seconds for a fish to bite with no Fishing Speed.</summary>
    public const double BaseWaitSeconds = 12;

    /// <summary>Seconds of every catch spent casting, on the bite and reeling in (see <see cref="AnglerAgent"/>).</summary>
    public const double CatchOverheadSeconds = AnglerAgent.CastDuration + AnglerAgent.BiteDuration
        + AnglerAgent.ReelDuration + AnglerAgent.RestDuration;

    /// <summary>Treasure Chance everyone has, in percent.</summary>
    public const double BaseTreasureChance = 3;

    /// <summary>A catch was reeled in (not raised for ones caught while the game was closed).</summary>
    public event Action<CatchResult>? Caught;

    /// <summary>The farmer went somewhere else (the field or a lake).</summary>
    public event Action? Travelled;

    /// <summary>A fish collection reached a new tier (not raised while the game was closed).</summary>
    public event Action<FishCollectionTierUp>? FishCollectionTierReached;

    public int FishingLevel => FishingSkill.LevelForXp(State.Fishing.Xp);

    // ================================================================= where the farmer is

    /// <summary>"field", or the id of the lake the farmer is fishing on.</summary>
    public string Location => State.Fishing.Location;

    /// <summary>The lake the farmer is on, or null while they're at the field.</summary>
    public LakeDef? CurrentLake => Places.FindLake(State.Fishing.Location);

    public bool IsFishing => CurrentLake is not null;

    /// <summary>Where "Go fishing" goes: the lake you fished on last.</summary>
    public LakeDef LastLake => Places.FindLake(State.Fishing.LastLake) is { } lake && CanReach(lake) ? lake : Places.WillowLake;

    /// <summary>Lakes on your island are always open; others need their boat trip first.</summary>
    public bool CanReach(LakeDef lake) => !lake.IsOnAnotherIsland || State.Fishing.BoatTrips.Contains(lake.Id);

    /// <summary>Sends the farmer to the field (<see cref="Places.Field"/>) or a lake you can reach.</summary>
    public bool TravelTo(string place, out string reason)
    {
        reason = "";
        if (place == State.Fishing.Location) return true;
        if (place != Places.Field)
        {
            if (Places.FindLake(place) is not { } lake)
            {
                reason = "There's no such place";
                return false;
            }
            if (!CanReach(lake))
            {
                reason = $"Buy the boat trip to {lake.Island} first";
                return false;
            }
        }
        State.Fishing.Location = place;
        State.Fishing.HotspotLeft = 0; // a hotspot stays on its own lake
        if (place != Places.Field) State.Fishing.LastLake = place;
        if (!_quiet) Travelled?.Invoke();
        RaiseChanged();
        return true;
    }

    public bool CanBuyBoatTrip(LakeDef lake, out string reason)
    {
        if (!lake.IsOnAnotherIsland || State.Fishing.BoatTrips.Contains(lake.Id))
        {
            reason = "Already open";
            return false;
        }
        if (State.Coins < lake.BoatTripCost)
        {
            reason = $"Needs {lake.BoatTripCost - State.Coins:N0} more coins";
            return false;
        }
        reason = "";
        return true;
    }

    /// <summary>Pays for the boat trip to a lake on another island. You can travel there for free after that.</summary>
    public bool BuyBoatTrip(LakeDef lake, out string reason)
    {
        if (!CanBuyBoatTrip(lake, out reason)) return false;
        State.Coins -= lake.BoatTripCost;
        State.Fishing.BoatTrips.Add(lake.Id);
        RaiseChanged();
        return true;
    }

    // ================================================================= equipment & stats

    public int RodTier => State.Fishing.Rod;

    public int GetFishingArmourTier(ArmourSlot slot) => State.Fishing.Armour.GetValueOrDefault(slot);

    /// <summary>The tier of the hook, line or sinker on your rod (0 = none).</summary>
    public int GetRodPartTier(string slot) => State.Fishing.Parts.GetValueOrDefault(slot);

    /// <summary>The best fishing armour set you're wearing all four pieces of (0 = none).</summary>
    public int FullFishingSetTier => Armour.Slots.Min(GetFishingArmourTier);

    /// <summary>The bait that's chosen, or null.</summary>
    public ItemDef? ChosenBait => State.Fishing.Bait is { } id && Baits.IsBait(id) ? Items.Get(id) : null;

    /// <summary>The bait the next catch will use: the chosen one, if you have any left.</summary>
    public ItemDef? ActiveBait => ChosenBait is { } bait && GetItem(bait) > 0 ? bait : null;

    /// <summary>Chooses a bait (null = none). It's used up one per catch while you have some.</summary>
    public void SetBait(string? itemId)
    {
        State.Fishing.Bait = Baits.IsBait(itemId) ? itemId : null;
        RaiseChanged();
    }

    /// <summary>Where your fishing stats come from, for the Fishing tab.</summary>
    public IReadOnlyList<(string Source, FishingBonus Bonus)> FishingSources()
    {
        var sources = new List<(string, FishingBonus)>
        {
            ("Everyone", new FishingBonus(Treasure: BaseTreasureChance,
                Creature: FishingLevel >= LakeCreatures.FishingLevel ? LakeCreatures.BaseChance : 0)),
            ($"Fishing Level {FishingLevel}", FishingSkill.Bonus(FishingLevel)),
            (Rods.Name(RodTier), Rods.Bonus(RodTier)),
        };
        foreach (var slot in RodParts.Slots)
            sources.Add((RodParts.Name(slot, GetRodPartTier(slot)), RodParts.Bonus(slot, GetRodPartTier(slot))));
        foreach (var slot in Armour.Slots)
            sources.Add((FishingArmour.Name(slot, GetFishingArmourTier(slot)), FishingArmour.Bonus(GetFishingArmourTier(slot))));
        sources.Add(($"{FishingArmour.SetName(FullFishingSetTier)} set bonus", FishingArmour.SetBonus(FullFishingSetTier)));
        if (TrophySpeed > 0) sources.Add(($"Trophy wall ({State.Fishing.Trophies.Count(t => t.Value >= CatchQuality.Prize)} trophies)", new FishingBonus(Speed: TrophySpeed)));
        int tiers = FishCollectionTiers;
        sources.Add(($"Fish collections ({tiers} tier{(tiers == 1 ? "" : "s")})", new FishingBonus(Treasure: tiers * FishCollections.TreasurePerTier)));
        if (ActiveBait is { } bait) sources.Add((bait.Name, Baits.Bonus[bait.Id]));
        sources.Add(($"{Weather.Name} (weather)", Weather.Fishing));
        if (HotspotAt is not null) sources.Add(($"Hotspot ({Math.Ceiling(HotspotSecondsLeft / 60):0}m left)", Hotspots.Bonus));
        if (ActivePet(PetSkill.Fishing) is { } pet) sources.Add(($"{pet.Name}, level {PetLevel(pet)} (pet)", PetFishingBonus));
        return sources.Where(s => !s.Item2.IsEmpty).ToList();
    }

    public FishingBonus FishingStats
    {
        get
        {
            var total = new FishingBonus();
            foreach (var (_, bonus) in FishingSources()) total += bonus;
            return total;
        }
    }

    public int FishingSpeed => FishingStats.Speed;

    /// <summary>Chance in percent that a catch is treasure.</summary>
    public double TreasureChance => Math.Min(100, FishingStats.Treasure);

    /// <summary>Chance in percent that a (non-treasure) catch comes up two at a time.</summary>
    public double DoubleCatchChance => Math.Min(100, FishingStats.DoubleCatch);

    /// <summary>
    /// Chance in percent that a catch is a lake creature, wherever one can turn up (from
    /// <see cref="LakeCreatures.FishingLevel"/>). See <see cref="CreatureChanceAt"/> for one lake.
    /// </summary>
    public double CreatureChance => FishingLevel < LakeCreatures.FishingLevel ? 0 : Math.Clamp(FishingStats.Creature, 0, 100);

    /// <summary>Creature Chance on a lake now: 0 if no creature there can turn up at your level, in this weather.</summary>
    public double CreatureChanceAt(LakeDef lake) => LakeCreatures.In(lake).Any(IsRising) ? CreatureChance : 0;

    /// <summary>Whether a creature can turn up now: your Fishing level is high enough, and it's the right weather.</summary>
    public bool IsRising(LakeCreatureDef creature) =>
        creature.FishingLevel <= FishingLevel && (creature.Weather is null || creature.Weather == Weather.Kind);

    /// <summary>Every creature of a lake, with its chance per catch now.</summary>
    public IReadOnlyList<CreatureChance> CreatureChances(LakeDef lake)
    {
        var creatures = LakeCreatures.In(lake).ToList();
        double total = creatures.Where(IsRising).Sum(c => c.Weight);
        double chance = CreatureChanceAt(lake);
        return creatures
            .Select(c => new CreatureChance(c, IsRising(c) && total > 0 ? c.Weight / total * chance : 0, IsRising(c)))
            .ToList();
    }

    /// <summary>
    /// Makes the next catch this lake creature, whatever the rolls (for the screenshot tour). It's
    /// used up by that catch, and ignored if the creature doesn't live in the lake fished on.
    /// </summary>
    public LakeCreatureDef? NextCatchCreature { get; set; }

    /// <summary>The chance in percent that a fish is this grade, at your Fishing level.</summary>
    public double QualityChance(CatchQuality quality) => CatchQualities.Chance(quality, FishingLevel);

    private CatchQuality RollQuality()
    {
        double roll = _rng.NextDouble() * 100;
        foreach (var grade in CatchQualities.Grades.Reverse())
        {
            double chance = QualityChance(grade);
            if (roll < chance) return grade;
            roll -= chance;
        }
        return CatchQuality.Normal;
    }

    /// <summary>The best grade of a fish you've ever caught (Normal if none better).</summary>
    public CatchQuality BestQuality(ItemDef item) => State.Fishing.Trophies.GetValueOrDefault(item.Id);

    /// <summary>Fishing Speed from the trophy wall: every Prize and Record fish you've ever caught.</summary>
    public int TrophySpeed => State.Fishing.Trophies.Values.Sum(CatchQualities.TrophySpeed);

    /// <summary>How many of a lake creature you've landed.</summary>
    public long TimesLanded(LakeCreatureDef creature) => State.Fishing.Creatures.GetValueOrDefault(creature.Id);

    /// <summary>Average seconds for a fish to bite: <see cref="BaseWaitSeconds"/> ÷ (1 + Fishing Speed ÷ 100).</summary>
    public double AverageWaitSeconds => BaseWaitSeconds / (1 + Math.Max(0, FishingSpeed) / 100.0);

    /// <summary>Average seconds from one catch to the next (counting the time spent fighting creatures).</summary>
    public double CatchCycleSeconds => AverageWaitSeconds + CatchOverheadSeconds
        + CreatureChanceAt(CurrentLake ?? LastLake) / 100 * LakeCreatures.FightSeconds;

    public double CatchesPerHour => 3600 / CatchCycleSeconds;

    // ================================================================= what's biting

    /// <summary>Whether something bites now: your Fishing level is high enough, and it's the right weather.</summary>
    public bool IsBiting(CatchEntry entry) =>
        entry.FishingLevel <= FishingLevel && (entry.Weather is null || entry.Weather == Weather.Kind);

    /// <summary>Everything that can bite on a lake, with its chance per catch now (your Fishing level and the weather).</summary>
    public IReadOnlyList<BiteChance> BiteChances(LakeDef lake)
    {
        var biting = lake.Catches.Where(IsBiting).ToList();
        double total = biting.Sum(c => c.Weight);
        double notTreasure = (1 - CreatureChanceAt(lake) / 100) * (1 - TreasureChance / 100);
        return lake.Catches
            .Select(c => new BiteChance(c, IsBiting(c) && total > 0 ? c.Weight / total * notTreasure * 100 : 0, IsBiting(c)))
            .ToList();
    }

    /// <summary>Chance in percent of each treasure per catch (on <paramref name="lake"/>, where creatures take some catches).</summary>
    public IReadOnlyList<(TreasureEntry Entry, double Percent)> TreasureChances(LakeDef? lake = null)
    {
        double total = Places.Treasure.Sum(t => t.Weight);
        double notCreature = 1 - CreatureChanceAt(lake ?? CurrentLake ?? LastLake) / 100;
        return Places.Treasure.Select(t => (t, t.Weight / total * TreasureChance * notCreature)).ToList();
    }

    /// <summary>The average Market value of the drops from one creature.</summary>
    private double CreatureValue(LakeCreatureDef creature) =>
        (creature.LootMin + creature.LootMax) / 2.0 * MarketPrice(creature.Loot)
        + (creature.RareLoot is { } rare ? MarketPrice(rare) / creature.RareOneIn : 0);

    /// <summary>
    /// Roughly how many coins an hour fishing on a lake makes if you sold every catch to the Market
    /// (with your Fishing Speed, Treasure Chance and Double Catch).
    /// </summary>
    public double FishingCoinsPerHour(LakeDef lake)
    {
        double perCatch = BiteChances(lake).Sum(b => b.Percent / 100 * MarketPrice(b.Entry.Item))
            * (1 + DoubleCatchChance / 100)
            + TreasureChances(lake).Sum(t => t.Percent / 100 * MarketPrice(t.Entry.Item))
            + CreatureChances(lake).Sum(c => c.Percent / 100 * CreatureValue(c.Creature));
        return perCatch * CatchesPerHour;
    }

    /// <summary>How many of an item you've ever caught.</summary>
    public long TimesCaught(ItemDef item) => State.Fishing.Caught.GetValueOrDefault(item.Id);

    /// <summary>A fish's collection tier: how many of it you've ever caught, against its thresholds.</summary>
    public int FishCollectionTier(FishingItemDef fish) => FishCollections.TierFor(fish, TimesCaught(Items.Of(fish)));

    /// <summary>Every fish collection's tiers added up (each gives <see cref="FishCollections.TreasurePerTier"/>% Treasure Chance).</summary>
    public int FishCollectionTiers => FishCollections.Fish.Sum(FishCollectionTier);

    // ================================================================= auto-sell

    /// <summary>Sell this fishing item to the Market as soon as it's caught (bait never is).</summary>
    public bool IsAutoSelling(ItemDef item) =>
        item.Crop is { } crop ? item.Kind == ItemKind.Crop && IsAutoSelling(crop)
            : item.Kind != ItemKind.Bait && State.Settings.AutoSellItems.Contains(item.Id);

    public void SetAutoSell(ItemDef item, bool autoSell)
    {
        if (item.Crop is { } crop)
        {
            SetAutoSell(crop, autoSell);
            return;
        }
        if (autoSell && item.Kind != ItemKind.Bait) State.Settings.AutoSellItems.Add(item.Id);
        else State.Settings.AutoSellItems.Remove(item.Id);
        RaiseChanged();
    }

    // ================================================================= Rusty Rowan's trades you can make

    /// <summary>
    /// Junk shop trades you could make right now, apart from bait (which is nearly always ready):
    /// the treasure and clothes.
    /// </summary>
    public IEnumerable<TradeDef> ReadyJunkTrades() =>
        Trades.From(TradeSource.JunkShop).Where(t => t.Result?.Kind != ItemKind.Bait && MaxTrades(t) > 0);

    // ================================================================= catching

    /// <summary>
    /// Reels in one catch on the lake the farmer is on (nothing at the field). Uses up one bait if
    /// one is chosen, rolls for treasure, then for what bit, and maybe a double catch.
    /// </summary>
    public CatchResult? Catch() => CurrentLake is { } lake ? CatchInternal(lake) : null;

    private CatchResult CatchInternal(LakeDef lake)
    {
        int levelBefore = FishingLevel;

        // The bait counts for this catch, then it's used up.
        double treasureChance = TreasureChance, doubleChance = DoubleCatchChance, creatureChance = CreatureChanceAt(lake);
        var bait = ActiveBait;
        if (bait is not null) AddItem(bait, -1);

        ItemDef item;
        long count = 1;
        double xp;
        bool treasure = false, great = false;
        var quality = CatchQuality.Normal;
        CreatureCatch? creature = null;
        var forced = NextCatchCreature is { } next && LakeCreatures.In(lake).Contains(next) ? next : null;
        NextCatchCreature = null;
        if (forced is not null || (creatureChance > 0 && _rng.NextDouble() * 100 < creatureChance))
        {
            // A lake creature: it always drops its loot, and sometimes something rarer.
            var def = forced ?? Pick(LakeCreatures.In(lake).Where(IsRising).ToList(), c => c.Weight);
            item = def.Loot;
            count = Math.Min(def.LootMax, def.LootMin + (int)(_rng.NextDouble() * (def.LootMax - def.LootMin + 1)));
            xp = def.Xp;
            ItemDef? rare = def.RareLoot is { } r && _rng.NextDouble() * def.RareOneIn < 1 ? r : null;
            if (rare is not null)
            {
                AddItem(rare, 1);
                State.Fishing.Caught[rare.Id] = TimesCaught(rare) + 1;
            }
            long landed = TimesLanded(def);
            State.Fishing.Creatures[def.Id] = landed + 1;
            creature = new CreatureCatch(def, count, rare, landed == 0);
        }
        else if (_rng.NextDouble() * 100 < treasureChance)
        {
            var entry = Pick(Places.Treasure, t => t.Weight);
            item = entry.Item;
            xp = entry.Xp;
            treasure = true;
            great = entry.Great;
        }
        else
        {
            var entry = Pick(lake.Catches.Where(IsBiting).ToList(), c => c.Weight);
            item = entry.Item;
            if (_rng.NextDouble() * 100 < doubleChance) count = 2;
            xp = entry.Xp * count;
            if (item.Kind == ItemKind.Fish)
            {
                quality = RollQuality();
                xp *= CatchQualities.XpMultiplier(quality);
            }
        }

        bool first = TimesCaught(item) == 0;
        var fish = FishCollections.Has(item.Id) ? item.Fishing : null;
        int tierBefore = fish is null ? 0 : FishCollectionTier(fish);
        AddItem(item, count);
        State.Fishing.Caught[item.Id] = TimesCaught(item) + count;
        State.Fishing.Xp += xp;
        GivePetXp(PetSkill.Fishing, xp);
        State.Fishing.Catches++;
        if (treasure) State.Fishing.Treasures++;

        // Auto-sell (what isn't locked or kept for upgrades).
        long soldCoins = 0;
        if (IsAutoSelling(item))
        {
            long sell = Math.Min(count, SellableAmount(item));
            if (sell > 0) soldCoins = SellToMarket(item, sell);
        }

        // Fish collection tiers: Fishing XP now, and Treasure Chance for good.
        int tierAfter = fish is null ? 0 : FishCollectionTier(fish);
        for (int tier = tierBefore + 1; tier <= tierAfter; tier++)
            State.Fishing.Xp += (double)tier * FishCollections.FishingXpPerTier;

        bool ranOut = bait is not null && GetItem(bait) == 0;
        // A Fine, Prize or Record fish: a collector pays a bonus, and the first of its grade goes on the trophy wall.
        long qualityCoins = 0;
        bool newTrophy = false;
        if (quality != CatchQuality.Normal)
        {
            qualityCoins = (long)Math.Round(MarketPrice(item) * CatchQualities.CoinMultiplier(quality));
            State.Coins += qualityCoins;
            State.Stats.CoinsEarned += qualityCoins;
            if (quality > BestQuality(item))
            {
                State.Fishing.Trophies[item.Id] = quality;
                newTrophy = true;
            }
        }

        var result = new CatchResult(item, count, xp, treasure, great, first, bait, ranOut, soldCoins, creature,
            quality, qualityCoins, newTrophy);
        if (!_quiet)
        {
            Caught?.Invoke(result);
            for (int tier = tierBefore + 1; tier <= tierAfter; tier++)
                FishCollectionTierReached?.Invoke(new FishCollectionTierUp(fish!, tier));
            RaiseChanged();
        }
        RollPet(PetSource.Catches, -1, lake: lake);
        if (FishingLevel > levelBefore) OnFishingLevelUp(levelBefore, FishingLevel);
        return result;
    }

    private T Pick<T>(IReadOnlyList<T> entries, Func<T, int> weight)
    {
        double roll = _rng.NextDouble() * entries.Sum(weight);
        foreach (var entry in entries)
        {
            roll -= weight(entry);
            if (roll < 0) return entry;
        }
        return entries[^1];
    }

    private void OnFishingLevelUp(int oldLevel, int newLevel)
    {
        long coins = 0;
        for (int level = oldLevel + 1; level <= newLevel; level++)
            coins += (long)level * FishingSkill.CoinRewardPerLevel;
        State.Coins += coins;

        bool NewAt(int level) => level > oldLevel && level <= newLevel;
        var rewards = new List<string>
        {
            $"+{(newLevel - oldLevel) * FishingSkill.SpeedPerLevel} Fishing Speed",
        };
        double doubleCatch = FishingSkill.Bonus(newLevel).DoubleCatch - FishingSkill.Bonus(oldLevel).DoubleCatch;
        if (doubleCatch > 0) rewards.Add($"+{doubleCatch:0.##}% Double Catch");
        rewards.Add($"+{coins:N0} coins");
        foreach (var lake in Places.Lakes)
        foreach (var entry in lake.Catches.Where(c => NewAt(c.FishingLevel)))
            rewards.Add($"New catch at {lake.Name}: {entry.Item.Name}");
        if (NewAt(LakeCreatures.FishingLevel)) rewards.Add($"Lake creatures: +{LakeCreatures.BaseChance:0.##}% Creature Chance");
        foreach (var creature in LakeCreatures.All.Where(c => NewAt(c.FishingLevel)))
            rewards.Add($"New lake creature: {creature.Name} ({creature.Where}{(creature.Weather is { } w ? ", " + Weathers.Get(w).Name.ToLowerInvariant() : "")})");
        foreach (var recipe in Recipes.All.Where(r => r.IsFishing && NewAt(r.FishingLevel)))
            rewards.Add($"{recipe.ResultName} to craft");
        foreach (var trade in Trades.From(TradeSource.BaitTable).Where(t => NewAt(t.FishingLevel)))
            rewards.Add($"{trade.Result!.Name} at the bait table");

        if (!_quiet)
        {
            LeveledUp?.Invoke(new LevelUp(SkillKind.Fishing, oldLevel, newLevel, rewards));
            RaiseChanged();
        }
    }

    /// <summary>Fishing while the game was closed: catches at <see cref="OfflineEfficiency"/> speed.</summary>
    private void FishOffline(LakeDef lake, double seconds, OfflineReport report)
    {
        State.Fishing.HotspotLeft = 0; // hotspots only come while you watch
        double xpBefore = State.Fishing.Xp;
        long treasuresBefore = State.Fishing.Treasures;
        long coinsBefore = State.Coins;
        long catches = 0;
        double remaining = seconds, owed = 0;
        while (remaining > 0)
        {
            // The weather changes part-way through: fish in stretches, each in the weather of the time.
            double stretch = Math.Min(remaining, State.Weather.SecondsLeft);
            owed += stretch / CatchCycleSeconds * OfflineEfficiency;
            long now = (long)Math.Floor(owed);
            owed -= now;
            for (long i = 0; i < now; i++)
            {
                var result = CatchInternal(lake);
                report.FishCaught += result.Count;
                if (result.Creature is not null) report.CreaturesLanded++;
                report.Caught[result.Item.Id] = report.Caught.GetValueOrDefault(result.Item.Id) + result.Count;
                if (result.BaitRanOut) report.BaitRanOut = result.Bait!.Name;
            }
            catches += now;
            report.WeatherChanges += WeatherTick(stretch);
            remaining -= stretch;
        }
        report.Catches = catches;
        report.FishingXp = State.Fishing.Xp - xpBefore;
        report.Treasures = State.Fishing.Treasures - treasuresBefore;
        report.Coins = State.Coins - coinsBefore;
    }

    // ================================================================= trades: bait and Rusty Rowan

    /// <summary>Rusty Rowan's shop opens once you've bought the boat trip to Driftwood Cove.</summary>
    public bool IsJunkShopOpen => State.Fishing.BoatTrips.Contains(Places.DriftwoodCove.Id);

    public bool OwnsFishingCosmetic(string id) => State.Fishing.OwnedCosmetics.Contains(id);

    public bool CanTrade(TradeDef trade, out string reason)
    {
        if (trade.Source == TradeSource.JunkShop && !IsJunkShopOpen)
        {
            reason = $"Buy the boat trip to {Places.DriftwoodCove.Island} first";
            return false;
        }
        if (FishingLevel < trade.FishingLevel)
        {
            reason = $"Needs Fishing Level {trade.FishingLevel}";
            return false;
        }
        if (trade.Cosmetic is { } cosmetic && OwnsFishingCosmetic(cosmetic))
        {
            reason = "Already yours";
            return false;
        }
        foreach (var ingredient in trade.Cost)
        {
            long have = GetItem(ingredient.ItemId);
            if (have < ingredient.Count)
            {
                reason = $"Needs {ingredient.Count - have:N0} more {ingredient.Item.Name}";
                return false;
            }
        }
        if (State.Coins < trade.Coins)
        {
            reason = $"Needs {trade.Coins - State.Coins:N0} more coins";
            return false;
        }
        reason = "";
        return true;
    }

    /// <summary>How many times in a row you could make a trade right now.</summary>
    public long MaxTrades(TradeDef trade)
    {
        if (!CanTrade(trade, out _)) return 0;
        if (trade.IsOneOff) return 1;
        long times = long.MaxValue;
        foreach (var ingredient in trade.Cost)
            times = Math.Min(times, GetItem(ingredient.ItemId) / ingredient.Count);
        if (trade.Coins > 0) times = Math.Min(times, State.Coins / trade.Coins);
        return times == long.MaxValue ? 1 : times;
    }

    /// <summary>Makes a trade up to <paramref name="times"/> times. Returns how many times it was made.</summary>
    public long Trade(TradeDef trade, long times, out string reason)
    {
        reason = "";
        if (times <= 0) return 0;
        if (!CanTrade(trade, out reason)) return 0;
        long made = Math.Min(times, MaxTrades(trade));
        if (made <= 0) return 0;

        foreach (var ingredient in trade.Cost)
            AddItem(ingredient.Item, -ingredient.Count * made);
        State.Coins -= trade.Coins * made;
        if (trade.Result is { } result) AddItem(result, (long)trade.ResultCount * made);
        if (trade.Cosmetic is { } cosmetic) State.Fishing.OwnedCosmetics.Add(cosmetic);

        RaiseChanged();
        return made;
    }
}
