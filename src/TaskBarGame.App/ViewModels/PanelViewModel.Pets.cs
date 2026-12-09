using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TaskBarGame.Core;

namespace TaskBarGame.App.ViewModels;

/// <summary>The Pets tab: the weather and forecast, your pets, pests and the treat bench.</summary>
public sealed partial class PanelViewModel
{
    private ImageSource? _weatherIcon;
    private string _weatherTitle = "";
    private string _weatherEffects = "";
    private ImageSource? _nextWeatherIcon;
    private string _nextWeatherText = "";
    private string _petsTitle = "";
    private string _petsMessage = "";
    private string _pestsTitle = "";
    private string _pestsText = "";
    private string _treatsText = "";

    public ImageSource? WeatherIcon { get => _weatherIcon; private set => Set(ref _weatherIcon, value); }
    public string WeatherTitle { get => _weatherTitle; private set => Set(ref _weatherTitle, value); }
    public string WeatherEffects { get => _weatherEffects; private set => Set(ref _weatherEffects, value); }
    public ImageSource? NextWeatherIcon { get => _nextWeatherIcon; private set => Set(ref _nextWeatherIcon, value); }
    public string NextWeatherText { get => _nextWeatherText; private set => Set(ref _nextWeatherText, value); }
    public IReadOnlyList<WeatherGuideRow> WeatherGuide { get; private set; } = Array.Empty<WeatherGuideRow>();

    public string PetsTitle { get => _petsTitle; private set => Set(ref _petsTitle, value); }

    /// <summary>What just happened on the Pets tab ("Fed your Field Mouse a Pet Treat.").</summary>
    public string PetsMessage { get => _petsMessage; private set => Set(ref _petsMessage, value); }

    public IReadOnlyList<PetRow> FarmingPetRows { get; private set; } = Array.Empty<PetRow>();
    public IReadOnlyList<PetRow> FishingPetRows { get; private set; } = Array.Empty<PetRow>();

    public string PestsTitle { get => _pestsTitle; private set => Set(ref _pestsTitle, value); }
    public string PestsText { get => _pestsText; private set => Set(ref _pestsText, value); }
    public IReadOnlyList<PestRow> PestRows { get; private set; } = Array.Empty<PestRow>();

    /// <summary>"You have 3 Pet Treats and 1 Golden Treat.", or how to get some.</summary>
    public string TreatsText { get => _treatsText; private set => Set(ref _treatsText, value); }
    public IReadOnlyList<TradeRow> TreatBenchRows { get; private set; } = Array.Empty<TradeRow>();

    private void InitPets()
    {
        void Done(string message)
        {
            PetsMessage = message;
            _host.Save();
            Refresh();
        }

        WeatherGuide = Weathers.All.Select(w => new WeatherGuideRow(_host, w)).ToList();
        FarmingPetRows = Pets.For(PetSkill.Farming).Select(p => new PetRow(_host, p, Done)).ToList();
        FishingPetRows = Pets.For(PetSkill.Fishing).Select(p => new PetRow(_host, p, Done)).ToList();
        PestRows = Pests.All.Select(p => new PestRow(_host, p)).ToList();
        TreatBenchRows = Trades.From(TradeSource.TreatBench).Select(t => new TradeRow(_host, t, Done)).ToList();
    }

    private void RefreshPets()
    {
        var weather = Engine.Weather;
        WeatherIcon = _host.Sprites.WeatherIcon(weather);
        WeatherTitle = $"{weather.Name} · {Format.Duration(Engine.WeatherSecondsLeft)} left";
        WeatherEffects = weather.Description + " " + char.ToUpperInvariant(weather.DescribeEffects()[0]) + weather.DescribeEffects()[1..] + ".";
        var next = Engine.NextWeather;
        NextWeatherIcon = _host.Sprites.WeatherIcon(next);
        NextWeatherText = $"Next: {next.Name}. {char.ToUpperInvariant(next.DescribeEffects()[0])}{next.DescribeEffects()[1..]}.";
        foreach (var row in WeatherGuide) row.Update();

        PetsTitle = $"Pets: {Engine.PetsOwned} of {Pets.All.Count}";
        foreach (var row in FarmingPetRows.Concat(FishingPetRows)) row.Update();

        int squashed = (int)Math.Min(int.MaxValue, Engine.State.PestsSquashed.Values.Sum());
        PestsTitle = $"Pests: {Format.Number(squashed)} squashed";
        int onField = Engine.PestsOnField.Count;
        PestsText = !Engine.PestsUnlocked
            ? $"Pests start turning up at Garden Level {Pests.GardenLevel}."
            : onField == 0
                ? $"No pests on your field right now. About 1 in {Format.Number((long)Math.Round(1 / Engine.PestChance))} crops broken brings one in this weather."
                : $"{onField} pest{(onField == 1 ? " is" : "s are")} on your field: {Engine.PestFortune} Harvest Fortune until "
                  + $"{(onField == 1 ? "it's" : "they're")} squashed. Click a pest on the strip for double loot.";
        foreach (var row in PestRows) row.Update();

        var held = PestItems.Treats.Select(t => (Item: Items.Of(t), Count: Engine.GetItem(t.Id))).Where(t => t.Count > 0).ToList();
        TreatsText = held.Count == 0
            ? "You have no treats yet. Make them from pest loot, then feed them to any pet you own (it doesn't need to be out)."
            : "You have " + string.Join(", ", held.Select(t => $"{Format.Number(t.Count)} {t.Item.Name}")) + ". Use the Feed button on a pet.";
        foreach (var row in TreatBenchRows) row.Update();
    }
}

