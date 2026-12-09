using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class WeatherTests
{
    private static GameEngine NewEngine(double roll = 0.99) => new(GameState.CreateNew(), new FixedRandom(roll));

    [Fact]
    public void Every_weather_is_good_for_something_and_rare_weather_is_short_and_rare()
    {
        foreach (var weather in Weathers.All.Where(w => w.Kind != WeatherKind.Clear))
        {
            Assert.True(!weather.Farming.IsEmpty || !weather.Fishing.IsEmpty, weather.Name);
            Assert.True(weather.Farming.Fortune >= 0 && weather.Farming.Speed >= 0 && weather.Farming.Xp >= 0, "no weather is a penalty");
        }
        Assert.True(Weathers.TimeShare(Weathers.Clear) > 0.4);
        Assert.True(Weathers.TimeShare(Weathers.Rainbow) < 0.02);
        Assert.Equal(1.0, Weathers.All.Sum(Weathers.TimeShare), 6);
        Assert.Equal(3, Weathers.Rainbow.LuckMultiplier);
    }

    [Fact]
    public void The_weather_moves_on_to_the_forecast_when_its_time_is_up()
    {
        var engine = NewEngine();
        engine.SetWeather(WeatherKind.Clear, seconds: 60);
        engine.State.Weather.Next = WeatherKind.Rain;
        var changes = new List<WeatherChange>();
        engine.WeatherChanged += changes.Add;

        engine.Tick(59);
        Assert.Equal(WeatherKind.Clear, engine.Weather.Kind);
        engine.Tick(2);

        Assert.Equal(WeatherKind.Rain, engine.Weather.Kind);
        Assert.Single(changes);
        Assert.Equal(WeatherKind.Clear, changes[0].From.Kind);
        Assert.InRange(engine.WeatherSecondsLeft, Weathers.Rain.MinMinutes * 60 - 1, Weathers.Rain.MaxMinutes * 60);
        Assert.NotEqual(WeatherKind.Rain, engine.NextWeather.Kind); // never the same special weather twice running
        Assert.Equal(1, engine.State.Weather.Seen[WeatherKind.Rain]);
    }

    [Fact]
    public void Rain_adds_Harvest_Fortune_and_Fishing_Speed_while_it_lasts()
    {
        var engine = NewEngine();
        int fortune = engine.GetFortune(Crops.Wheat, false);
        int speed = engine.FishingSpeed;

        engine.SetWeather(WeatherKind.Rain, seconds: 600);

        Assert.Equal(fortune + 20, engine.GetFortune(Crops.Wheat, false));
        Assert.Equal(speed + 15, engine.FishingSpeed);
        Assert.Contains(engine.FortuneSources(Crops.Wheat), s => s.Source.StartsWith("Rain"));
    }

    [Fact]
    public void Weather_fish_only_bite_in_their_weather()
    {
        var engine = new GameEngine(GameState.CreateNew(), new FixedRandom(0.99999));
        engine.State.Fishing.Xp = FishingSkill.TotalXpFor(20);
        engine.TravelTo(Places.WillowLake.Id, out _);
        engine.SetWeather(WeatherKind.Clear, seconds: 600);
        Assert.Equal(0, engine.BiteChances(Places.WillowLake).Single(b => b.Entry.ItemId == "stormeel").Percent);

        engine.SetWeather(WeatherKind.Thunderstorm, seconds: 600);
        Assert.True(engine.BiteChances(Places.WillowLake).Single(b => b.Entry.ItemId == "stormeel").Percent > 0);
        Assert.Equal(0, engine.BiteChances(Places.WillowLake).Single(b => b.Entry.ItemId == "ghostfish").Percent);
        Assert.Equal("stormeel", engine.Catch()!.Item.Id); // the last thing biting on the list
    }

    [Fact]
    public void Weather_keeps_changing_while_the_game_is_closed()
    {
        var engine = NewEngine(0.5);
        engine.SetWeather(WeatherKind.Clear, seconds: 60);
        var report = engine.ApplyOfflineProgress(TimeSpan.FromHours(3));
        Assert.True(report.WeatherChanges >= 9, $"{report.WeatherChanges} changes in 3 hours");
        Assert.True(report.Breaks > 0);
    }

    [Fact]
    public void Old_saves_without_weather_load_with_clear_skies()
    {
        var state = GameState.CreateNew();
        state.Weather = null!;
        state.Pets = null!;
        state.PestsSquashed = null!;
        state.Field.Pests = null!;
        state.Normalize();
        Assert.Equal(WeatherKind.Clear, state.Weather.Current);
        Assert.Empty(state.Pets.Owned);
        Assert.Empty(state.Field.Pests);
    }
}

