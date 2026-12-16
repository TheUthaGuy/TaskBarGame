namespace TaskBarGame.Core;

// =====================================================================================================
// Hotspots: every few minutes of fishing, a patch of the lake starts to shimmer. While it lasts, the
// farmer casts into it, and catches there come quicker and bring up more creatures and treasure.
// They only appear while the game is open and the farmer is fishing. Change any number here to rebalance.
// =====================================================================================================

public static class Hotspots
{
    /// <summary>Seconds a hotspot lasts.</summary>
    public const double Seconds = 3 * 60;

    /// <summary>Fewest and most seconds of fishing between one hotspot ending and the next.</summary>
    public const double MinGapSeconds = 4 * 60, MaxGapSeconds = 8 * 60;

    /// <summary>What fishing in a hotspot gives.</summary>
    public static readonly FishingBonus Bonus = new(Speed: 40, Treasure: 1, Creature: 3);
}

/// <summary>A hotspot appeared at <paramref name="At"/> (in crops along the lake).</summary>
public sealed record HotspotAppeared(LakeDef Lake, double At);

public sealed partial class GameEngine
{
    /// <summary>A hotspot appeared on the lake the farmer is fishing on.</summary>
    public event Action<HotspotAppeared>? HotspotStarted;

    /// <summary>Where the hotspot is (in crops along the lake), or null if there isn't one now.</summary>
    public double? HotspotAt => IsFishing && State.Fishing.HotspotLeft > 0 ? State.Fishing.HotspotAt : null;

    /// <summary>Seconds the hotspot has left (0 if there isn't one).</summary>
    public double HotspotSecondsLeft => HotspotAt is null ? 0 : State.Fishing.HotspotLeft;

    private void HotspotTick(double seconds)
    {
        var fishing = State.Fishing;
        if (CurrentLake is not { } lake)
        {
            fishing.HotspotLeft = 0;
            return;
        }
        if (fishing.HotspotLeft > 0)
        {
            fishing.HotspotLeft = Math.Max(0, fishing.HotspotLeft - seconds);
            if (fishing.HotspotLeft == 0)
            {
                fishing.NextHotspotIn = Hotspots.MinGapSeconds + _rng.NextDouble() * (Hotspots.MaxGapSeconds - Hotspots.MinGapSeconds);
                RaiseChanged();
            }
            return;
        }
        fishing.NextHotspotIn -= seconds;
        if (fishing.NextHotspotIn > 0) return;
        StartHotspot(lake);
    }

    /// <summary>Starts a hotspot now on the lake the farmer is on (also for tests and the screenshot tour).</summary>
    public void StartHotspot(LakeDef? lake = null, double? at = null)
    {
        lake ??= CurrentLake;
        if (lake is null) return;
        // Somewhere the bobber can reach: past the nearest cast and short of the far end.
        double far = Math.Max(AnglerAgent.NearestCast + 1, FieldLength - 1.5);
        State.Fishing.HotspotAt = at ?? AnglerAgent.NearestCast + _rng.NextDouble() * (far - AnglerAgent.NearestCast);
        State.Fishing.HotspotLeft = Hotspots.Seconds;
        if (!_quiet) HotspotStarted?.Invoke(new HotspotAppeared(lake, State.Fishing.HotspotAt));
        RaiseChanged();
    }
}
