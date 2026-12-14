using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TaskBarGame.Core;

namespace TaskBarGame.App;

/// <summary>
/// The weather over the strip (rain, wind, fog, storms and rainbows), the pet that follows the farmer,
/// and pests on the crops.
/// </summary>
public partial class StripWindow
{
    private static readonly Brush RainBrush = Format.Brush("#B059A8EE");
    private static readonly Brush StormRainBrush = Format.Brush("#C0A8C8FF");
    private static readonly Brush WindBrush = Format.Brush("#70FFFFFF");
    private static readonly Brush FogBrush = Format.Brush("#28D8E0E8");
    private static readonly Brush FlashBrush = Format.Brush("#FFFFFFFF");

    private Canvas _weatherLayer = new();
    private readonly List<Particle> _weatherParticles = new();
    private readonly List<Rectangle> _fogBands = new();
    private Rectangle? _flash;
    private Image? _rainbow;
    private double _weatherSpawn;
    private double _flashIn = 5;
    private WeatherKind _builtWeather = WeatherKind.Clear;
    private bool _forecastShown;

    private Image _weatherIcon = new();
    private TextBlock _weatherTip = new();

    private Image _pet = new();
    private readonly ScaleTransform _petFlip = new(1, 1);
    private double _petX = double.NaN;
    private int _petFacing = 1;
    private string? _petId;

    private readonly TranslateTransform _pestWiggle = new();

    // ================================================================== building

    /// <summary>The layer the weather is drawn on: over the crops, under the farmer.</summary>
    private void BuildWeatherLayer()
    {
        _weatherLayer = new Canvas { IsHitTestVisible = false, ClipToBounds = false };
        Root.Children.Add(_weatherLayer);
        _weatherParticles.Clear();
        _fogBands.Clear();
        _flash = null;
        _rainbow = null;
        _builtWeather = (WeatherKind)(-1);
    }

