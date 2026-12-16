using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class HotspotTests
{
    private static GameEngine AtWillowLake()
    {
        var engine = new GameEngine(GameState.CreateNew(), new FixedRandom(0.5));
        Assert.True(engine.TravelTo(Places.WillowLake.Id, out _));
        engine.SetWeather(WeatherKind.Clear, seconds: 3600);
        return engine;
    }

    [Fact]
    public void A_hotspot_appears_after_a_few_minutes_of_fishing_and_lasts_three()
    {
        var engine = AtWillowLake();
        var appeared = new List<HotspotAppeared>();
        engine.HotspotStarted += appeared.Add;
        Assert.Null(engine.HotspotAt);

        engine.Tick(Hotspots.MinGapSeconds + 1);
        var hotspot = Assert.Single(appeared);
        Assert.Equal(engine.HotspotAt, hotspot.At);
        Assert.InRange(hotspot.At, AnglerAgent.NearestCast, engine.FieldLength);

        engine.Tick(Hotspots.Seconds);
        Assert.Null(engine.HotspotAt);
        engine.Tick(Hotspots.MinGapSeconds - 1);
        Assert.Single(appeared);
    }

    [Fact]
    public void No_hotspots_at_the_field()
    {
        var engine = new GameEngine(GameState.CreateNew(), new FixedRandom(0.5));
        engine.Tick(3600);
        Assert.Null(engine.HotspotAt);
        engine.StartHotspot();
        Assert.Null(engine.HotspotAt);
    }

    [Fact]
    public void Fishing_in_a_hotspot_gives_its_bonus()
    {
        var engine = AtWillowLake();
        int speed = engine.FishingSpeed;
        double treasure = engine.TreasureChance;
        engine.StartHotspot(at: 5);
        Assert.Equal(speed + Hotspots.Bonus.Speed, engine.FishingSpeed);
        Assert.Equal(treasure + Hotspots.Bonus.Treasure, engine.TreasureChance, 6);
        Assert.Contains(engine.FishingSources(), s => s.Source.StartsWith("Hotspot"));
    }

    [Fact]
    public void The_farmer_casts_into_the_hotspot()
    {
        var engine = AtWillowLake();
        engine.StartHotspot(at: 6.25);
        var angler = new AnglerAgent(new FixedRandom(0.9));
        while (angler.Phase != AnglerPhase.Waiting) angler.Tick(0.1, engine);
        Assert.Equal(6.25, angler.BobberAt, 6);
    }

    [Fact]
    public void Leaving_the_lake_or_closing_the_game_ends_the_hotspot()
    {
        var engine = AtWillowLake();
        engine.StartHotspot(at: 5);
        Assert.True(engine.TravelTo(Places.Field, out _));
        Assert.True(engine.TravelTo(Places.WillowLake.Id, out _));
        Assert.Null(engine.HotspotAt);

        engine.StartHotspot(at: 5);
        engine.ApplyOfflineProgress(TimeSpan.FromHours(1));
        Assert.Null(engine.HotspotAt);
    }
}
