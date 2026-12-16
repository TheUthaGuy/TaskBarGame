using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class CatchQualityTests
{
    private static GameEngine AtWillowLake(Random rng, int fishingLevel = 0)
    {
        var engine = new GameEngine(GameState.CreateNew(), rng);
        engine.State.Fishing.Xp = FishingSkill.TotalXpFor(fishingLevel);
        Assert.True(engine.TravelTo(Places.WillowLake.Id, out _));
        engine.SetWeather(WeatherKind.Clear, seconds: 3600);
        return engine;
    }

    [Fact]
    public void Better_grades_are_rarer_and_give_more()
    {
        var grades = CatchQualities.Grades;
        for (int i = 1; i < grades.Count; i++)
        {
            Assert.True(CatchQualities.BaseChance(grades[i]) < CatchQualities.BaseChance(grades[i - 1]));
            Assert.True(CatchQualities.XpMultiplier(grades[i]) > CatchQualities.XpMultiplier(grades[i - 1]));
            Assert.True(CatchQualities.CoinMultiplier(grades[i]) > CatchQualities.CoinMultiplier(grades[i - 1]));
            Assert.True(CatchQualities.TrophySpeed(grades[i]) >= CatchQualities.TrophySpeed(grades[i - 1]));
        }
        Assert.Equal(2 * CatchQualities.BaseChance(CatchQuality.Fine), CatchQualities.Chance(CatchQuality.Fine, FishingSkill.MaxLevel), 6);
        Assert.Equal("★★★", CatchQualities.Stars(CatchQuality.Record));
    }

    [Fact]
    public void A_normal_roll_is_a_normal_fish()
    {
        // Rolls: no treasure, Perch (the first that bites), no double catch, a normal fish.
        var engine = AtWillowLake(new SequenceRandom(0.99, 0.0, 0.99, 0.99));
        var result = engine.Catch()!;
        Assert.Equal(FishingItems.Perch.Id, result.Item.Id);
        Assert.Equal(CatchQuality.Normal, result.Quality);
        Assert.Equal(0, result.QualityCoins);
        Assert.False(result.NewTrophy);
        Assert.Equal(24, engine.State.Fishing.Xp, 6);
    }

    [Fact]
    public void A_Record_fish_gives_more_XP_a_collectors_bonus_and_a_trophy()
    {
        // Rolls: no treasure, Perch, no double catch, then the luckiest quality roll (a Record).
        var engine = AtWillowLake(new SequenceRandom(0.99, 0.0, 0.99, 0.0, 0.99));
        long coins = engine.State.Coins;

        var result = engine.Catch()!;

        Assert.Equal(CatchQuality.Record, result.Quality);
        Assert.Equal(24 * CatchQualities.XpMultiplier(CatchQuality.Record), result.FishingXp, 6);
        long bonus = (long)Math.Round(engine.MarketPrice(Items.Of(FishingItems.Perch)) * CatchQualities.CoinMultiplier(CatchQuality.Record));
        Assert.Equal(bonus, result.QualityCoins);
        Assert.True(engine.State.Coins >= coins + bonus); // (plus coins for the Fishing levels that XP gave)
        Assert.Equal(1, engine.GetItem(FishingItems.Perch.Id)); // still one fish
        Assert.True(result.NewTrophy);
        Assert.Equal(CatchQuality.Record, engine.BestQuality(Items.Of(FishingItems.Perch)));
        Assert.Equal(CatchQualities.TrophySpeed(CatchQuality.Record), engine.TrophySpeed);
        Assert.Contains(engine.FishingSources(), s => s.Source.StartsWith("Trophy wall"));
    }

    [Fact]
    public void Only_a_better_grade_is_a_new_trophy()
    {
        var engine = AtWillowLake(new SequenceRandom(0.99, 0.0, 0.99, 0.0, 0.99));
        engine.State.Fishing.Trophies[FishingItems.Perch.Id] = CatchQuality.Record;
        Assert.False(engine.Catch()!.NewTrophy);

        var fine = AtWillowLake(new SequenceRandom(0.99, 0.0, 0.99, 0.08 * 0.999 + 0.017, 0.99));
        var result = fine.Catch()!;
        Assert.Equal(CatchQuality.Fine, result.Quality);
        Assert.True(result.NewTrophy);
        Assert.Equal(0, fine.TrophySpeed); // Fine fish don't add speed, Prize and Record do
    }

    [Fact]
    public void Only_fish_have_a_quality()
    {
        // Rolls: no treasure, then Clay (the last that bites at level 0), no double catch, the luckiest quality roll.
        var engine = AtWillowLake(new SequenceRandom(0.99, 0.99, 0.99, 0.0));
        var result = engine.Catch()!;
        Assert.Equal(FishingItems.Clay.Id, result.Item.Id);
        Assert.Equal(CatchQuality.Normal, result.Quality);

        var treasure = AtWillowLake(new FixedRandom(0.0)).Catch()!;
        Assert.True(treasure.Treasure);
        Assert.Equal(CatchQuality.Normal, treasure.Quality);
    }

    [Fact]
    public void Higher_Fishing_levels_find_better_fish_more_often()
    {
        var low = AtWillowLake(new FixedRandom(0.5));
        var high = AtWillowLake(new FixedRandom(0.5), fishingLevel: 40);
        Assert.All(CatchQualities.Grades, g => Assert.True(high.QualityChance(g) > low.QualityChance(g)));
    }

    [Fact]
    public void Saves_keep_trophies_of_real_fish_only()
    {
        var state = GameState.CreateNew();
        state.Fishing.Trophies["perch"] = CatchQuality.Prize;
        state.Fishing.Trophies["clay"] = CatchQuality.Record;     // not a fish
        state.Fishing.Trophies["notafish"] = CatchQuality.Fine;
        state.Fishing.Trophies["carp"] = (CatchQuality)9;
        state.Fishing.Normalize();
        Assert.Equal(CatchQuality.Prize, Assert.Single(state.Fishing.Trophies).Value);
    }
}
