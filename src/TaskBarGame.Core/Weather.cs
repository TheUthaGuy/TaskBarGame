namespace TaskBarGame.Core;

// =====================================================================================================
// Weather: it changes every 10 to 20 minutes, the same at the field and on every lake. Every kind of
// weather is good for something (none of it is a penalty), and the rare ones are worth waiting for:
// some fish only bite in them, pests like some of them, and a Rainbow makes rare finds and pets
// more likely. Change any number here to rebalance the weather.
// =====================================================================================================

public enum WeatherKind { Clear, Rain, Windy, Fog, Thunderstorm, Rainbow }

/// <summary>One kind of weather and what it does while it lasts.</summary>
/// <param name="Weight">How often it comes compared with the others (Clear is the most common).</param>
/// <param name="MinMinutes">Shortest spell of it.</param>
/// <param name="MaxMinutes">Longest spell of it.</param>
/// <param name="Farming">Bonus to farming while it lasts.</param>
/// <param name="Fishing">Bonus to fishing while it lasts.</param>
/// <param name="PestMultiplier">How much more often pests turn up (1 = normal).</param>
/// <param name="LuckMultiplier">How much more likely rare finds and pets are (1 = normal).</param>
/// <param name="ColorHex">Accent colour for its name.</param>
public sealed record WeatherDef(
    WeatherKind Kind,
    string Name,
    string Description,
    int Weight,
    double MinMinutes,
    double MaxMinutes,
    StatBonus Farming,
    FishingBonus Fishing,
    double PestMultiplier,
    double LuckMultiplier,
    string ColorHex)
{
    public string Id => Kind.ToString().ToLowerInvariant();

    /// <summary>Its little picture in sprites.txt ("weather_rain").</summary>
    public string Sprite => "weather_" + Id;

    /// <summary>"+20 Harvest Fortune, +15 Fishing Speed, pests 2x as often".</summary>
    public string DescribeEffects()
    {
        var parts = new List<string>();
        if (!Farming.IsEmpty) parts.Add(Farming.Describe());
        if (!Fishing.IsEmpty) parts.Add(Fishing.Describe());
        if (LuckMultiplier > 1) parts.Add($"rare finds and pets {LuckMultiplier:0.#}x as likely");
        if (PestMultiplier > 1) parts.Add($"pests {PestMultiplier:0.#}x as often");
        if (Places.WeatherCatches(Kind).Any())
            parts.Add("only now: " + string.Join(", ", Places.WeatherCatches(Kind).Select(c => c.Item.Name).Distinct()));
        return parts.Count == 0 ? "Nothing special" : string.Join(", ", parts);
    }
}

public static class Weathers
{
    public static readonly WeatherDef Clear = new(WeatherKind.Clear, "Clear skies",
        "A calm, sunny day.",
        40, 10, 20, new StatBonus(), new FishingBonus(), 1, 1, "#F5C542");

    public static readonly WeatherDef Rain = new(WeatherKind.Rain, "Rain",
        "The crops drink it up and the fish come up to feed. Slugs love it.",
        25, 10, 20, new StatBonus(Fortune: 20), new FishingBonus(Speed: 15), 2, 1, "#59A8EE");

    public static readonly WeatherDef Windy = new(WeatherKind.Windy, "Windy",
        "A breeze at your back, and the wind stirs things up off the lake bed. Locusts ride it in.",
        15, 8, 15, new StatBonus(Speed: 10), new FishingBonus(Treasure: 1), 1.5, 1, "#B8E0C8");

    public static readonly WeatherDef Fog = new(WeatherKind.Fog, "Fog",
        "Quiet and grey. You learn a lot when you can't see far, and strange fish come up.",
        10, 8, 15, new StatBonus(Xp: 15), new FishingBonus(Speed: 5, Creature: 2), 1, 1, "#B0B8C0");

    public static readonly WeatherDef Thunderstorm = new(WeatherKind.Thunderstorm, "Thunderstorm",
        "Big drops, big catches, big treasure. Pests come out in force.",
        7, 6, 10, new StatBonus(Fortune: 40), new FishingBonus(Speed: 10, Treasure: 3, Creature: 3), 3, 1, "#B58AE8");

    public static readonly WeatherDef Rainbow = new(WeatherKind.Rainbow, "Rainbow",
        "Rare and short. Everything feels lucky: rare finds and pets are three times as likely.",
        3, 5, 5, new StatBonus(Fortune: 25), new FishingBonus(Speed: 25), 1, 3, "#F06A9E");

