namespace TaskBarGame.Core;

// =====================================================================================================
// Reforging: at the whetstone (Upgrades tab), pay coins to put a random edge on a farming tool. Each
// edge adds its own stats while that tool is in use, better on better tools. Rarer edges are better,
// and you can reforge as often as you like, so it's where late-game coins go. Change any number here.
// =====================================================================================================

/// <summary>An edge a tool can be reforged with.</summary>
/// <param name="Id">Save-file id. Never rename an id once players have saves.</param>
/// <param name="Weight">How often a reforge lands on it, compared with the others.</param>
/// <param name="Bonus">What it gives on a Basic tool (Reinforced and Masterwork scale it up).</param>
public sealed record ToolEdge(string Id, string Name, Rarity Rarity, int Weight, StatBonus Bonus);

public static class Reforging
{
    public static readonly IReadOnlyList<ToolEdge> Edges = new ToolEdge[]
    {
        new("sharp", "Sharp", Rarity.Common, 40, new StatBonus(Fortune: 8)),
        new("steady", "Steady", Rarity.Common, 30, new StatBonus(Xp: 4)),
        new("brisk", "Brisk", Rarity.Uncommon, 15, new StatBonus(Speed: 4)),
        new("lucky", "Lucky", Rarity.Rare, 10, new StatBonus(Fortune: 15)),
        new("blessed", "Blessed", Rarity.Legendary, 5, new StatBonus(Fortune: 20, Speed: 4)),
    };

    public static ToolEdge? Find(string? id) => Edges.FirstOrDefault(e => e.Id == id);

    /// <summary>How much an edge gives on each tool tier, compared with Basic.</summary>
    public static double Scale(int toolTier) => toolTier switch
    {
        2 => 1.5,
        3 => 2,
        _ => 1,
    };

    /// <summary>An edge's stats on a tool of this tier.</summary>
    public static StatBonus Bonus(ToolEdge edge, int toolTier)
    {
        double s = Scale(toolTier);
        var b = edge.Bonus;
        return new StatBonus((int)Math.Round(b.Fortune * s), (int)Math.Round(b.Speed * s), (int)Math.Round(b.Sell * s), (int)Math.Round(b.Xp * s));
    }

    /// <summary>Coins for one reforge of a tool of this tier.</summary>
    public static long Cost(int toolTier) => toolTier switch
    {
        1 => 5_000,
        2 => 50_000,
        3 => 500_000,
        _ => 0,
    };

    /// <summary>The chance in percent that a reforge lands on an edge.</summary>
    public static double Chance(ToolEdge edge) => 100.0 * edge.Weight / Edges.Sum(e => e.Weight);
}

/// <summary>A tool was reforged.</summary>
public sealed record Reforged(CropDef Crop, ToolEdge Edge, ToolEdge? Before, long Coins);

public sealed partial class GameEngine
{
    /// <summary>The edge on a crop's tool, or null.</summary>
    public ToolEdge? ToolEdgeOf(CropDef crop) => Reforging.Find(GetTool(crop).Edge);

    /// <summary>What a crop's tool's edge gives (nothing if it has none).</summary>
    public StatBonus EdgeBonus(CropDef crop) =>
        ToolEdgeOf(crop) is { } edge && GetTool(crop).Tier > 0 ? Reforging.Bonus(edge, GetTool(crop).Tier) : new StatBonus();

    public bool CanReforge(CropDef crop, out string reason)
    {
        int tier = GetTool(crop).Tier;
        if (tier <= 0)
        {
            reason = $"Craft a {Tools.ToolName(crop)} first";
            return false;
        }
        long cost = Reforging.Cost(tier);
        if (State.Coins < cost)
        {
            reason = $"Needs {cost - State.Coins:N0} more coins";
            return false;
        }
        reason = "";
        return true;
    }

    /// <summary>Pays to put a random edge on a crop's tool (it can land on the same one again).</summary>
    public Reforged? Reforge(CropDef crop, out string reason)
    {
        if (!CanReforge(crop, out reason)) return null;
        var tool = GetTool(crop);
        long cost = Reforging.Cost(tool.Tier);
        var before = ToolEdgeOf(crop);
        double roll = _rng.NextDouble() * Reforging.Edges.Sum(e => e.Weight);
        var edge = Reforging.Edges[^1];
        foreach (var e in Reforging.Edges)
        {
            roll -= e.Weight;
            if (roll < 0)
            {
                edge = e;
                break;
            }
        }
        State.Coins -= cost;
        tool.Edge = edge.Id;
        State.Stats.CoinsReforging += cost;
        RaiseChanged();
        return new Reforged(crop, edge, before, cost);
    }
}
