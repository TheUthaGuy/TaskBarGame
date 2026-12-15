using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class HarvestFairTests
{
    private static GameEngine Engine(int gardenLevel = HarvestFair.GardenLevel)
    {
        var engine = new GameEngine(GameState.CreateNew(), new FixedRandom(0.99));
        engine.State.GardenXp = GardenProgression.TotalXpFor(gardenLevel);
        return engine;
    }

    /// <summary>Breaks every crop in the row once (growing them first, without moving the clock on), and returns the drops.</summary>
    private static long BreakRow(GameEngine engine)
    {
        for (int i = 0; i < engine.FieldLength; i++) engine.State.Field.Tiles[i] = engine.FieldCrop.RegrowSeconds;
        long drops = 0;
        for (int i = 0; i < engine.FieldLength; i++) drops += engine.Break(i, handBreak: false)?.Drops ?? 0;
        return drops;
    }

    [Fact]
    public void The_fair_opens_at_Garden_4_and_the_first_contest_comes_a_few_minutes_later()
    {
        var closed = Engine(gardenLevel: HarvestFair.GardenLevel - 1);
        closed.Tick(2 * 3600);
        Assert.False(closed.State.Fair.Opened);
        Assert.Null(closed.ContestCrop);

        var engine = Engine();
        var started = new List<ContestStart>();
        engine.ContestStarted += started.Add;
        engine.Tick(1);
        Assert.True(engine.State.Fair.Opened);
        Assert.Null(engine.ContestCrop);
        engine.Tick(HarvestFair.FirstContestSeconds);
        var start = Assert.Single(started);
        Assert.Same(start.Crop, engine.ContestCrop);
        Assert.True(engine.IsCropUnlocked(start.Crop));
        Assert.True(start.Bronze < start.Silver && start.Silver < start.Gold);
        Assert.Equal(HarvestFair.ContestSeconds, engine.FairSecondsLeft, 6);
    }

    [Fact]
    public void Medal_marks_follow_how_fast_you_can_farm_the_crop()
    {
        var engine = Engine();
        engine.StartContest(Crops.Wheat);
        double expected = engine.BreaksPerSecond(Crops.Wheat) * HarvestFair.ContestSeconds * engine.ExpectedDrops(Crops.Wheat, false);
        Assert.InRange(engine.MedalMark(Medal.Gold), expected * 0.8, expected * 0.9);

        // More Fortune, higher marks.
        var rich = Engine();
        rich.State.Fair.Stall[HarvestFair.RibbonSoil.Id] = 10;
        rich.StartContest(Crops.Wheat);
        Assert.True(rich.MedalMark(Medal.Gold) > engine.MedalMark(Medal.Gold));
    }

    [Fact]
    public void Only_the_contest_crop_counts_and_medals_come_as_the_score_goes_up()
    {
        var engine = Engine();
        engine.StartContest(Crops.Carrot);
        BreakRow(engine); // wheat is planted: doesn't count
        Assert.Equal(0, engine.ContestScore);

        Assert.True(engine.PlantField(Crops.Carrot.Id));
        var medals = new List<ContestMedal>();
        engine.ContestMedalReached += medals.Add;
        long total = 0;
        for (int rows = 0; rows < 100_000 && engine.ContestMedalNow != Medal.Gold; rows++) total += BreakRow(engine);
        Assert.Equal(total, engine.ContestScore);
        Assert.Equal(new[] { Medal.Bronze, Medal.Silver, Medal.Gold }, medals.Select(m => m.Medal));
    }

    [Fact]
    public void A_contest_ends_with_ribbons_for_its_medal_then_a_break()
    {
        var engine = Engine();
        engine.StartContest(Crops.Wheat);
        engine.State.Fair.Score = engine.MedalMark(Medal.Silver);
        var ended = new List<ContestMedal>();
        engine.ContestEnded += ended.Add;

        engine.Tick(HarvestFair.ContestSeconds + 1);

        var result = Assert.Single(ended);
        Assert.Equal(Medal.Silver, result.Medal);
        Assert.Equal(HarvestFair.Ribbons(Medal.Silver), engine.Ribbons);
        Assert.Equal(1, engine.State.Fair.Medals[Medal.Silver]);
        Assert.Null(engine.ContestCrop);
        Assert.InRange(engine.FairSecondsLeft, HarvestFair.BreakSeconds - 2, HarvestFair.BreakSeconds);
        Assert.Equal(result.Score, engine.State.Fair.BestScore["wheat"]);
    }

    [Fact]
    public void Nothing_counts_while_the_game_is_closed()
    {
        var engine = Engine();
        engine.StartContest(Crops.Wheat);
        double left = engine.FairSecondsLeft;
        engine.ApplyOfflineProgress(TimeSpan.FromHours(1));
        Assert.Equal(0, engine.ContestScore);
        Assert.Equal(left, engine.FairSecondsLeft, 6); // the fair waits for you
        Assert.Same(Crops.Wheat, engine.ContestCrop);
    }

    [Fact]
    public void Ribbons_buy_lasting_Fortune_and_Garden_Tokens()
    {
        var engine = Engine();
        int fortune = engine.GetFortune(Crops.Wheat, false);
        engine.State.Fair.Ribbons = 3;

        Assert.True(engine.BuyFromStall(HarvestFair.RibbonSoil, out _)); // level 1: 2 ribbons
        Assert.Equal(1, engine.Ribbons);
        Assert.Equal(fortune + HarvestFair.FortunePerSoilLevel, engine.GetFortune(Crops.Wheat, false));
        Assert.False(engine.BuyFromStall(HarvestFair.RibbonSoil, out string why)); // level 2: 4 ribbons
        Assert.Contains("more Fair Ribbon", why);

        long tokens = engine.State.Garden.Tokens;
        Assert.True(engine.BuyFromStall(HarvestFair.TokenSwap, out _));
        Assert.Equal(tokens + HarvestFair.TokensPerSwap, engine.State.Garden.Tokens);
        Assert.Equal(0, engine.Ribbons);
    }

    [Fact]
    public void Prize_Winning_Soil_stops_at_its_max_level()
    {
        var engine = Engine();
        engine.State.Fair.Ribbons = 1_000;
        int bought = 0;
        while (engine.BuyFromStall(HarvestFair.RibbonSoil, out _)) bought++;
        Assert.Equal(HarvestFair.RibbonSoil.MaxLevel, bought);
        Assert.Equal(1_000 - Enumerable.Range(1, bought).Sum(HarvestFair.RibbonSoil.Cost), engine.Ribbons);
    }

    [Fact]
    public void Ten_Gold_medals_unlock_the_Showground_Red_outfit()
    {
        var engine = Engine();
        var outfit = Cosmetics.Find("showground")!;
        Assert.False(outfit.IsUnlocked(engine));
        engine.State.Fair.Medals[Medal.Gold] = 10;
        Assert.True(outfit.IsUnlocked(engine));
    }

    [Fact]
    public void Saves_tidy_up_the_fair()
    {
        var state = GameState.CreateNew();
        state.Fair.Running = true;
        state.Fair.CropId = "notacrop";
        state.Fair.Stall["ribbonsoil"] = 99;
        state.Fair.Stall["nothing"] = 1;
        state.Fair.Medals[(Medal)7] = 3;
        state.Fair.SecondsLeft = double.NaN;
        state.Normalize();
        Assert.False(state.Fair.Running);
        Assert.Equal(HarvestFair.RibbonSoil.MaxLevel, state.Fair.Stall["ribbonsoil"]);
        Assert.Single(state.Fair.Stall);
        Assert.Empty(state.Fair.Medals);
        Assert.True(double.IsFinite(state.Fair.SecondsLeft));
    }
}
