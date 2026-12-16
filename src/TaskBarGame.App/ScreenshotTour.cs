using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskBarGame.Core;

namespace TaskBarGame.App;

/// <summary>
/// Plays a demo field and saves screenshots of the strip and every panel tab, then quits.
/// Run with: TaskBarGame.exe --screenshots path\to\folder
/// (Used to make the screenshots in docs/screenshots. Your real save file is never touched.)
/// </summary>
internal sealed class ScreenshotTour
{
    private readonly GameHost _host;
    private readonly StripWindow _strip;
    private readonly string _folder;

    public ScreenshotTour(GameHost host, StripWindow strip, string folder)
    {
        _host = host;
        _strip = strip;
        _folder = Path.GetFullPath(folder);
    }

    /// <summary>The folder after "--screenshots", or null when the game should start normally.</summary>
    public static string? OutputFolder(string[] args)
    {
        int index = Array.IndexOf(args, "--screenshots");
        if (index < 0) return null;
        return index + 1 < args.Length ? args[index + 1] : "screenshots";
    }

    /// <summary>A field a few hours in, with crops grown so the farmer has a row to sweep.</summary>
    public static GameState CreateDemoState()
    {
        var state = GameState.CreateNew();
        state.GardenXp = 60_000;                               // Garden 8
        state.FarmingXp = FarmingSkill.TotalXpFor(18) - 2;     // the first crop broken levels up
        state.Coins = 48_250;

        // About an hour and a half of Bazaar prices, and a couple of orders waiting.
        var market = new GameEngine(state, new Random(4));
        state.Inventory["packed_carrot"] = 20;
        market.Tick(90 * 60);
        market.CreateSellOffer("packed_carrot", 6, market.BazaarBuyPrice(Items.Packed(Crops.Carrot)) + 20, out _);
        market.CreateBuyOrder("packed_melon", 8, market.BazaarSellPrice(Items.Packed(Crops.Melon)) - 30, out _);

        state.Field.CropId = "wheat";
        state.Field.Length = 16;
        state.Field.Tiles.Clear();
        double[] growth = { 1, 1, 1, 0.2, 1, 1, 0.5, 1, 1, 1, 0.8, 1, 1, 0.1, 1, 1 };
        foreach (double g in growth) state.Field.Tiles.Add(g * Crops.Wheat.RegrowSeconds);

        state.Tools["wheat"] = new ToolState { Tier = 2, Breaks = 7_420 };
        state.Tools["carrot"] = new ToolState { Tier = 1, Breaks = 2_310 };
        state.Tools["potato"] = new ToolState { Tier = 1, Breaks = 1_150 };
        foreach (var slot in Armour.Slots) state.Armour[slot] = 1;
        state.Armour[ArmourSlot.Helmet] = 2;
        state.Talismans[TalismanFamily.Clover] = 2;
        state.Talismans[TalismanFamily.Swiftstep] = 1;
        state.Talismans[TalismanFamily.Scholar] = 1;
        state.Compactor = 1;
        state.Settings.AutoSellCrops.Add("potato");
        state.Settings.LockedItems.Add("packed_melon");
        state.Settings.CompactorSkips.Add("carrot");
        state.Settings.Hat = "cap";
        state.Settings.Outfit = "harvest";

        state.Collections["wheat"] = 52_000;
        state.Collections["carrot"] = 30_000;
        state.Collections["potato"] = 20_000;
        state.Collections["sugarcane"] = 4_000;
        state.Collections["pumpkin"] = 900;
        state.Collections["melon"] = 2_500;
        state.Collections["cocoa"] = 50;
        state.Inventory["wheat"] = 340;
        state.Inventory["packed_wheat"] = 6;
        state.Inventory["dense_wheat"] = 1;
        state.Inventory["carrot"] = 120;
        state.Inventory["potato"] = 95;
        state.Inventory["packed_melon"] = 9;
        state.Inventory["sugarcane"] = 75; // enough for a Cane Cutter: shows "Upgrades 1"
        state.Stats.TotalBreaks = 18_730;
        state.Stats.HandBreaks = 412;
        state.Stats.CoinsEarned = 96_420;
        state.Stats.ItemsCrafted = 10;

        state.Settings.HideInFullscreen = false;
        // The garden: visitors arrived during the warm-up above; some tokens, and the Composter at work.
        state.Garden.NextVisitorSeconds = 9 * 60;
        state.Garden.Tokens = 23;
        state.Garden.VisitorsServed = 14;
        state.Garden.Compost = 7;
        state.Garden.Matter = 6_200;
        state.Garden.CompostProgress = 240;
        state.Garden.Upgrades["rich_soil"] = 2;
        state.Garden.Upgrades["busy_composter"] = 1;
        state.Garden.Boosts["fertiliser"] = 14 * 60;
        state.Garden.OwnedCosmetics.Add("hood");
        state.RareFinds["clover"] = new RareFindState { Found = 3, Held = 2 };
        state.RareFinds["seed"] = new RareFindState { Found = 1, Held = 1 };

        // Fishing: Level 12 with an Angler's Rod, Oilskin armour, bait, and the boat trip to Driftwood Cove.
        var fishing = state.Fishing;
        fishing.Xp = FishingSkill.TotalXpFor(12) + 4_000;
        fishing.Rod = 2;
        foreach (var slot in Armour.Slots) fishing.Armour[slot] = 1;
        fishing.Armour[ArmourSlot.Helmet] = 2;
        fishing.BoatTrips.Add(Places.DriftwoodCove.Id);
        fishing.Bait = FishingItems.WrigglerBait.Id;
        fishing.Catches = 1_150;
        state.Settings.AutoSellItems.Add("tincan");
        fishing.Treasures = 21;
        foreach (var (id, held, caught) in new (string, long, long)[]
        {
            ("perch", 46, 300), ("carp", 120, 280), ("trout", 64, 150), ("pike", 38, 90), ("eel", 4, 12),
            ("lilypad", 30, 80), ("clay", 22, 60), ("inksac", 18, 40), ("mackerel", 12, 30), ("seabass", 2, 3),
            ("waxedcanvas", 3, 9), ("brasshook", 2, 6), ("spool", 1, 4), ("riverpearl", 1, 1),
            ("tincan", 14, 25), ("soggyboot", 9, 18), ("tanglednet", 7, 12), ("brokenbottle", 5, 10),
            ("wrigglerbait", 140, 0), ("glimmerbait", 25, 0), ("rumblebait", 20, 0),
            ("lurkerhide", 3, 7), ("reedscale", 1, 2),
        })
        {
            state.Inventory[id] = held;
            if (caught > 0) fishing.Caught[id] = caught;
        }
        foreach (var (crop, edge) in new[] { ("wheat", "lucky"), ("carrot", "sharp"), ("potato", "brisk") })
            if (state.Tools.TryGetValue(crop, out var tool) && tool.Tier > 0) tool.Edge = edge;
        fishing.Parts[RodParts.Hook] = 1;
        fishing.Creatures["boglurker"] = 5;
        fishing.Trophies["perch"] = CatchQuality.Prize;
        fishing.Trophies["carp"] = CatchQuality.Fine;
        fishing.Trophies["trout"] = CatchQuality.Record;
        fishing.Trophies["pike"] = CatchQuality.Fine;
        fishing.Creatures["reedserpent"] = 1;

        // Pets, pests and the weather: rain now, a thunderstorm on the way, a mouse and a frog out.
        state.Weather.Current = WeatherKind.Rain;
        state.Weather.SecondsLeft = 9 * 60;
        state.Weather.Next = WeatherKind.Thunderstorm;
        state.Weather.Seen[WeatherKind.Rain] = 6;
        state.Weather.Seen[WeatherKind.Windy] = 3;
        state.Weather.Seen[WeatherKind.Fog] = 2;
        state.Weather.Seen[WeatherKind.Thunderstorm] = 1;
        state.Pets.Owned["mouse"] = new PetState { Found = 2, Xp = Pets.TotalXpFor(Pets.Find("mouse")!, 12) + 1_800 };
        state.Pets.Owned["rabbit"] = new PetState { Found = 1, Xp = Pets.TotalXpFor(Pets.Find("rabbit")!, 4) + 600 };
        state.Pets.Owned["frog"] = new PetState { Found = 1, Xp = Pets.TotalXpFor(Pets.Find("frog")!, 9) + 900 };
        state.Pets.Owned["duck"] = new PetState { Found = 1, Xp = Pets.TotalXpFor(Pets.Find("duck")!, 2) };
        state.Pets.Farming = "mouse";
        state.Pets.Fishing = "frog";
        state.PestsSquashed["slug"] = 41;
        state.PestsSquashed["beetle"] = 23;
        state.PestsSquashed["mole"] = 9;
        state.Inventory["slime"] = 11;
        state.Inventory["beetleshell"] = 6;
        state.Inventory["moleclaw"] = 2;
        state.Inventory["pettreat"] = 2;
        state.Field.Pests.Add(new PestOnField { Tile = 5, PestId = "slug", Age = 10 });
        state.Field.Pests.Add(new PestOnField { Tile = 11, PestId = "beetle", Age = 5 });

        Cosmetics.TakeNewlyUnlocked(new GameEngine(state, new Random(1))); // no "new hat" pop-up in the pictures
        state.LastSavedUtc = DateTime.UtcNow;
        return state;
    }

