using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class LakeCreatureTests
{
    private static GameEngine AtLake(Random rng, LakeDef lake, int fishingLevel)
    {
        var engine = new GameEngine(GameState.CreateNew(), rng);
        engine.State.Fishing.Xp = FishingSkill.TotalXpFor(fishingLevel);
        engine.State.Coins = lake.BoatTripCost;
        if (lake.IsOnAnotherIsland) Assert.True(engine.BuyBoatTrip(lake, out _));
        Assert.True(engine.TravelTo(lake.Id, out _));
        engine.SetWeather(WeatherKind.Clear, seconds: 3600);
        return engine;
    }

    [Fact]
    public void Every_creature_has_its_own_id_a_lake_a_picture_and_real_loot()
    {
        var sheet = SpriteSheet.LoadDefault();
        Assert.Equal(LakeCreatures.All.Count, LakeCreatures.All.Select(c => c.Id).Distinct().Count());
        Assert.All(LakeCreatures.All, c =>
        {
            Assert.True(c.LakeId is null || Places.FindLake(c.LakeId) is not null, c.Name);
            Assert.True(sheet.Contains(c.Shape), $"{c.Name} has no '{c.Shape}' sprite");
            Assert.True(Items.TryGet(c.LootItemId, out _), c.Name);
            Assert.True(c.RareItemId is null || (Items.TryGet(c.RareItemId, out _) && c.RareOneIn > 0), c.Name);
            Assert.InRange(c.LootMin, 1, c.LootMax);
            Assert.True(c.FishingLevel >= LakeCreatures.FishingLevel);
        });
        Assert.All(LakeCreatures.Drops, d =>
        {
            Assert.Equal(ItemKind.CreatureLoot, Items.Get(d.Id).Kind);
            Assert.True(sheet.Contains(d.Sprite), $"{d.Name} has no '{d.Sprite}' sprite");
        });
        // Every drop comes from some creature.
        Assert.All(LakeCreatures.Drops, d => Assert.Contains(LakeCreatures.All, c => c.LootItemId == d.Id));
        // Both lakes have a creature from Fishing 5 to 8.
        Assert.All(Places.Lakes, l => Assert.Contains(LakeCreatures.In(l), c => c.FishingLevel <= 8 && c.Weather is null));
    }

    [Fact]
    public void No_creatures_before_Fishing_5()
    {
        var engine = AtLake(new FixedRandom(0.0001), Places.WillowLake, fishingLevel: 4);
        engine.State.Fishing.Rod = 5;
        Assert.Equal(0, engine.CreatureChance);
        Assert.Null(engine.Catch()!.Creature);
        Assert.All(engine.CreatureChances(Places.WillowLake), c => Assert.Equal(0, c.Percent));
    }

    [Fact]
    public void Creature_Chance_comes_from_the_base_rods_bait_and_weather()
    {
        var engine = AtLake(new FixedRandom(0.5), Places.WillowLake, fishingLevel: 10);
        Assert.Equal(LakeCreatures.BaseChance, engine.CreatureChance, 6);

        engine.State.Fishing.Rod = 5;
        Assert.Equal(LakeCreatures.BaseChance + Rods.Bonus(5).Creature, engine.CreatureChance, 6);

        engine.State.Inventory[FishingItems.RumbleBait.Id] = 10;
        engine.SetBait(FishingItems.RumbleBait.Id);
        Assert.Equal(LakeCreatures.BaseChance + Rods.Bonus(5).Creature + 5, engine.CreatureChance, 6);

        engine.SetWeather(WeatherKind.Thunderstorm, seconds: 600);
        Assert.Equal(LakeCreatures.BaseChance + Rods.Bonus(5).Creature + 5 + Weathers.Get(WeatherKind.Thunderstorm).Fishing.Creature,
            engine.CreatureChance, 6);
    }

    [Fact]
    public void Every_rod_brings_up_at_least_as_many_creatures_as_the_last()
    {
        for (int tier = 2; tier <= Rods.MaxTier; tier++)
            Assert.True(Rods.Bonus(tier).Creature >= Rods.Bonus(tier - 1).Creature);
        Assert.True(Rods.Bonus(Rods.MaxTier).Creature > 0);
    }

    [Fact]
    public void A_creature_gives_its_loot_and_Fishing_XP_and_goes_in_the_log()
    {
        // 0.01: a creature, the first that can turn up at Willow Lake at Fishing 5 (the Bog Lurker).
        var engine = AtLake(new FixedRandom(0.01), Places.WillowLake, fishingLevel: 5);
        double xpBefore = engine.State.Fishing.Xp;

        var result = engine.Catch()!;

        Assert.NotNull(result.Creature);
        Assert.Same(LakeCreatures.BogLurker, result.Creature!.Creature);
        Assert.True(result.Creature.FirstTime);
        Assert.Equal(LakeCreatures.LurkerHide.Id, result.Item.Id);
        Assert.InRange(result.Count, LakeCreatures.BogLurker.LootMin, LakeCreatures.BogLurker.LootMax);
        Assert.Equal(result.Count, engine.GetItem(LakeCreatures.LurkerHide.Id));
        Assert.Equal(LakeCreatures.BogLurker.Xp, engine.State.Fishing.Xp - xpBefore, 6);
        Assert.Equal(1, engine.TimesLanded(LakeCreatures.BogLurker));
        Assert.False(result.Treasure);

        Assert.False(engine.Catch()!.Creature!.FirstTime);
        Assert.Equal(2, engine.TimesLanded(LakeCreatures.BogLurker));
    }

    [Fact]
    public void Weather_creatures_only_rise_in_their_weather()
    {
        var engine = AtLake(new FixedRandom(0.5), Places.WillowLake, fishingLevel: 20);
        Assert.Equal(0, engine.CreatureChances(Places.WillowLake).Single(c => c.Creature == LakeCreatures.Mistwisp).Percent);

        engine.SetWeather(WeatherKind.Fog, seconds: 600);
        var chances = engine.CreatureChances(Places.WillowLake);
        Assert.True(chances.Single(c => c.Creature == LakeCreatures.Mistwisp).Percent > 0);
        Assert.Equal(engine.CreatureChance, chances.Sum(c => c.Percent), 6);
        Assert.DoesNotContain(chances, c => c.Creature.LakeId == Places.DriftwoodCove.Id);
    }

    [Fact]
    public void Creatures_take_their_share_from_fish_and_treasure()
    {
        var engine = AtLake(new FixedRandom(0.5), Places.DriftwoodCove, fishingLevel: 15);
        double fish = engine.BiteChances(Places.DriftwoodCove).Sum(b => b.Percent);
        double treasure = engine.TreasureChances(Places.DriftwoodCove).Sum(t => t.Percent);
        double creatures = engine.CreatureChances(Places.DriftwoodCove).Sum(c => c.Percent);
        Assert.True(creatures > 0);
        Assert.Equal(100, fish + treasure + creatures, 6);
    }

    [Fact]
    public void The_rarest_creatures_sometimes_bring_up_a_great_treasure()
    {
        var engine = AtLake(new FixedRandom(0.999), Places.DriftwoodCove, fishingLevel: 25);
        engine.State.Fishing.Rod = 5;
        // Rolls: a creature (0.0), which one (0.999: the last that can turn up at the cove in clear
        // weather, the Driftmaw), how much loot (0.0), and the rare drop (0.0).
        var lucky = new GameEngine(engine.State, new SequenceRandom(0.0, 0.999, 0.0, 0.0));
        lucky.SetWeather(WeatherKind.Clear, seconds: 600);
        var result = lucky.Catch()!;
        Assert.Same(LakeCreatures.Driftmaw, result.Creature!.Creature);
        Assert.Equal(FishingItems.TideGem.Id, result.Creature.RareDrop?.Id);
        Assert.Equal(1, lucky.GetItem(FishingItems.TideGem.Id));
        Assert.Equal(1, lucky.TimesCaught(Items.Of(FishingItems.TideGem)));
    }

    [Fact]
    public void The_angler_fights_a_creature_before_reeling_in_its_loot()
    {
        var engine = AtLake(new FixedRandom(0.01), Places.WillowLake, fishingLevel: 5);
        var angler = new AnglerAgent(new FixedRandom(0.5));
        var surfaced = new List<CatchResult>();
        var caught = new List<CatchResult>();
        angler.CreatureSurfaced += surfaced.Add;
        angler.Caught += caught.Add;

        while (angler.Phase != AnglerPhase.Fighting) angler.Tick(0.1, engine);
        Assert.Single(surfaced);
        Assert.Empty(caught);
        Assert.True(angler.LineOut);

        for (double t = 0; t < LakeCreatures.FightSeconds + 0.2; t += 0.1) angler.Tick(0.1, engine);
        Assert.Equal(AnglerPhase.Reeling, angler.Phase);
        Assert.Same(surfaced[0], Assert.Single(caught));
    }

    [Fact]
    public void Fights_count_in_the_time_between_catches()
    {
        var engine = AtLake(new FixedRandom(0.5), Places.WillowLake, fishingLevel: 10);
        double expected = engine.AverageWaitSeconds + GameEngine.CatchOverheadSeconds
                          + engine.CreatureChance / 100 * LakeCreatures.FightSeconds;
        Assert.Equal(expected, engine.CatchCycleSeconds, 6);
    }

    [Fact]
    public void Creature_loot_makes_Rumble_Bait()
    {
        var engine = AtLake(new FixedRandom(0.5), Places.WillowLake, fishingLevel: 6);
        var trade = Trades.Find("bait_rumble")!;
        engine.State.Inventory[LakeCreatures.LurkerHide.Id] = 1;
        engine.State.Inventory[FishingItems.LilyPad.Id] = 2;
        Assert.Equal(1, engine.Trade(trade, 1, out _));
        Assert.Equal(20, engine.GetItem(FishingItems.RumbleBait.Id));
        Assert.True(Baits.IsBait(FishingItems.RumbleBait.Id));
    }

    [Fact]
    public void Creatures_are_landed_while_the_game_is_closed_too()
    {
        var engine = AtLake(new Random(7), Places.WillowLake, fishingLevel: 12);
        engine.State.Fishing.Rod = 3;
        var report = engine.ApplyOfflineProgress(TimeSpan.FromHours(2));
        Assert.True(report.CreaturesLanded > 0);
        Assert.Equal(report.CreaturesLanded, engine.State.Fishing.Creatures.Values.Sum());
    }

    [Fact]
    public void Saves_keep_the_creature_log_and_drop_unknown_creatures()
    {
        var state = GameState.CreateNew();
        state.Fishing.Creatures["boglurker"] = 3;
        state.Fishing.Creatures["notacreature"] = 2;
        state.Fishing.Normalize();
        Assert.Equal(3, state.Fishing.Creatures["boglurker"]);
        Assert.False(state.Fishing.Creatures.ContainsKey("notacreature"));
    }
}