public class PetTests
{
    private static GameEngine Grown(Random rng, int gardenLevel = 1)
    {
        var engine = new GameEngine(GameState.CreateNew(), rng);
        engine.State.GardenXp = GardenProgression.TotalXpFor(gardenLevel);
        engine.Tick(1_000);
        engine.SetWeather(WeatherKind.Clear, seconds: 3600);
        return engine;
    }

    [Fact]
    public void There_are_six_farming_and_six_fishing_pets_from_common_to_legendary()
    {
        Assert.Equal(6, Pets.For(PetSkill.Farming).Count());
        Assert.Equal(6, Pets.For(PetSkill.Fishing).Count());
        foreach (var skill in new[] { PetSkill.Farming, PetSkill.Fishing })
        {
            var rarities = Pets.For(skill).Select(p => p.Rarity).ToHashSet();
            Assert.Contains(Rarity.Common, rarities);
            Assert.Contains(Rarity.Legendary, rarities);
        }
        Assert.Equal(Pets.All.Count, Pets.All.Select(p => p.Id).Distinct().Count());
        Assert.All(Pets.All.Where(p => p.Skill == PetSkill.Farming), p => Assert.NotEqual(PetSource.Catches, p.Source));
        Assert.All(Pets.All.Where(p => p.Skill == PetSkill.Fishing), p => Assert.Equal(PetSource.Catches, p.Source));
    }

    [Fact]
    public void Pet_bonus_starts_at_a_quarter_and_grows_to_the_full_amount_at_level_30()
    {
        var mouse = Pets.Find("mouse")!;
        Assert.Equal(5, Pets.FarmingBonus(mouse, 1).Fortune);
        Assert.Equal(20, Pets.FarmingBonus(mouse, Pets.MaxLevel).Fortune);
        Assert.Equal(1, Pets.LevelForXp(mouse, 0));
        Assert.Equal(Pets.MaxLevel, Pets.LevelForXp(mouse, Pets.MaxXp(mouse)));
        Assert.Equal(2, Pets.LevelForXp(mouse, 300));

        // Rarer pets take longer to level: a legendary needs four times the XP of a common one.
        var owl = Pets.Find("owl")!;
        Assert.Equal(4 * Pets.MaxXp(mouse), Pets.MaxXp(owl));
        Assert.Equal(1, Pets.LevelForXp(owl, 300));
    }

    [Fact]
    public void A_lucky_crop_drops_the_rarest_farming_pet_it_can_and_it_comes_out()
    {
        var engine = Grown(new FixedRandom(0.0));
        var drops = new List<PetDrop>();
        engine.PetFound += drops.Add;

        engine.Break(2, handBreak: false);

        var drop = Assert.Single(drops);
        Assert.Equal("owl", drop.Pet.Id);
        Assert.True(drop.First);
        Assert.Equal(2, drop.TileIndex);
        Assert.Equal("owl", engine.ActivePet(PetSkill.Farming)!.Id);
        Assert.Contains(engine.FortuneSources(Crops.Wheat), s => s.Source.Contains("Harvest Owl"));
    }

    [Fact]
    public void The_rabbit_only_drops_from_carrots()
    {
        var engine = Grown(new FixedRandom(0.5), gardenLevel: 5);
        var rabbit = Pets.Find("rabbit")!;
        Assert.False(engine.CanDrop(rabbit, Crops.Wheat));
        Assert.True(engine.CanDrop(rabbit, Crops.Carrot));
    }

    [Fact]
    public void Weather_pets_only_drop_in_their_weather()
    {
        var engine = Grown(new FixedRandom(0.5));
        var otter = Pets.Find("otter")!;
        Assert.False(engine.CanDrop(otter, lake: Places.WillowLake));
        engine.SetWeather(WeatherKind.Rain, 600);
        Assert.True(engine.CanDrop(otter, lake: Places.WillowLake));
    }