    public async Task RunAsync()
    {
        Directory.CreateDirectory(_folder);

        // Let the farmer get going (so a "+N" has floated up), then catch the moment a crop breaks.
        await Wait(1.6);
        await NextHarvest(TimeSpan.FromSeconds(6));
        await Wait(0.1);
        SaveStrip("strip.png");

        // ...and the moment they teleport from the end of the row back to the start.
        await NextTeleport(TimeSpan.FromSeconds(10));
        await Wait(FarmerAgent.TeleportDuration * 0.75);
        SaveStrip("strip-teleport.png");

        // A thunderstorm, then a rainbow.
        _host.Engine.SetWeather(WeatherKind.Thunderstorm, 10 * 60);
        await Wait(1.5);
        SaveStrip("strip-storm.png");
        // Let the storm's toast and then the rainbow's own toast finish, so the arch is in full view.
        await Wait(7.5);
        _host.Engine.SetWeather(WeatherKind.Rainbow, 5 * 60);
        await Wait(8);
        SaveStrip("strip-rainbow.png");
        _host.Engine.SetWeather(WeatherKind.Rain, 9 * 60);

        // Off to Willow Lake: a fish biting, then the catch flying back to the pontoon.
        _host.Engine.TravelTo(Places.WillowLake.Id, out _);
        await Wait(0.5);
        await NextPhase(AnglerPhase.Biting, 0.3, TimeSpan.FromSeconds(40));
        SaveStrip("strip-lake.png");
        await NextPhase(AnglerPhase.Reeling, 0.45, TimeSpan.FromSeconds(5));
        SaveStrip("strip-lake-catch.png");

        // A hotspot shimmering on the lake, with the bobber in it.
        _host.Engine.StartHotspot(at: 9);
        await NextPhase(AnglerPhase.Waiting, 0.3, TimeSpan.FromSeconds(20));
        SaveStrip("strip-lake-hotspot.png");

        // A lake creature on the line: a Reed Serpent rising out of Willow Lake, half beaten.
        _host.Engine.NextCatchCreature = LakeCreatures.ReedSerpent;
        await NextPhase(AnglerPhase.Fighting, 0.45, TimeSpan.FromSeconds(40));
        SaveStrip("strip-lake-creature.png");
        await NextPhase(AnglerPhase.Resting, 0.1, TimeSpan.FromSeconds(10));

        // Driftwood Cove, with Rusty Rowan on his jetty.
        _host.Engine.TravelTo(Places.DriftwoodCove.Id, out _);
        await Wait(0.5);
        await NextPhase(AnglerPhase.Waiting, 0.1, TimeSpan.FromSeconds(10));
        SaveStrip("strip-cove.png");

        // A Harvest Fair contest part-way through (the Farming tab shows it), with a few ribbons won before.
        var fair = _host.Engine.State.Fair;
        fair.Ribbons = 7;
        fair.Contests = 6;
        fair.Medals[Medal.Gold] = 2;
        fair.Medals[Medal.Silver] = 3;
        fair.Stall[HarvestFair.RibbonSoil.Id] = 2;
        _host.Engine.StartContest(_host.Engine.FieldCrop);
        fair.Score = (_host.Engine.MedalMark(Medal.Silver) + _host.Engine.MedalMark(Medal.Gold)) / 2;
        fair.SecondsLeft = 8 * 60 + 25;
        _host.Engine.TravelTo(Places.Field, out _);
        await Wait(1.5);
        SaveStrip("strip-fair.png");

        _strip.TogglePanel();
        await Wait(0.8);
        var panel = _strip.Panel ?? throw new InvalidOperationException("The garden panel didn't open.");
        string[] tabs = { "garden", "farming", "fishing", "upgrades", "collections", "pets", "visitors", "bazaar", "inventory", "wardrobe", "settings" };
        string[] alsoScrolledDown = { "garden", "farming", "fishing", "upgrades", "collections", "pets", "visitors", "inventory", "settings" };
        for (int i = 0; i < tabs.Length; i++)
        {
            panel.Tabs.SelectedIndex = i;
            await Wait(0.5);
            SaveElement((FrameworkElement)panel.Content, $"panel-{tabs[i]}.png");

            // The Fishing, Pets and Upgrades tabs are long: the bait and the junk shop, the pets, and the whetstone in the middle, too.
            if (tabs[i] is "fishing" or "pets" or "upgrades" && panel.Tabs.SelectedContent is ScrollViewer middle)
            {
                middle.ScrollToVerticalOffset(middle.ScrollableHeight * (tabs[i] switch { "pets" => 0.3, "upgrades" => 0.36, _ => 0.55 }));
                await Wait(0.4);
                SaveElement((FrameworkElement)panel.Content, $"panel-{tabs[i]}-middle.png");
                middle.ScrollToHome();
            }

            // ...and the bottom of the longer tabs (the crop guide, the Compactor, auto-sell, pop-ups).
            if (Array.IndexOf(alsoScrolledDown, tabs[i]) >= 0 && panel.Tabs.SelectedContent is ScrollViewer scroller)
            {
                scroller.ScrollToEnd();
                await Wait(0.4);
                SaveElement((FrameworkElement)panel.Content, $"panel-{tabs[i]}-bottom.png");
                scroller.ScrollToHome();
            }
        }
        panel.Close();
        _host.Engine.TravelTo(Places.Field, out _);

        // "Only show it when I hover" mode: just the farmer and the ripe-crop badge.
        _host.Settings.StripMode = StripMode.OnHover;
        _host.ApplySettings();
        await Wait(1.0);
        SaveStrip("strip-hover-mode.png");
    }

