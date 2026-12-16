namespace TaskBarGame.Core;

// =====================================================================================================
// The Harvest Fair: from Garden Level 4, every hour of play a 20-minute contest is held for one crop.
// Every one of that crop you harvest while it runs counts. Reach the Bronze, Silver or Gold mark for a
// medal and Fair Ribbons, which buy lasting Harvest Fortune (or Garden Tokens) at the ribbon stall.
// The marks are set from how fast you could farm that crop when the contest starts, so switching to
// it straight away and helping by hand is what wins Gold. The fair only runs while the game is open.
// Change any number here to rebalance it.
// =====================================================================================================

public enum Medal { None, Bronze, Silver, Gold }

/// <summary>Something sold for Fair Ribbons at the ribbon stall.</summary>
/// <param name="MaxLevel">How many times it can be bought (0 = as often as you like).</param>
/// <param name="CostPerLevel">Ribbons for level N = N × this (or always this, if it can be bought as often as you like).</param>
public sealed record RibbonStallItem(string Id, string Name, string Description, int MaxLevel, int CostPerLevel)
{
    public int Cost(int nextLevel) => MaxLevel == 0 ? CostPerLevel : CostPerLevel * nextLevel;
}

/// <summary>A contest started.</summary>
public sealed record ContestStart(CropDef Crop, long Bronze, long Silver, long Gold, double Seconds);

/// <summary>A contest ended, or reached a new medal while it was running.</summary>
public sealed record ContestMedal(CropDef Crop, long Score, Medal Medal, int Ribbons);

public static class HarvestFair
{
    /// <summary>The fair opens at this Garden level.</summary>
    public const int GardenLevel = 4;

    /// <summary>Seconds a contest runs.</summary>
    public const double ContestSeconds = 20 * 60;

    /// <summary>Seconds between one contest ending and the next starting (while the game is open).</summary>
    public const double BreakSeconds = 40 * 60;

    /// <summary>Seconds until the first contest once the fair opens.</summary>
    public const double FirstContestSeconds = 3 * 60;

    /// <summary>Each medal's mark, as a share of what the farmer would harvest in the contest at the start's pace.</summary>
    public static double Share(Medal medal) => medal switch
    {
        Medal.Bronze => 0.3,
        Medal.Silver => 0.6,
        Medal.Gold => 0.85,
        _ => 0,
    };

    /// <summary>Fair Ribbons for finishing with a medal.</summary>
    public static int Ribbons(Medal medal) => medal switch
    {
        Medal.Bronze => 1,
        Medal.Silver => 2,
        Medal.Gold => 4,
        _ => 0,
    };

    public static string ColorHex(Medal medal) => medal switch
    {
        Medal.Bronze => "#D08A4A",
        Medal.Silver => "#C8D0D8",
        Medal.Gold => "#F2C230",
        _ => "#6A7480",
    };

    /// <summary>Harvest Fortune for every crop from each level of <see cref="RibbonSoil"/>.</summary>
    public const int FortunePerSoilLevel = 3;

    /// <summary>Garden Tokens for one <see cref="TokenSwap"/>.</summary>
    public const int TokensPerSwap = 3;

    public static readonly RibbonStallItem RibbonSoil = new("ribbonsoil", "Prize-Winning Soil",
        $"+{FortunePerSoilLevel} Harvest Fortune for every crop, for good", 10, 2);

    public static readonly RibbonStallItem TokenSwap = new("tokenswap", "Garden Tokens",
        $"{TokensPerSwap} Garden Tokens for the Visitor Shop", 0, 1);

    public static readonly IReadOnlyList<RibbonStallItem> Stall = new[] { RibbonSoil, TokenSwap };

    public static RibbonStallItem? FindStallItem(string? id) => Stall.FirstOrDefault(i => i.Id == id);
}

/// <summary>The Harvest Fair: running contests, medals and the ribbon stall.</summary>
public sealed partial class GameEngine
{
    /// <summary>A contest started (not raised while the game is closed: the fair waits).</summary>
    public event Action<ContestStart>? ContestStarted;

    /// <summary>The running contest reached a new medal.</summary>
    public event Action<ContestMedal>? ContestMedalReached;

    /// <summary>A contest ended, with the medal won (None if none).</summary>
    public event Action<ContestMedal>? ContestEnded;