    public static readonly IReadOnlyList<WeatherDef> All = new[] { Clear, Rain, Windy, Fog, Thunderstorm, Rainbow };

    public static WeatherDef Get(WeatherKind kind) => All.First(w => w.Kind == kind);

    public static WeatherDef? Find(string? id) => All.FirstOrDefault(w => w.Id == id);

    /// <summary>Roughly what share of the time it's this weather (weight times average length).</summary>
    public static double TimeShare(WeatherDef weather) =>
        weather.Weight * (weather.MinMinutes + weather.MaxMinutes) / All.Sum(w => w.Weight * (w.MinMinutes + w.MaxMinutes));
}

/// <summary>The weather now, how long it lasts, and what comes next (the forecast).</summary>
public sealed class WeatherState
{
    public WeatherKind Current { get; set; } = WeatherKind.Clear;
    public double SecondsLeft { get; set; } = 10 * 60;
    public WeatherKind Next { get; set; } = WeatherKind.Rain;

    /// <summary>Spells of each weather seen, for the Pets tab.</summary>
    public Dictionary<WeatherKind, long> Seen { get; set; } = new();

    public void Normalize()
    {
        Seen ??= new();
        if (!Enum.IsDefined(Current)) Current = WeatherKind.Clear;
        if (!Enum.IsDefined(Next)) Next = WeatherKind.Clear;
        var current = Weathers.Get(Current);
        if (!double.IsFinite(SecondsLeft) || SecondsLeft <= 0 || SecondsLeft > current.MaxMinutes * 60)
            SecondsLeft = current.MinMinutes * 60;
    }
}

/// <summary>A change in the weather.</summary>
public sealed record WeatherChange(WeatherDef From, WeatherDef To);

/// <summary>The weather: what it is, the forecast, and how it moves on.</summary>
public sealed partial class GameEngine
{
    /// <summary>The weather changed (not raised while the game was closed).</summary>
    public event Action<WeatherChange>? WeatherChanged;

    public WeatherDef Weather => Weathers.Get(State.Weather.Current);
    public WeatherDef NextWeather => Weathers.Get(State.Weather.Next);
    public double WeatherSecondsLeft => State.Weather.SecondsLeft;

    /// <summary>
    /// Picks the weather after <paramref name="after"/>: by weight, never the same special weather
    /// twice in a row (Clear can follow Clear).
    /// </summary>
    private WeatherKind RollWeather(WeatherKind after)
    {
        var options = Weathers.All.Where(w => w.Kind == WeatherKind.Clear || w.Kind != after).ToList();
        return Pick(options, w => w.Weight).Kind;
    }

    private double RollWeatherSeconds(WeatherDef weather) =>
        (weather.MinMinutes + _rng.NextDouble() * (weather.MaxMinutes - weather.MinMinutes)) * 60;

    /// <summary>Runs the weather clock. Returns how many times the weather changed.</summary>
    private int WeatherTick(double seconds)
    {
        var weather = State.Weather;
        int changes = 0;
        while (seconds > 0)
        {
            if (seconds < weather.SecondsLeft)
            {
                weather.SecondsLeft -= seconds;
                break;
            }
            seconds -= weather.SecondsLeft;
            var from = Weather;
            weather.Current = weather.Next;
            weather.Next = RollWeather(weather.Current);
            weather.SecondsLeft = RollWeatherSeconds(Weather);
            weather.Seen[weather.Current] = weather.Seen.GetValueOrDefault(weather.Current) + 1;
            changes++;
            if (!_quiet) WeatherChanged?.Invoke(new WeatherChange(from, Weather));
        }
        if (changes > 0) RaiseChanged();
        return changes;
    }

    /// <summary>For tests and the screenshot tour: sets the weather now (and how long it lasts).</summary>
    public void SetWeather(WeatherKind kind, double? seconds = null)
    {
        var from = Weather;
        State.Weather.Current = kind;
        State.Weather.SecondsLeft = seconds ?? RollWeatherSeconds(Weathers.Get(kind));
        if (State.Weather.Next == kind && kind != WeatherKind.Clear) State.Weather.Next = WeatherKind.Clear;
        if (!_quiet && from.Kind != kind) WeatherChanged?.Invoke(new WeatherChange(from, Weather));
        RaiseChanged();
    }
}