/// <summary>One kind of weather in the Pets tab's weather guide.</summary>
public sealed class WeatherGuideRow : ObservableObject
{
    private readonly GameHost _host;
    private string _seenText = "";
    private bool _isNow;

    public WeatherGuideRow(GameHost host, WeatherDef weather)
    {
        _host = host;
        Weather = weather;
        Icon = host.Sprites.WeatherIcon(weather);
        double share = Weathers.TimeShare(weather) * 100;
        HowOften = share >= 10 ? $"about {share:0}% of the time" : $"about {share:0.#}% of the time";
        Effects = char.ToUpperInvariant(weather.DescribeEffects()[0]) + weather.DescribeEffects()[1..];
        NameBrush = Format.Brush(weather.ColorHex);
    }

    public WeatherDef Weather { get; }
    public ImageSource Icon { get; }
    public string Name => Weather.Name;
    public string HowOften { get; }
    public string Effects { get; }
    public Brush NameBrush { get; }
    public string SeenText { get => _seenText; private set => Set(ref _seenText, value); }
    public bool IsNow { get => _isNow; private set => Set(ref _isNow, value); }

    public void Update()
    {
        IsNow = _host.Engine.Weather == Weather;
        long seen = _host.Engine.State.Weather.Seen.GetValueOrDefault(Weather.Kind);
        SeenText = IsNow ? "Now!" : seen > 0 ? $"Seen {Format.Number(seen)}x" : "";
    }
}

/// <summary>One pet on the Pets tab: where it drops, its level and bonus, and buttons to take it out or feed it.</summary>
public sealed class PetRow : ObservableObject
{
    private readonly GameHost _host;
    private readonly Action<string> _done;
    private ImageSource? _icon;
    private string _name = "";
    private string _levelText = "";
    private string _bonusText = "";
    private double _progress;
    private bool _isOwned;
    private bool _isOut;
    private string _toggleText = "";
    private bool _canFeed;
    private string _feedText = "";
    private string _feedTip = "";

    public PetRow(GameHost host, PetDef pet, Action<string> done)
    {
        _host = host;
        _done = done;
        Pet = pet;
        RarityText = Rarities.Name(pet.Rarity);
        RarityBrush = Format.Brush(Rarities.ColorHex(pet.Rarity));
        SourceText = pet.DescribeSource();
        MaxText = "At level 30: " + Pets.Describe(pet, Pets.MaxLevel);
        ToggleCommand = new RelayCommand(() =>
        {
            if (!host.Engine.TogglePet(pet.Id)) return;
            done(host.Engine.ActivePet(pet.Skill)?.Id == pet.Id
                ? $"Your {pet.Name} is out and following the farmer {(pet.Skill == PetSkill.Farming ? "at the field" : "on the lake")}."
                : $"Put your {pet.Name} away.");
        });
        FeedCommand = new RelayCommand(Feed);
    }

    public PetDef Pet { get; }
    public string RarityText { get; }
    public Brush RarityBrush { get; }
    public string SourceText { get; }
    public string MaxText { get; }
    public ICommand ToggleCommand { get; }
    public ICommand FeedCommand { get; }
    public ImageSource? Icon { get => _icon; private set => Set(ref _icon, value); }
    public string Name { get => _name; private set => Set(ref _name, value); }
    public string LevelText { get => _levelText; private set => Set(ref _levelText, value); }
    public string BonusText { get => _bonusText; private set => Set(ref _bonusText, value); }
    public double Progress { get => _progress; private set => Set(ref _progress, value); }
    public bool IsOwned { get => _isOwned; private set => Set(ref _isOwned, value); }
    public bool IsOut { get => _isOut; private set => Set(ref _isOut, value); }
    public string ToggleText { get => _toggleText; private set => Set(ref _toggleText, value); }
    public bool CanFeed { get => _canFeed; private set => Set(ref _canFeed, value); }
    public string FeedText { get => _feedText; private set => Set(ref _feedText, value); }
    public string FeedTip { get => _feedTip; private set => Set(ref _feedTip, value); }