    public bool IsFairOpen => GardenLevel >= HarvestFair.GardenLevel;

    /// <summary>The crop of the contest that's running, or null between contests.</summary>
    public CropDef? ContestCrop => State.Fair.Running && Crops.TryGet(State.Fair.CropId, out var crop) ? crop : null;

    /// <summary>Seconds until the running contest ends, or until the next one starts.</summary>
    public double FairSecondsLeft => State.Fair.SecondsLeft;

    public long ContestScore => State.Fair.Score;

    /// <summary>How many of the contest's crop a medal needs (0 between contests).</summary>
    public long MedalMark(Medal medal) => medal switch
    {
        Medal.Bronze => State.Fair.Bronze,
        Medal.Silver => State.Fair.Silver,
        Medal.Gold => State.Fair.Gold,
        _ => 0,
    };

    /// <summary>The medal the running contest's score has reached.</summary>
    public Medal ContestMedalNow => MedalFor(State.Fair.Score);

    private Medal MedalFor(long score)
    {
        if (!State.Fair.Running) return Medal.None;
        if (score >= State.Fair.Gold) return Medal.Gold;
        if (score >= State.Fair.Silver) return Medal.Silver;
        return score >= State.Fair.Bronze ? Medal.Bronze : Medal.None;
    }

    public long Ribbons => State.Fair.Ribbons;

    public int StallLevel(RibbonStallItem item) => State.Fair.Stall.GetValueOrDefault(item.Id);

    /// <summary>Harvest Fortune from Prize-Winning Soil.</summary>
    public int FairFortune => StallLevel(HarvestFair.RibbonSoil) * HarvestFair.FortunePerSoilLevel;

    /// <summary>Gold medals ever won (for the Showground Red outfit).</summary>
    public long GoldMedals => State.Fair.Medals.GetValueOrDefault(Medal.Gold);

    /// <summary>Moves the fair on: counts down the contest or the break between contests.</summary>
    private void FairTick(double seconds)
    {
        var fair = State.Fair;
        if (!IsFairOpen) return;
        if (!fair.Opened)
        {
            fair.Opened = true;
            fair.SecondsLeft = HarvestFair.FirstContestSeconds;
        }
        fair.SecondsLeft -= seconds;
        if (fair.SecondsLeft > 0) return;
        if (fair.Running) EndContest();
        else StartContest();
    }

    /// <summary>Starts a contest now for a crop (a random unlocked one, not the last one, if null).</summary>
    public void StartContest(CropDef? crop = null)
    {
        var fair = State.Fair;
        var choices = UnlockedCrops.Where(c => c.Id != fair.LastCropId).ToList();
        if (choices.Count == 0) choices = UnlockedCrops.ToList();
        crop ??= choices[_rng.Next(choices.Count)];

        // The marks: what the farmer would harvest of this crop in the whole contest, at today's pace.
        double expected = BreaksPerSecond(crop) * HarvestFair.ContestSeconds * ExpectedDrops(crop, handBreak: false);
        long Mark(Medal medal) => Math.Max(1, (long)Math.Round(expected * HarvestFair.Share(medal) / 10) * 10);

        fair.Opened = true;
        fair.Running = true;
        fair.CropId = crop.Id;
        fair.LastCropId = crop.Id;
        fair.Score = 0;
        fair.Bronze = Mark(Medal.Bronze);
        fair.Silver = Math.Max(fair.Bronze + 1, Mark(Medal.Silver));
        fair.Gold = Math.Max(fair.Silver + 1, Mark(Medal.Gold));
        fair.SecondsLeft = HarvestFair.ContestSeconds;
        fair.Contests++;
        if (!_quiet) ContestStarted?.Invoke(new ContestStart(crop, fair.Bronze, fair.Silver, fair.Gold, fair.SecondsLeft));
        RaiseChanged();
    }

    private void EndContest()
    {
        var fair = State.Fair;
        var crop = ContestCrop!;
        var medal = ContestMedalNow;
        int ribbons = HarvestFair.Ribbons(medal);
        fair.Ribbons += ribbons;
        if (medal != Medal.None) fair.Medals[medal] = fair.Medals.GetValueOrDefault(medal) + 1;
        fair.BestScore[crop.Id] = Math.Max(fair.BestScore.GetValueOrDefault(crop.Id), fair.Score);
        var result = new ContestMedal(crop, fair.Score, medal, ribbons);
        fair.Running = false;
        fair.SecondsLeft = HarvestFair.BreakSeconds;
        if (!_quiet) ContestEnded?.Invoke(result);
        RaiseChanged();
    }