    [Fact]
    public void A_rainbow_triples_the_chance_of_a_pet()
    {
        var engine = Grown(new FixedRandom(0.5));
        var mouse = Pets.Find("mouse")!;
        double normal = engine.PetChance(mouse);
        engine.SetWeather(WeatherKind.Rainbow, 300);
        Assert.Equal(normal * 3, engine.PetChance(mouse), 12);
    }

    [Fact]
    public void A_duplicate_pet_turns_into_pet_XP()
    {
        var engine = Grown(new FixedRandom(0.5));
        var mouse = Pets.Find("mouse")!;
        engine.GivePet(mouse);
        PetDrop? drop = null;
        engine.PetFound += d => drop = d;

        engine.GivePet(mouse);

        Assert.False(drop!.First);
        Assert.Equal(Pets.DuplicateXp(mouse), engine.PetState(mouse)!.Xp);
        Assert.Equal(2, engine.PetState(mouse)!.Found);
        Assert.True(engine.PetLevel(mouse) > 1);
    }

    [Fact]
    public void The_pet_thats_out_earns_the_XP_you_earn()
    {
        var engine = Grown(new FixedRandom(0.99));
        var mouse = Pets.Find("mouse")!;
        engine.GivePet(mouse);
        var levels = new List<PetLevelUp>();
        engine.PetLeveledUp += levels.Add;

        for (int lap = 0; lap < 40; lap++)
        {
            for (int i = 0; i < engine.FieldLength; i++) engine.Break(i, handBreak: false);
            engine.Tick(10);
        }

        Assert.Equal(engine.State.FarmingXp, engine.PetState(mouse)!.Xp, 6);
        Assert.NotEmpty(levels);

        // Put away, it learns nothing.
        engine.TogglePet(mouse.Id);
        Assert.Null(engine.ActivePet(PetSkill.Farming));
        double xp = engine.PetState(mouse)!.Xp;
        engine.Break(0, handBreak: false);
        Assert.Equal(xp, engine.PetState(mouse)!.Xp);
    }

    [Fact]
    public void Only_one_farming_and_one_fishing_pet_are_out_at_once()
    {
        var engine = Grown(new FixedRandom(0.5));
        engine.GivePet(Pets.Find("mouse")!);
        engine.GivePet(Pets.Find("hen")!);
        engine.GivePet(Pets.Find("frog")!);
        Assert.Equal("mouse", engine.ActivePet(PetSkill.Farming)!.Id); // the first one found comes out
        Assert.Equal("frog", engine.ActivePet(PetSkill.Fishing)!.Id);

        engine.TogglePet("hen");
        Assert.Equal("hen", engine.ActivePet(PetSkill.Farming)!.Id);
        Assert.Equal("frog", engine.ActivePet(PetSkill.Fishing)!.Id);
        Assert.Equal("hen", engine.FollowingPet!.Id);
        engine.TravelTo(Places.WillowLake.Id, out _);
        Assert.Equal("frog", engine.FollowingPet!.Id);
        Assert.False(engine.TogglePet("owl")); // not owned
    }

    [Fact]
    public void A_fishing_pet_drops_from_a_lucky_catch_and_adds_fishing_stats()
    {
        var engine = Grown(new FixedRandom(0.0));
        engine.TravelTo(Places.WillowLake.Id, out _);
        int speed = engine.FishingSpeed;

        engine.Catch();

        var pet = engine.ActivePet(PetSkill.Fishing);
        Assert.NotNull(pet);
        Assert.NotEqual("crab", pet!.Id); // the crab only drops at Driftwood Cove
        Assert.NotEqual("petrel", pet.Id); // and the petrel only in a storm
        Assert.True(engine.FishingSpeed > speed);
    }

    [Fact]
    public void Treats_feed_a_pet_and_are_not_wasted_past_the_max_level()
    {
        var engine = Grown(new FixedRandom(0.5));
        var mouse = Pets.Find("mouse")!;
        engine.GivePet(mouse);
        engine.State.Inventory[PestItems.GoldenTreat.Id] = 5;

        long eaten = engine.FeedPet(mouse.Id, PestItems.GoldenTreat.Id, 5, out _);

        Assert.Equal(2, eaten); // 2 × 200,000 is past the ~250,000 XP of level 30
        Assert.Equal(Pets.MaxLevel, engine.PetLevel(mouse));
        Assert.Equal(3, engine.GetItem(PestItems.GoldenTreat.Id));
        Assert.Equal(0, engine.FeedPet(mouse.Id, PestItems.GoldenTreat.Id, 1, out string reason));
        Assert.Contains("already", reason);
    }

