namespace TaskBarGame.Core;

// =====================================================================================================
// Catch quality: now and then a fish comes up bigger than usual. A Fine, Prize or Record fish gives
// more Fishing XP and a coin bonus from a collector. The first of each grade for every
// fish goes on the trophy wall, which gives Fishing Speed for good. Change any number here to rebalance.
// =====================================================================================================

/// <summary>How good a fish is. Only fish have a quality (not lake drops, treasure, junk or creatures).</summary>
public enum CatchQuality { Normal, Fine, Prize, Record }

/// <summary>The grades, their chances and what they give.</summary>
public static class CatchQualities
{
    /// <summary>The grades better than Normal, from the most common.</summary>
    public static readonly IReadOnlyList<CatchQuality> Grades = new[] { CatchQuality.Fine, CatchQuality.Prize, CatchQuality.Record };

    /// <summary>Chance in percent per fish at Fishing level 0. It grows with the level, to twice this at level 50.</summary>
    public static double BaseChance(CatchQuality quality) => quality switch
    {
        CatchQuality.Fine => 8,
        CatchQuality.Prize => 1.5,
        CatchQuality.Record => 0.2,
        _ => 0,
    };

    /// <summary>Chance in percent per fish at a Fishing level.</summary>
    public static double Chance(CatchQuality quality, int fishingLevel) =>
        BaseChance(quality) * (1 + Math.Clamp(fishingLevel, 0, FishingSkill.MaxLevel) / (double)FishingSkill.MaxLevel);

    /// <summary>Times the usual Fishing XP for the catch.</summary>
    public static double XpMultiplier(CatchQuality quality) => quality switch
    {
        CatchQuality.Fine => 1.25,
        CatchQuality.Prize => 2,
        CatchQuality.Record => 5,
        _ => 1,
    };

    /// <summary>A collector pays this many times the fish's Market price on top, as a bonus.</summary>
    public static int CoinMultiplier(CatchQuality quality) => quality switch
    {
        CatchQuality.Fine => 2,
        CatchQuality.Prize => 5,
        CatchQuality.Record => 15,
        _ => 0,
    };

    /// <summary>Fishing Speed the trophy wall gives for each fish's best grade (for good).</summary>
    public static int TrophySpeed(CatchQuality quality) => quality switch
    {
        CatchQuality.Prize => 1,
        CatchQuality.Record => 3,
        _ => 0,
    };

    /// <summary>"★", "★★", "★★★" (nothing for Normal).</summary>
    public static string Stars(CatchQuality quality) => new('★', (int)quality);

    public static string ColorHex(CatchQuality quality) => quality switch
    {
        CatchQuality.Fine => "#55D455",
        CatchQuality.Prize => "#5A8AF0",
        CatchQuality.Record => "#F0A030",
        _ => "#E8E8E8",
    };
}
