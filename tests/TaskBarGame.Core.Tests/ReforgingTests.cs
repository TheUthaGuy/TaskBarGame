using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class ReforgingTests
{
    private static GameEngine Engine(double roll, int toolTier = 1)
    {
        var engine = new GameEngine(GameState.CreateNew(), new FixedRandom(roll));
        engine.State.Coins = 10_000_000;
        engine.GetTool(Crops.Wheat).Tier = toolTier;
        return engine;
    }

    [Fact]
    public void Rarer_edges_are_rarer_and_better_tools_cost_more_and_give_more()
    {
        Assert.Equal(100, Reforging.Edges.Sum(Reforging.Chance), 6);
        Assert.True(Reforging.Cost(3) > Reforging.Cost(2) && Reforging.Cost(2) > Reforging.Cost(1));
        var lucky = Reforging.Find("lucky")!;
        Assert.True(Reforging.Bonus(lucky, 3).Fortune > Reforging.Bonus(lucky, 1).Fortune);
        Assert.True(Reforging.Chance(Reforging.Find("blessed")!) < Reforging.Chance(Reforging.Find("sharp")!));
    }

    [Fact]
    public void You_need_a_tool_and_the_coins()
    {
        var engine = Engine(0.5, toolTier: 0);
        Assert.Null(engine.Reforge(Crops.Wheat, out string why));
        Assert.Contains("Wheat Sickle", why);

        var poor = Engine(0.5);
        poor.State.Coins = 10;
        Assert.Null(poor.Reforge(Crops.Wheat, out why));
        Assert.Contains("more coins", why);
    }

    [Fact]
    public void A_reforge_takes_the_coins_and_puts_a_random_edge_on_the_tool()
    {
        var engine = Engine(0.0); // the first edge: Sharp
        int fortune = engine.GetFortune(Crops.Wheat, false);
        long coins = engine.State.Coins;

        var result = engine.Reforge(Crops.Wheat, out _)!;

        Assert.Equal("sharp", result.Edge.Id);
        Assert.Null(result.Before);
        Assert.Equal(coins - Reforging.Cost(1), engine.State.Coins);
        Assert.Equal(fortune + 8, engine.GetFortune(Crops.Wheat, false));
        Assert.Equal(Reforging.Cost(1), engine.State.Stats.CoinsReforging);
    }

    [Fact]
    public void Speed_and_XP_edges_count_only_while_their_crop_is_planted()
    {
        var engine = Engine(0.999, toolTier: 3); // the last edge: Blessed
        int speed = engine.SpeedPercent;
        Assert.Equal("blessed", engine.Reforge(Crops.Wheat, out _)!.Edge.Id);
        Assert.Equal(speed + 8, engine.SpeedPercent); // 4% doubled on a Masterwork tool

        engine.State.GardenXp = GardenProgression.TotalXpFor(2);
        Assert.True(engine.PlantField(Crops.Carrot.Id));
        Assert.Equal(speed, engine.SpeedPercent);
    }

    [Fact]
    public void Unknown_edges_are_dropped_from_saves()
    {
        var state = GameState.CreateNew();
        state.Tools["wheat"] = new ToolState { Tier = 1, Edge = "nope" };
        state.Tools["carrot"] = new ToolState { Tier = 1, Edge = "lucky" };
        state.Normalize();
        Assert.Null(state.Tools["wheat"].Edge);
        Assert.Equal("lucky", state.Tools["carrot"].Edge);
    }
}