    [Fact]
    public void Saves_forget_unknown_pets_and_put_away_pets_you_dont_own()
    {
        var state = GameState.CreateNew();
        state.Pets.Owned["dragon"] = new PetState { Found = 1 };
        state.Pets.Owned["mouse"] = new PetState { Found = 1, Xp = double.NaN };
        state.Pets.Farming = "frog";
        state.Pets.Fishing = "mouse";
        state.Normalize();
        Assert.False(state.Pets.Owned.ContainsKey("dragon"));
        Assert.Equal(0, state.Pets.Owned["mouse"].Xp);
        Assert.Null(state.Pets.Farming);
        Assert.Null(state.Pets.Fishing);
    }
}

public class PestTests
{
    private static GameEngine Grown(Random rng, int gardenLevel = 5)
    {
        var engine = new GameEngine(GameState.CreateNew(), rng);
        engine.State.GardenXp = GardenProgression.TotalXpFor(gardenLevel);
        engine.Tick(1_000);
        engine.SetWeather(WeatherKind.Clear, seconds: 3600);
        return engine;
    }

    [Fact]
    public void No_pests_before_Garden_Level_2()
    {
        var engine = Grown(new FixedRandom(0.0), gardenLevel: 1);
        engine.Break(0, handBreak: false);
        Assert.Empty(engine.PestsOnField);
        Assert.Equal(0, engine.PestChance);
    }

    [Fact]
    public void A_pest_turns_up_on_a_crop_blocks_it_and_costs_Harvest_Fortune()
    {
        var engine = Grown(new FixedRandom(0.99));
        int fortune = engine.GetFortune(Crops.Wheat, false);
        var pest = engine.AddPest("slug", 4)!;

        Assert.Equal(fortune - Pests.FortunePenalty, engine.GetFortune(Crops.Wheat, false));
        Assert.True(engine.IsGrown(4));
        Assert.Null(engine.Break(4, handBreak: true)); // you can't break a crop with a pest on it
        Assert.Equal(pest, engine.PestAt(4));
    }

    [Fact]
    public void Clicking_a_pest_squashes_it_for_double_loot()
    {
        var engine = Grown(new FixedRandom(0.99));
        engine.AddPest("beetle", 1);
        PestSquash? squash = null;
        engine.PestSquashed += s => squash = s;

        var result = engine.SquashPest(1, byHand: true);

        Assert.NotNull(result);
        Assert.Same(result, squash);
        Assert.Equal(2, result!.Loot);
        Assert.Equal(2, engine.GetItem(PestItems.BeetleShell.Id));
        Assert.Empty(engine.PestsOnField);
        Assert.Equal(1, engine.PestsSquashed(Pests.Find("beetle")!));
        Assert.True(engine.State.FarmingXp > 0);
        Assert.NotNull(engine.Break(1, handBreak: false));
    }

    [Fact]
    public void The_farmer_only_squashes_a_pest_once_its_been_there_a_minute()
    {
        var engine = Grown(new FixedRandom(0.99));
        engine.AddPest("slug", 0);
        Assert.Null(engine.SquashPest(0, byHand: false));

        engine.Tick(Pests.FarmerSquashSeconds);
        var farmer = new FarmerAgent(new FixedRandom(0.5));
        for (int i = 0; i < 100; i++) farmer.Tick(0.1, engine);

        Assert.Empty(engine.PestsOnField);
        Assert.Equal(1, engine.GetItem(PestItems.Slime.Id)); // single loot: the farmer, not you
    }

    [Fact]
    public void Pests_turn_up_more_in_their_favourite_weather_and_storms_bring_more_pests()
    {
        var engine = Grown(new FixedRandom(0.5), gardenLevel: 12);
        double clear = engine.PestChance;
        engine.SetWeather(WeatherKind.Thunderstorm, 600);
        Assert.Equal(clear * 3, engine.PestChance, 12);
        var slug = Pests.Find("slug")!;
        Assert.Equal(slug.Weight * Pests.LikedWeatherWeight, Pests.WeightIn(slug, WeatherKind.Rain));
        Assert.Equal(slug.Weight, Pests.WeightIn(slug, WeatherKind.Clear));
    }