    /// <summary>Counts a harvest towards the running contest (only while the game is open).</summary>
    private void CountForContest(CropDef crop, long drops)
    {
        if (_quiet || ContestCrop != crop) return;
        var before = ContestMedalNow;
        State.Fair.Score += drops;
        var after = ContestMedalNow;
        if (after > before) ContestMedalReached?.Invoke(new ContestMedal(crop, State.Fair.Score, after, HarvestFair.Ribbons(after)));
    }

    public bool CanBuyFromStall(RibbonStallItem item, out string reason)
    {
        int level = StallLevel(item);
        if (item.MaxLevel > 0 && level >= item.MaxLevel)
        {
            reason = "Maxed out";
            return false;
        }
        int cost = item.Cost(level + 1);
        if (Ribbons < cost)
        {
            reason = $"Needs {cost - Ribbons} more Fair Ribbon{(cost - Ribbons == 1 ? "" : "s")}";
            return false;
        }
        reason = "";
        return true;
    }

    /// <summary>Buys one level of something at the ribbon stall.</summary>
    public bool BuyFromStall(RibbonStallItem item, out string reason)
    {
        if (!CanBuyFromStall(item, out reason)) return false;
        int level = StallLevel(item) + 1;
        State.Fair.Ribbons -= item.Cost(level);
        if (item == HarvestFair.TokenSwap) State.Garden.Tokens += HarvestFair.TokensPerSwap;
        else State.Fair.Stall[item.Id] = level;
        RaiseChanged();
        return true;
    }
}

/// <summary>Everything about the Harvest Fair that's saved.</summary>
public sealed class FairState
{
    /// <summary>The fair has opened (the first contest's countdown has started).</summary>
    public bool Opened { get; set; }

    /// <summary>A contest is running (otherwise it's the break before the next one).</summary>
    public bool Running { get; set; }

    /// <summary>Seconds until the contest ends, or until the next one starts.</summary>
    public double SecondsLeft { get; set; } = HarvestFair.FirstContestSeconds;

    /// <summary>The running contest's crop.</summary>
    public string? CropId { get; set; }

    /// <summary>The last contest's crop (the next one is a different crop, if there's a choice).</summary>
    public string? LastCropId { get; set; }

    /// <summary>The running contest's score: its crop harvested since it started.</summary>
    public long Score { get; set; }

    public long Bronze { get; set; }
    public long Silver { get; set; }
    public long Gold { get; set; }

    public long Ribbons { get; set; }
    public long Contests { get; set; }

    /// <summary>Medals ever won.</summary>
    public Dictionary<Medal, long> Medals { get; set; } = new();

    /// <summary>The best score in a contest, by crop id.</summary>
    public Dictionary<string, long> BestScore { get; set; } = new();

    /// <summary>Levels bought at the ribbon stall, by item id.</summary>
    public Dictionary<string, int> Stall { get; set; } = new();

    public void Normalize()
    {
        Medals ??= new();
        BestScore ??= new();
        Stall ??= new();
        foreach (var key in Medals.Keys.ToList())
            if (key is <= Medal.None or > Medal.Gold || Medals[key] <= 0) Medals.Remove(key);
        foreach (var key in BestScore.Keys.ToList())
            if (!Crops.TryGet(key, out _) || BestScore[key] <= 0) BestScore.Remove(key);
        foreach (var key in Stall.Keys.ToList())
        {
            if (HarvestFair.FindStallItem(key) is not { MaxLevel: > 0 } item) Stall.Remove(key);
            else Stall[key] = Math.Clamp(Stall[key], 0, item.MaxLevel);
        }
        if (Running && (!Crops.TryGet(CropId, out _) || Gold <= 0)) Running = false;
        double max = Running ? HarvestFair.ContestSeconds : HarvestFair.BreakSeconds;
        if (!double.IsFinite(SecondsLeft) || SecondsLeft <= 0 || SecondsLeft > max) SecondsLeft = Running ? max : HarvestFair.FirstContestSeconds;
        Score = Math.Max(0, Score);
        Ribbons = Math.Max(0, Ribbons);
        Contests = Math.Max(0, Contests);
    }
}
