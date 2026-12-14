using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class ProgressionTests
{
    [Fact]
    public void Farming_levels_follow_the_xp_table()
    {
        Assert.Equal(0, FarmingSkill.LevelForXp(0));
        Assert.Equal(0, FarmingSkill.LevelForXp(99));
        Assert.Equal(1, FarmingSkill.LevelForXp(100));
        Assert.Equal(2, FarmingSkill.LevelForXp(250));
        Assert.Equal(FarmingSkill.MaxLevel, FarmingSkill.LevelForXp(long.MaxValue));
        Assert.Equal(0.5, FarmingSkill.ProgressToNext(50), precision: 6);
        Assert.Equal(1, FarmingSkill.ProgressToNext(FarmingSkill.TotalXpFor(FarmingSkill.MaxLevel)));
    }

    [Fact]
    public void Farming_levels_add_speed_from_level_30()
    {
        Assert.Equal(0, FarmingSkill.Speed(0));
        Assert.Equal(0, FarmingSkill.Speed(29));
        Assert.Equal(1, FarmingSkill.Speed(30));
        Assert.Equal(21, FarmingSkill.Speed(FarmingSkill.MaxLevel));
    }

    [Fact]
    public void Newer_crops_give_more_garden_xp_per_break()
    {
        Assert.Equal(1, GardenProgression.XpPerBreakFor(Crops.Wheat));
        Assert.Equal(1, GardenProgression.XpPerBreakFor(Crops.Melon));
        Assert.Equal(2, GardenProgression.XpPerBreakFor(Crops.Cocoa));
        Assert.Equal(2, GardenProgression.XpPerBreakFor(Crops.Mushroom));
        Assert.Equal(3, GardenProgression.XpPerBreakFor(Crops.Moonbloom));
        Assert.Equal(3, GardenProgression.XpPerBreakFor(Crops.NetherWart));
        for (int i = 1; i < Crops.All.Count; i++)
            Assert.True(GardenProgression.XpPerBreakFor(Crops.All[i]) >= GardenProgression.XpPerBreakFor(Crops.All[i - 1]));
    }

    [Fact]
    public void Each_farming_level_costs_more_than_the_last()
    {
        for (int level = 1; level < FarmingSkill.MaxLevel; level++)
            Assert.True(FarmingSkill.XpToNextLevel(level) > FarmingSkill.XpToNextLevel(level - 1));
    }

    [Fact]
    public void Garden_levels_follow_the_xp_table()
    {
        Assert.Equal(1, GardenProgression.LevelForXp(0));
        Assert.Equal(1, GardenProgression.LevelForXp(399));
        Assert.Equal(2, GardenProgression.LevelForXp(400));
        Assert.Equal(GardenProgression.MaxLevel, GardenProgression.LevelForXp(long.MaxValue));
        for (int level = 2; level <= GardenProgression.MaxLevel; level++)
            Assert.True(GardenProgression.TotalXpFor(level) > GardenProgression.TotalXpFor(level - 1));
    }

    [Fact]
    public void Field_expansions_get_longer_and_more_expensive()
    {
        var expansions = FieldProgression.Expansions;
        Assert.True(expansions[0].Length > FieldProgression.StartLength);
        for (int i = 1; i < expansions.Count; i++)
        {
            Assert.True(expansions[i].Length > expansions[i - 1].Length);
            Assert.True(expansions[i].Coins > expansions[i - 1].Coins);
            Assert.True(expansions[i].GardenLevel >= expansions[i - 1].GardenLevel);
        }
        Assert.All(expansions, e => Assert.InRange(e.GardenLevel, 1, GardenProgression.MaxLevel));
        Assert.Equal(expansions[0], FieldProgression.Next(FieldProgression.StartLength));
        Assert.Null(FieldProgression.Next(FieldProgression.MaxLength));
    }

    [Fact]
    public void Collection_thresholds_increase_for_every_crop()
    {
        foreach (var crop in Crops.All)
        {
            var thresholds = CollectionTiers.Thresholds(crop);
            Assert.Equal(CollectionTiers.MaxTier, thresholds.Count);
            for (int i = 1; i < thresholds.Count; i++)
                Assert.True(thresholds[i] > thresholds[i - 1], $"{crop.Name} tier {i + 1}");
        }
    }

    [Fact]
    public void Collection_tiers_are_counted_from_thresholds()
    {
        var t = CollectionTiers.Thresholds(Crops.Wheat);
        Assert.Equal(0, CollectionTiers.TierFor(Crops.Wheat, 0));
        Assert.Equal(1, CollectionTiers.TierFor(Crops.Wheat, t[0]));
        Assert.Equal(CollectionTiers.MaxTier, CollectionTiers.TierFor(Crops.Wheat, long.MaxValue));
        Assert.Equal(t[1], CollectionTiers.NextThreshold(Crops.Wheat, t[0]));
        Assert.Null(CollectionTiers.NextThreshold(Crops.Wheat, long.MaxValue));
    }

    [Fact]
    public void Every_collection_has_a_max_at_its_last_tier()
    {
        Assert.Equal(500_000, CollectionTiers.MaxThreshold(Crops.Wheat));
        Assert.Equal(2_500_000, CollectionTiers.MaxThreshold(Crops.Melon));
        foreach (var crop in Crops.All)
        {
            long max = CollectionTiers.MaxThreshold(crop);
            Assert.Equal(CollectionTiers.Thresholds(crop)[^1], max);
            Assert.Equal(CollectionTiers.MaxTier - 1, CollectionTiers.TierFor(crop, max - 1));
            Assert.Equal(CollectionTiers.MaxTier, CollectionTiers.TierFor(crop, max));
            Assert.Null(CollectionTiers.NextThreshold(crop, max));
        }
    }
}