    /// <summary>The smallest treat you have (so a Golden Treat is never used by accident on a little top-up).</summary>
    private ItemDef? NextTreat =>
        PestItems.Treats.Select(Items.Of).FirstOrDefault(t => _host.Engine.GetItem(t) > 0);

    private void Feed()
    {
        if (NextTreat is not { } treat) return;
        var engine = _host.Engine;
        int before = engine.PetLevel(Pet);
        long eaten = engine.FeedPet(Pet.Id, treat.Id, 1, out string reason);
        int after = engine.PetLevel(Pet);
        _done(eaten <= 0 ? reason
            : $"Your {Pet.Name} ate a {treat.Name}" + (after > before ? $" and grew to level {after}!" : "."));
    }

    public void Update()
    {
        var engine = _host.Engine;
        var state = engine.PetState(Pet);
        IsOwned = state is not null;
        Icon = _host.Sprites.PetIcon(Pet, IsOwned);
        Name = IsOwned ? Pet.Name : "???";
        IsOut = engine.ActivePet(Pet.Skill)?.Id == Pet.Id;
        ToggleText = IsOut ? "Put away" : "Take out";
        if (state is null)
        {
            LevelText = "Not found yet";
            BonusText = Pet.Flavour;
            Progress = 0;
            CanFeed = false;
            FeedText = "Feed";
            FeedTip = "";
            return;
        }

        int level = Pets.LevelForXp(Pet, state.Xp);
        Progress = Pets.ProgressToNext(Pet, state.Xp);
        LevelText = level >= Pets.MaxLevel
            ? $"Level {level} (max)"
            : $"Level {level} · {Format.Number((long)(state.Xp - Pets.TotalXpFor(Pet, level)))} / {Format.Number((long)(Pets.TotalXpFor(Pet, level + 1) - Pets.TotalXpFor(Pet, level)))} XP";
        if (state.Found > 1) LevelText += $" · found {Format.Number(state.Found)}x";
        BonusText = (IsOut ? "Out now: " : "When out: ") + Pets.Describe(Pet, level);

        var treat = NextTreat;
        CanFeed = treat is not null && level < Pets.MaxLevel;
        FeedText = treat is null ? "Feed" : $"Feed {treat.Name}";
        FeedTip = treat is null
            ? "Make treats from pest loot at the treat bench (further down)"
            : $"+{Format.Number((long)PestItems.TreatXp(treat.Id)!.Value)} XP. You have {Format.Number(engine.GetItem(treat))}.";
    }
}

/// <summary>One kind of pest on the Pets tab: when it turns up, what it drops and how many you've squashed.</summary>
public sealed class PestRow : ObservableObject
{
    private readonly GameHost _host;
    private ImageSource? _icon;
    private string _countText = "";
    private double _rowOpacity = 1;

    public PestRow(GameHost host, PestDef pest)
    {
        _host = host;
        Pest = pest;
        LootIcon = host.Sprites.ItemIcon(pest.Loot);
        string likes = pest.Likes is { } weather ? $" · likes {Weathers.Get(weather).Name.ToLowerInvariant()}" : "";
        Details = $"From Garden Level {pest.GardenLevel}{likes} · drops {pest.Loot.Name}";
    }

    public PestDef Pest { get; }
    public string Name => Pest.Name;
    public string Details { get; }
    public ImageSource LootIcon { get; }
    public ImageSource? Icon { get => _icon; private set => Set(ref _icon, value); }
    public string CountText { get => _countText; private set => Set(ref _countText, value); }
    public double RowOpacity { get => _rowOpacity; private set => Set(ref _rowOpacity, value); }

    public void Update()
    {
        var engine = _host.Engine;
        long squashed = engine.PestsSquashed(Pest);
        bool unlocked = engine.GardenLevel >= Pest.GardenLevel;
        Icon = _host.Sprites.PestIcon(Pest, squashed > 0 || unlocked);
        RowOpacity = unlocked ? 1 : 0.5;
        CountText = $"Squashed {Format.Number(squashed)} · holding {Format.Number(engine.GetItem(Pest.Loot))} {Pest.Loot.Name}";
    }
}
