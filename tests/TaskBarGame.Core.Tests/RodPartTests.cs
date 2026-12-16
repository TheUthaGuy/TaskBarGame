using TaskBarGame.Core;

namespace TaskBarGame.Core.Tests;

public class RodPartTests
{
    private static GameEngine Engine(int fishingLevel)
    {
        var engine = new GameEngine(GameState.CreateNew(), new FixedRandom(0.5));
        engine.State.Fishing.Xp = FishingSkill.TotalXpFor(fishingLevel);
        engine.State.Coins = 10_000_000;
        return engine;
    }

    private static void GiveAll(GameEngine engine, Recipe recipe)
    {
        foreach (var i in recipe.Ingredients) engine.State.Inventory[i.ItemId] = engine.GetItem(i.ItemId) + i.Count;
    }

    [Fact]
    public void Every_part_has_two_tiers_made_from_creature_drops_and_a_picture()
    {
        var sheet = SpriteSheet.LoadDefault();
        foreach (var slot in RodParts.Slots)
        {
            Assert.True(sheet.Contains("part_" + slot.ToLowerInvariant()), slot);
            for (int tier = 1; tier <= RodParts.MaxTier; tier++)
            {
                var recipe = Recipes.Find(UpgradeKind.RodPart, slot, tier);
                Assert.NotNull(recipe);
                Assert.True(recipe!.IsFishing);
                Assert.Contains(recipe.Ingredients, i => i.Item.Kind == ItemKind.CreatureLoot);
                Assert.True(recipe.FishingLevel >= LakeCreatures.FishingLevel);
            }
            Assert.False(RodParts.Bonus(slot, 2).IsEmpty);
        }
    }

    [Fact]
    public void A_crafted_part_adds_its_stats_to_fishing()
    {
        var engine = Engine(fishingLevel: 10);
        var recipe = engine.NextRecipe(UpgradeKind.RodPart, RodParts.Line)!;
        int speed = engine.FishingSpeed;
        GiveAll(engine, recipe);

        Assert.True(engine.TryCraft(recipe, out string why), why);

        Assert.Equal(1, engine.GetRodPartTier(RodParts.Line));
        Assert.Equal(speed + RodParts.Bonus(RodParts.Line, 1).Speed, engine.FishingSpeed);
        Assert.Contains(engine.FishingSources(), s => s.Source == "Reed-Braid Line");
    }

    [Fact]
    public void Parts_need_their_Fishing_level_and_the_tier_below()
    {
        var engine = Engine(fishingLevel: 9);
        var line = Recipes.Find(UpgradeKind.RodPart, RodParts.Line, 1)!;
        Assert.Equal("Needs Fishing Level 10", engine.CraftBlocker(line));

        var high = Engine(fishingLevel: 30);
        var hook2 = Recipes.Find(UpgradeKind.RodPart, RodParts.Hook, 2)!;
        GiveAll(high, hook2);
        Assert.False(high.TryCraft(hook2, out _));
        Assert.Contains(high.AvailableNextRecipes(), r => r.Kind == UpgradeKind.RodPart && r.Target == RodParts.Hook && r.Tier == 1);
    }

    [Fact]
    public void Saves_keep_real_parts_only()
    {
        var state = GameState.CreateNew();
        state.Fishing.Parts["Hook"] = 9;
        state.Fishing.Parts["Reel"] = 1;
        state.Fishing.Normalize();
        Assert.Equal(RodParts.MaxTier, Assert.Single(state.Fishing.Parts).Value);
    }
}