    [Fact]
    public void A_lucky_crop_brings_a_pest_but_never_more_than_three()
    {
        var engine = Grown(new FixedRandom(0.0));
        for (int lap = 0; lap < 3; lap++)
        {
            for (int i = 0; i < engine.FieldLength; i++) engine.Break(i, handBreak: false);
            engine.Tick(100);
        }
        Assert.Equal(Pests.MaxOnField, engine.PestsOnField.Count);
        Assert.Equal(Pests.MaxOnField, engine.PestsOnField.Select(p => p.Tile).Distinct().Count());
    }

    [Fact]
    public void Replanting_the_row_clears_the_pests()
    {
        var engine = Grown(new FixedRandom(0.99));
        engine.AddPest("slug", 0);
        engine.PlantField(Crops.Carrot.Id);
        Assert.Empty(engine.PestsOnField);
    }

    [Fact]
    public void The_Hedgehog_gets_more_loot_from_pests()
    {
        var engine = Grown(new FixedRandom(0.99));
        engine.GivePet(Pets.Find("hedgehog")!);
        engine.State.Pets.Owned["hedgehog"].Xp = Pets.MaxXp(Pets.Find("hedgehog")!);
        engine.AddPest("slug", 0);
        Assert.Equal(4, engine.SquashPest(0, byHand: true)!.Loot); // double by hand, double again for the hedgehog
    }

    [Fact]
    public void Pest_loot_makes_pet_treats_at_the_treat_bench()
    {
        var engine = Grown(new FixedRandom(0.99));
        engine.State.Inventory[PestItems.Slime.Id] = 8;
        engine.State.Inventory[PestItems.BeetleShell.Id] = 4;
        var trade = Trades.Find("treat_pet")!;
        Assert.Equal(TradeSource.TreatBench, trade.Source);
        Assert.Equal(2, engine.MaxTrades(trade));
        Assert.Equal(2, engine.Trade(trade, 5, out _));
        Assert.Equal(2, engine.GetItem(PestItems.PetTreat.Id));
        Assert.DoesNotContain(Items.FishingItemDefs, i => i.Kind is ItemKind.PestLoot or ItemKind.PetTreat);
    }

    [Fact]
    public void While_the_game_is_closed_the_farmer_squashes_pests_as_they_come()
    {
        var engine = Grown(new FixedRandom(0.0));
        var report = engine.ApplyOfflineProgress(TimeSpan.FromMinutes(1));
        Assert.True(report.PestsSquashed > 0);
        Assert.Empty(engine.PestsOnField);
        Assert.NotEmpty(report.PetsFound);
    }

    [Fact]
    public void Saves_drop_pests_on_unknown_crops_or_off_the_row()
    {
        var state = GameState.CreateNew();
        state.Field.Pests.Add(new PestOnField { Tile = 0, PestId = "slug" });
        state.Field.Pests.Add(new PestOnField { Tile = 0, PestId = "beetle" });
        state.Field.Pests.Add(new PestOnField { Tile = 999, PestId = "slug" });
        state.Field.Pests.Add(new PestOnField { Tile = 2, PestId = "dragon" });
        state.Normalize();
        Assert.Single(state.Field.Pests);
    }
}

public class PestLevelUpTests
{
    [Fact]
    public void A_pest_squashed_while_away_never_pays_a_level_up_twice()
    {
        // Every roll lucky: each crop broken brings a pest, squashed straight away while the game is closed.
        var engine = new GameEngine(GameState.CreateNew(), new FixedRandom(0.0));
        engine.State.GardenXp = GardenProgression.TotalXpFor(5);
        engine.SetWeather(WeatherKind.Clear, 3600);
        int start = engine.FarmingLevel;

        var report = engine.ApplyOfflineProgress(TimeSpan.FromMinutes(30));

        Assert.True(report.PestsSquashed > 0);
        Assert.True(engine.FarmingLevel > start + 1);
        long expected = 0;
        for (int level = start + 1; level <= engine.FarmingLevel; level++) expected += (long)level * FarmingSkill.CoinRewardPerLevel;
        Assert.Equal(expected, engine.State.Coins); // level-up coins are the only coins earned here
    }
}