    /// <summary>The weather's little picture, left of the levels under the coins. Click it for the Pets tab.</summary>
    private FrameworkElement BuildWeatherIcon()
    {
        _weatherTip = new TextBlock();
        _weatherIcon = new Image
        {
            Width = Math.Round(_fontSize * 1.15),
            Height = Math.Round(_fontSize * 1.15),
            Stretch = Stretch.Fill,
            Margin = new Thickness(0, 0, 3, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = new ToolTip { Content = _weatherTip },
        };
        RenderOptions.SetBitmapScalingMode(_weatherIcon, BitmapScalingMode.NearestNeighbor);
        ToolTipService.SetInitialShowDelay(_weatherIcon, 200);
        _weatherIcon.MouseLeftButtonUp += (_, e) => { OpenPanelOn("PetsTab"); e.Handled = true; };
        return _weatherIcon;
    }

    private void BuildPet()
    {
        _pet = SpriteImage(null, _tile);
        _pet.IsHitTestVisible = false;
        _pet.RenderTransformOrigin = new Point(0.5, 0.5);
        _pet.RenderTransform = _petFlip;
        _pet.Visibility = Visibility.Hidden;
        Root.Children.Add(_pet);
        _petX = double.NaN;
    }

    // ================================================================== every frame

    /// <summary>Left and right edge of the row (with its pads), where the weather falls.</summary>
    private (double Left, double Right) WeatherSpan() => (_stripLeft + _pad, TileLeft(Engine.FieldLength + 1));

    private void UpdateWeather(double dt)
    {
        var kind = Engine.Weather.Kind;
        if (!_expanded || _hiddenForFullscreen)
        {
            if (_weatherLayer.Visibility != Visibility.Hidden) _weatherLayer.Visibility = Visibility.Hidden;
            return;
        }
        if (_weatherLayer.Visibility != Visibility.Visible) _weatherLayer.Visibility = Visibility.Visible;
        if (kind != _builtWeather) SetUpWeather(kind);

        var (left, right) = WeatherSpan();
        double top = PopupSpace + _unit, bottom = PopupSpace + _stripHeight;
        double pixel = Math.Max(1, _unit);

        // New drops and gusts, more for a wider row.
        double perSecond = kind switch
        {
            WeatherKind.Rain => 1.4,
            WeatherKind.Thunderstorm => 2.6,
            WeatherKind.Windy => 0.35,
            WeatherKind.Rainbow => 0.15,
            _ => 0,
        } * (right - left) / _tile;
        _weatherSpawn += perSecond * dt;
        while (_weatherSpawn >= 1)
        {
            _weatherSpawn -= 1;
            SpawnWeatherParticle(kind, left, right, top, pixel);
        }

        for (int i = _weatherParticles.Count - 1; i >= 0; i--)
        {
            var p = _weatherParticles[i];
            p.Age += dt;
            p.Vy += p.Gravity * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            if (p.Age >= p.Life || p.Y > bottom - p.Shape.Height || p.X > right)
            {
                _weatherLayer.Children.Remove(p.Shape);
                _weatherParticles.RemoveAt(i);
                continue;
            }
            Canvas.SetLeft(p.Shape, p.X);
            Canvas.SetTop(p.Shape, p.Y);
        }

        // Fog drifts slowly along the row.
        for (int i = 0; i < _fogBands.Count; i++)
        {
            var band = _fogBands[i];
            double x = Canvas.GetLeft(band) + (i % 2 == 0 ? 1 : -1) * 3 * pixel * dt;
            if (x > right) x = left - band.Width;
            if (x < left - band.Width) x = right;
            Canvas.SetLeft(band, x);
        }

        // Lightning now and then.
        if (_flash is not null)
        {
            _flashIn -= dt;
            if (_flashIn <= 0)
            {
                _flash.Opacity = 0.35;
                _flashIn = 4 + _rng.NextDouble() * 9;
            }
            _flash.Opacity = Math.Max(0, _flash.Opacity - dt * 2.2);
        }

        if (_rainbow is not null) _rainbow.Opacity = 0.65 + 0.15 * Math.Sin(_time * 1.5);
    }

    /// <summary>Clears the last weather's drops and sets up the new one's fog, lightning or rainbow.</summary>
    private void SetUpWeather(WeatherKind kind)
    {
        _builtWeather = kind;
        _weatherLayer.Children.Clear();
        _weatherParticles.Clear();
        _fogBands.Clear();
        _flash = null;
        _rainbow = null;

        var (left, right) = WeatherSpan();
        double pixel = Math.Max(1, _unit);
        switch (kind)
        {
            case WeatherKind.Fog:
                for (int i = 0; i < 5; i++)
                {
                    var band = new Rectangle
                    {
                        Width = _tile * (3 + _rng.Next(4)),
                        Height = pixel * (3 + _rng.Next(4)),
                        Fill = FogBrush,
                        RadiusX = pixel * 2,
                        RadiusY = pixel * 2,
                    };
                    Place(_weatherLayer, band, left + _rng.NextDouble() * (right - left), PopupSpace + _unit + pixel * (2 + 3 * i));
                    _fogBands.Add(band);
                }
                break;
            case WeatherKind.Thunderstorm:
                _flash = new Rectangle { Width = _stripWidth, Height = _stripHeight, Fill = FlashBrush, Opacity = 0 };
                Place(_weatherLayer, _flash, _stripLeft, PopupSpace);
                _flashIn = 1.5;
                break;
            case WeatherKind.Rainbow:
                double size = 3 * _tile;
                _rainbow = SpriteImage(_host.Sprites["weather_rainbow"], size);
                // The sprite's arch ends on row 11: stand it on the top edge of the strip.
                Place(_weatherLayer, _rainbow, Math.Max(left, right - size - _tile), PopupSpace - 11 * size / 16);
                break;
        }
    }

    private void SpawnWeatherParticle(WeatherKind kind, double left, double right, double top, double pixel)
    {
        Rectangle shape;
        var p = new Particle(shape = new Rectangle()) { Life = 3 };
        switch (kind)
        {
            case WeatherKind.Rain:
            case WeatherKind.Thunderstorm:
                bool storm = kind == WeatherKind.Thunderstorm;
                shape.Width = pixel;
                shape.Height = pixel * (storm ? 3 : 2);
                shape.Fill = storm ? StormRainBrush : RainBrush;
                p.X = left + _rng.NextDouble() * (right - left);
                p.Y = top;
                p.Vx = (storm ? -8 : -3) * pixel;
                p.Vy = (storm ? 70 : 50) * pixel;
                break;
            case WeatherKind.Windy:
                shape.Width = pixel * (5 + _rng.Next(6));
                shape.Height = pixel;
                shape.Fill = WindBrush;
                p.X = left - shape.Width + _rng.NextDouble() * (right - left) * 0.5;
                p.Y = top + pixel * (1 + _rng.Next(12));
                p.Vx = (60 + _rng.NextDouble() * 30) * pixel;
                p.Life = 1.5;
                break;
            default: // Rainbow: little sparkles that drift up
                shape.Width = pixel;
                shape.Height = pixel;
                shape.Fill = RareBrushes[_rng.Next(RareBrushes.Count)];
                p.X = left + _rng.NextDouble() * (right - left);
                p.Y = _tileTop + _tile * 0.8;
                p.Vy = -(6 + _rng.NextDouble() * 6) * pixel;
                p.Life = 1.6;
                break;
        }
        shape.IsHitTestVisible = false;
        Place(_weatherLayer, shape, p.X, p.Y);
        _weatherParticles.Add(p);
    }

    /// <summary>The pet that's out trots along behind the farmer (or sits on the pontoon while they fish).</summary>
    private void UpdatePet(double dt)
    {
        var pet = Engine.FollowingPet;
        if (pet is null || !_expanded || _hiddenForFullscreen)
        {
            if (_pet.Visibility != Visibility.Hidden) _pet.Visibility = Visibility.Hidden;
            _petX = double.NaN;
            return;
        }
        if (pet.Id != _petId)
        {
            _petId = pet.Id;
            _pet.Source = _host.Sprites.PetIcon(pet);
            _petX = double.NaN;
        }

        double farmerX = Canvas.GetLeft(_farmer);
        double y = Canvas.GetTop(_farmer);
        if (double.IsNaN(farmerX) || double.IsNaN(y)) return;
        int facing;
        double target, opacity = _farmer.Opacity;
        bool moving;
        if (Engine.IsFishing && _lakeArea is not null)
        {
            // Sitting on the pontoon, just behind the farmer.
            facing = 1;
            target = farmerX - _tile * 0.8;
            moving = false;
        }
        else
        {
            var farmer = _host.Farmer;
            facing = farmer.Facing;
            target = farmerX - facing * _tile * 0.85;
            moving = farmer.Action == FarmerAction.Walking;
            if (farmer.IsTeleporting && farmer.TeleportProgress >= 0.5) _petX = target; // through the pad with the farmer
        }

        if (double.IsNaN(_petX) || Math.Abs(target - _petX) > 4 * _tile) _petX = target;
        double before = _petX;
        _petX += (target - _petX) * Math.Min(1, dt * 9);
        if (Math.Abs(_petX - before) > 0.05) _petFacing = _petX > before ? 1 : -1;
        else _petFacing = facing;

        double lift = moving ? Math.Round(Math.Abs(Math.Sin(_time * 11))) * _unit : 0;
        if (pet.Id == "bee") lift = Math.Round(5 + 1.5 * Math.Sin(_time * 4)) * _unit; // bees fly
        Canvas.SetLeft(_pet, Math.Round(_petX / _unit) * _unit);
        Canvas.SetTop(_pet, y - lift);
        _petFlip.ScaleX = _petFacing;
        _pet.Opacity = opacity;
        if (_pet.Visibility != Visibility.Visible) _pet.Visibility = Visibility.Visible;
    }

    /// <summary>Pests on the crops, wriggling.</summary>
    private void UpdatePests()
    {
        _pestWiggle.X = Math.Round(Math.Sin(_time * 5)) * _unit * 0.5;
        foreach (var view in _tiles)
        {
            var pest = Engine.PestAt(view.Index);
            var source = pest is null ? null : _host.Sprites.PestIcon(pest.Pest);
            if (!ReferenceEquals(view.Pest.Source, source)) view.Pest.Source = source;
        }
    }

    /// <summary>The weather icon's tooltip, and a heads-up when a storm or rainbow is on its way.</summary>
    private void UpdateWeatherHud()
    {
        var weather = Engine.Weather;
        var source = _host.Sprites.WeatherIcon(weather);
        if (!ReferenceEquals(_weatherIcon.Source, source)) _weatherIcon.Source = source;
        var next = Engine.NextWeather;
        _weatherTip.Text = $"{weather.Name}: {Format.Duration(Engine.WeatherSecondsLeft)} left\n{weather.DescribeEffects()}\n"
                           + $"Next: {next.Name} ({next.DescribeEffects()})\nClick for the Pets tab (weather, pets and pests)";

        bool special = next.Kind is WeatherKind.Thunderstorm or WeatherKind.Rainbow;
        if (special && !_forecastShown && Engine.WeatherSecondsLeft <= 120)
        {
            _forecastShown = true;
            QueueToast($"{next.Name.ToUpperInvariant()} COMING!", $"In about {Format.Duration(Engine.WeatherSecondsLeft)}: {next.DescribeEffects()}.",
                Format.Brush(next.ColorHex), 6, PopupKind.Weather);
        }
    }

    // ================================================================== events

    private void OnWeatherChanged(WeatherChange change)
    {
        _forecastShown = false;
        var weather = change.To;
        if (weather.Kind is WeatherKind.Fog or WeatherKind.Thunderstorm or WeatherKind.Rainbow)
        {
            QueueToast($"{weather.Name.ToUpperInvariant()}!", $"{weather.Description} {Capitalise(weather.DescribeEffects())} "
                + $"Lasts about {Format.Duration(Engine.WeatherSecondsLeft)}.",
                Format.Brush(weather.ColorHex), 7, PopupKind.Weather, ("See the weather", () => OpenPanelOn("PetsTab")));
        }
        else if (_expanded && !_hiddenForFullscreen && Settings.ShowFloatingText)
        {
            double x = Canvas.GetLeft(_farmer) + _tile / 2;
            AddTextFloater(weather.Kind == WeatherKind.Clear ? "The sky clears" : weather.Name + "!", x, _tileTop - 3 * _unit,
                Format.Brush(weather.ColorHex), life: 2);
        }
    }

    private static string Capitalise(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..] + ".";

    private void OnPetFound(PetDrop drop)
    {
        var pet = drop.Pet;
        var brush = Format.Brush(Rarities.ColorHex(pet.Rarity));
        if (_expanded && !_hiddenForFullscreen && _unit > 0)
        {
            double x = drop.TileIndex >= 0 && drop.TileIndex < _tiles.Count ? TileLeft(drop.TileIndex) : Canvas.GetLeft(_farmer);
            Sparkle(x, RareBrushes, 24);
            AddTextFloater($"{Rarities.Name(pet.Rarity)} PET!", x + _tile / 2, _tileTop - 4 * _unit, brush, life: 2.4);
        }
        string body = drop.First
            ? $"A new {pet.Skill.ToString().ToLowerInvariant()} pet! {pet.Flavour} "
              + (Engine.ActivePet(pet.Skill)?.Id == pet.Id ? "It's out and following you" : "Take it out on the Pets tab")
              + $": {Pets.Describe(pet, 1)}, more as it levels up."
            : $"Another {pet.Name}! It turned into {Format.Number((long)drop.XpGiven)} XP for your {pet.Name} (level {Engine.PetLevel(pet)}).";
        QueueToast($"{Rarities.Name(pet.Rarity)} PET: {pet.Name.ToUpperInvariant()}!", body, brush, 10, PopupKind.Pet,
            ("See your pets", () => OpenPanelOn("PetsTab")));
    }

    private void OnPetLeveledUp(PetLevelUp levelUp)
    {
        if (!_expanded || _hiddenForFullscreen || Engine.FollowingPet?.Id != levelUp.Pet.Id || !Settings.ShowFloatingText) return;
        double x = Canvas.GetLeft(_pet);
        if (double.IsNaN(x)) return;
        AddTextFloater($"{levelUp.Pet.Name} level {levelUp.NewLevel}!", x + _tile / 2, _tileTop - 2 * _unit,
            Format.Brush(Rarities.ColorHex(levelUp.Pet.Rarity)), life: 2);
    }

    private void OnPestAppeared(PestOnField pest)
    {
        if (!_expanded || _hiddenForFullscreen || pest.Tile >= _tiles.Count || Engine.IsFishing) return;
        UpdatePests();
        if (Settings.ShowFloatingText)
            AddTextFloater($"{pest.Pest.Name}!", TileLeft(pest.Tile) + _tile / 2, _tileTop - _unit, DangerBrush, life: 1.6);
    }

    private void OnPestSquashed(PestSquash squash)
    {
        UpdatePests();
        if (!_expanded || _hiddenForFullscreen || squash.TileIndex < 0 || squash.TileIndex >= _tiles.Count || _unit <= 0) return;
        double left = TileLeft(squash.TileIndex);
        var c = squash.Pest.Colours;
        Sparkle(left, new[] { ColourBrush(c.A), ColourBrush(c.E), ColourBrush(c.a) }, 10, gravity: true);
        if (!Settings.ShowFloatingText) return;
        var loot = squash.Pest.Loot;
        AddTextFloater($"+{squash.Loot} {loot.Name}", left + _tile / 2, _tileTop - _unit, Format.Brush(loot.ColorHex));
        if (squash.ByHand)
            AddTextFloater($"Squashed! +{Format.Number(squash.FarmingXp, 0)} Farming XP", left + _tile / 2, _tileTop + _fontSize, XpBrush, delay: 0.15);
    }

    private static Brush ColourBrush(uint argb) =>
        new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));

    /// <summary>A burst of pixels from a crop (rising sparkles, or bits that fall when <paramref name="gravity"/>).</summary>
    private void Sparkle(double left, IReadOnlyList<Brush> brushes, int count, bool gravity = false)
    {
        double pixel = Math.Max(2, _unit);
        for (int i = 0; i < count; i++)
        {
            var shape = new Rectangle { Width = pixel, Height = pixel, Fill = brushes[_rng.Next(brushes.Count)], IsHitTestVisible = false };
            var particle = new Particle(shape)
            {
                X = left + _tile * (0.1 + 0.8 * _rng.NextDouble()),
                Y = _tileTop + _tile * (0.2 + 0.6 * _rng.NextDouble()),
                Vx = (_rng.NextDouble() * 2 - 1) * (gravity ? 14 : 10) * pixel,
                Vy = -(12 + _rng.NextDouble() * 16) * pixel,
                Gravity = gravity ? 120 * pixel : -4 * pixel,
                Life = gravity ? 0.5 + _rng.NextDouble() * 0.3 : 0.8 + _rng.NextDouble() * 0.6,
            };
            Place(_fxLayer, shape, particle.X, particle.Y);
            _particles.Add(particle);
        }
    }

    /// <summary>What a pest on a crop says when you hover over it.</summary>
    private string DescribePest(PestOnField pest)
    {
        var def = pest.Pest;
        string farmer = pest.Age >= Pests.FarmerSquashSeconds
            ? "The farmer will squash it on their next pass."
            : $"The farmer squashes it on their way past in {Format.Duration(Pests.FarmerSquashSeconds - pest.Age)}.";
        return $"A {def.Name} is on this {Engine.FieldCrop.Name}! It costs the row {Pests.FortunePenalty} Harvest Fortune.\n"
               + $"Click to squash it: {Pests.HandLootMultiplier}x {def.Loot.Name}. {farmer}";
    }
}