    private static Task Wait(double seconds) => Task.Delay(TimeSpan.FromSeconds(seconds));

    private Task NextHarvest(TimeSpan timeout)
    {
        var done = new TaskCompletionSource();
        void OnHarvest(BreakResult _) => done.TrySetResult();
        _host.Engine.Broke += OnHarvest;
        return Task.WhenAny(done.Task, Task.Delay(timeout))
            .ContinueWith(_ => _host.Engine.Broke -= OnHarvest, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Waits until the angler is <paramref name="progress"/> of the way through a phase.</summary>
    private async Task NextPhase(AnglerPhase phase, double progress, TimeSpan timeout)
    {
        var until = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < until && !(_host.Angler.Phase == phase && _host.Angler.Progress >= progress))
            await Task.Delay(30);
    }

    private Task NextTeleport(TimeSpan timeout)
    {
        var done = new TaskCompletionSource();
        void OnTeleport() => done.TrySetResult();
        _host.Farmer.Teleported += OnTeleport;
        return Task.WhenAny(done.Task, Task.Delay(timeout))
            .ContinueWith(_ => _host.Farmer.Teleported -= OnTeleport, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Draws the strip (and anything floating above it) trimmed to the parts you can see.</summary>
    private void SaveStrip(string name)
    {
        var image = Render(_strip.Root);
        Save(TrimToContent(image, padding: 12), name);
    }

    /// <summary>Draws a window's contents at 2x size, keeping see-through parts see-through.</summary>
    private void SaveElement(FrameworkElement element, string name) => Save(Render(element), name);

    private static BitmapSource Render(FrameworkElement element)
    {
        const double scale = 2;
        element.UpdateLayout();
        var image = new RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth * scale), (int)Math.Ceiling(element.ActualHeight * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        image.Render(element);
        image.Freeze();
        return image;
    }

    /// <summary>Crops away fully see-through edges.</summary>
    private static BitmapSource TrimToContent(BitmapSource image, int padding)
    {
        int width = image.PixelWidth, height = image.PixelHeight;
        var pixels = new uint[width * height];
        image.CopyPixels(pixels, width * 4, 0);

        int left = width, top = height, right = -1, bottom = -1;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (pixels[y * width + x] >> 24 == 0) continue;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y);
        }
        if (right < 0) return image;

        left = Math.Max(0, left - padding);
        top = Math.Max(0, top - padding);
        right = Math.Min(width - 1, right + padding);
        bottom = Math.Min(height - 1, bottom + padding);
        return new CroppedBitmap(image, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
    }

    private void Save(BitmapSource image, string name)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(_folder, name));
        encoder.Save(file);
    }
}
