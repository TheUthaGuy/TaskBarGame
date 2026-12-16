using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskBarGame.Core;

namespace TaskBarGame.App;

/// <summary>Turns sprites from sprites.txt into WPF images (once each) and remembers them.</summary>
public sealed class SpriteCache
{
    // Light and dark colour for each tier, as 0xAARRGGBB. Index 0 = not owned.
    private readonly SpriteSheet _sheet;
    private readonly Dictionary<string, BitmapSource> _images = new();
    private readonly Dictionary<string, IReadOnlyList<Brush>> _particles = new();

    public SpriteCache(SpriteSheet sheet) => _sheet = sheet;

    public BitmapSource this[string name]
    {
        get
        {
            if (_images.TryGetValue(name, out var image)) return image;
            image = ToBitmap(_sheet[name], _sheet[name].Pixels);
            _images[name] = image;
            return image;
        }
    }

    public BitmapSource CropIcon(CropDef crop) => this[crop.RipeSprite];

    /// <summary>Any item's picture: the grown crop for crops (see <see cref="ItemContainer"/> for the sack or crate), or the fishing item.</summary>
    public BitmapSource ItemIcon(ItemDef item) => item.Crop is { } crop ? CropIcon(crop) : FishingIcon(item.Fishing!);

    // ------------------------------------------------------------------ fishing

    /// <summary>Each fish's colours: body, body dark, belly, fins (the A, a, E and Z letters in sprites.txt).</summary>
    private static readonly Dictionary<string, (uint A, uint a, uint E, uint Z)> FishColours = new()
    {
        ["perch"] = (0xFF8DB255, 0xFF4E7A2E, 0xFFF2E6A0, 0xFFE07A2E),
        ["carp"] = (0xFFC9A24A, 0xFF8A6A2A, 0xFFF2DCA0, 0xFFB5652E),
        ["trout"] = (0xFFB9C8C0, 0xFF7A9088, 0xFFF0B0B8, 0xFF8A9A92),
        ["pike"] = (0xFF6F9A52, 0xFF3E6A2E, 0xFFE8E8B0, 0xFF8A6A2A),
        ["eel"] = (0xFF7A8A5A, 0xFF3A4A2A, 0xFFC8C890, 0xFF4A5A3A),
        ["catfish"] = (0xFFA08A70, 0xFF6A5A48, 0xFFD8CCB0, 0xFF7A6A58),
        ["sturgeon"] = (0xFF9AA08A, 0xFF5E6452, 0xFFE0E2D0, 0xFF6E7460),
        ["goldencarp"] = (0xFFF2C230, 0xFFC08A10, 0xFFFFF0A0, 0xFFFF8A2A),
        ["mackerel"] = (0xFF6A9AD0, 0xFF22406A, 0xFFE8F0F0, 0xFF4A6A9A),
        ["seabass"] = (0xFFA8B8C8, 0xFF5E6E7E, 0xFFE8EEF2, 0xFF6A7A8A),
        ["snapper"] = (0xFFE8604E, 0xFFA83A2E, 0xFFFFC8B8, 0xFFF08A6A),
        ["swordfish"] = (0xFF5A7AC0, 0xFF22305E, 0xFFD8E4F0, 0xFF2A3A6A),
        ["ghostfish"] = (0xFFD8E4F0, 0xFF8A9AB0, 0xFFF4F8FF, 0xFFB0C0D8),
        ["lanternfish"] = (0xFF2A5A6A, 0xFF1A3440, 0xFF4AD9C8, 0xFFF2E05A),
        ["stormeel"] = (0xFF3A3A6A, 0xFF22223A, 0xFFF2E05A, 0xFF59C7EE),
        ["rainbowtrout"] = (0xFF8DB2D5, 0xFF5A7AA0, 0xFFF06A9E, 0xFFF2C230),
    };

    /// <summary>Each pet treat's colours (the bone).</summary>
    private static readonly Dictionary<string, (uint A, uint a)> TreatColours = new()
    {
        ["pettreat"] = (0xFFE07A8A, 0xFFA04A5A),
        ["bigpettreat"] = (0xFF59C7EE, 0xFF2C7AA0),
        ["goldentreat"] = (0xFFF2C230, 0xFFA87B16),
    };

    /// <summary>Each bait tin's label colours.</summary>
    private static readonly Dictionary<string, (uint A, uint a)> BaitColours = new()
    {
        ["wrigglerbait"] = (0xFFE07A8A, 0xFFA04A5A),
        ["glimmerbait"] = (0xFFF2D36B, 0xFFC99A2E),
        ["twinbait"] = (0xFF59C7EE, 0xFF2C7AA0),
        ["glowwormbait"] = (0xFF7FCF5A, 0xFF2E6B2E),
        ["rumblebait"] = (0xFFB58AE8, 0xFF6E4597),
    };

    /// <summary>Each rod's colours (handle, handle dark, rod, reel), by tier.</summary>
    private static readonly (uint A, uint a, uint E, uint Z)[] RodColours =
    {
        (0xFF9C7048, 0xFF6E4A30, 0xFFD9B87A, 0xFF8A8A8A),
        (0xFF9C7048, 0xFF6E4A30, 0xFFD9B87A, 0xFF8A8A8A), // Fishing Rod
        (0xFF2E6B2E, 0xFF1E4A1E, 0xFF7FCF5A, 0xFFC8D0D8), // Angler's
        (0xFF2C4F8F, 0xFF1A3260, 0xFF7AB8E8, 0xFFE8B923), // Lakewarden
        (0xFF4B2E70, 0xFF2E1A48, 0xFFB58AE8, 0xFFFFF0A0), // Stormcatcher
        (0xFFA87B16, 0xFF6E4E0A, 0xFFF2D36B, 0xFF4AD9C8), // Tidecaller
    };

    /// <summary>Each fishing armour set's colours (main, dark, light), by tier. Tier 0 is shown faded.</summary>
    private static readonly (uint A, uint a, uint E)[] FishingArmourColours =
    {
        (0xFFF2C230, 0xFFC08A10, 0xFFFFF0A0),
        (0xFFF2C230, 0xFFC08A10, 0xFFFFF0A0), // Oilskin: yellow
        (0xFF2C4F8F, 0xFF1A3260, 0xFF7AB8E8), // Mariner: navy
        (0xFF2A8A8A, 0xFF1A5A5A, 0xFF7FE6DA), // Deepwater: teal
    };

    /// <summary>A fishing item's picture: fish and bait in their own colours.</summary>
    public BitmapSource FishingIcon(FishingItemDef item)
    {
        if (FishColours.TryGetValue(item.Id, out var fish))
            return Recolored(item.Sprite, item.Id, new Dictionary<char, uint> { ['A'] = fish.A, ['a'] = fish.a, ['E'] = fish.E, ['Z'] = fish.Z });
        if (BaitColours.TryGetValue(item.Id, out var bait))
            return Recolored(item.Sprite, item.Id, new Dictionary<char, uint> { ['A'] = bait.A, ['a'] = bait.a });
        if (TreatColours.TryGetValue(item.Id, out var treat))
            return Recolored(item.Sprite, item.Id, new Dictionary<char, uint> { ['A'] = treat.A, ['a'] = treat.a });
        if (item.Kind == ItemKind.CreatureLoot)
        {
            // Creature drops are drawn in their own colour, with a darker shade and a lighter one.
            uint main = 0xFF000000 | Convert.ToUInt32(item.ColorHex.TrimStart('#'), 16);
            return Recolored(item.Sprite, item.Id, new Dictionary<char, uint>
                { ['A'] = main, ['a'] = Shade(main, 0.6), ['E'] = Tint(main, 0.55) });
        }
        return this[item.Sprite];
    }

    /// <summary>Each rod part tier's colours (main, dark, light). Tier 0 (not made yet) is shown faded.</summary>
    private static readonly (uint A, uint a, uint E)[] RodPartColours =
    {
        (0xFF8A8A8A, 0xFF4A4A4A, 0xFFC8D0D8),
        (0xFFC8D0D8, 0xFF6A7480, 0xFFFFFFFF), // tier 1: steel
        (0xFF4AD9C8, 0xFF1A6A62, 0xFFD2F6FF), // tier 2: tide blue
    };

    /// <summary>A hook, line or sinker in its tier's colours.</summary>
    public BitmapSource RodPartIcon(string slot, int tier)
    {
        tier = Math.Clamp(tier, 0, RodParts.MaxTier);
        var c = RodPartColours[tier];
        return Recolored("part_" + slot.ToLowerInvariant(), $"t{tier}",
            new Dictionary<char, uint> { ['A'] = c.A, ['a'] = c.a, ['E'] = c.E }, faded: tier == 0);
    }

    /// <summary>A lake creature in its own colours (<paramref name="found"/> false = a dark outline).</summary>
    public BitmapSource CreatureIcon(LakeCreatureDef creature, bool found = true)
    {
        var c = creature.Colours;
        var image = Recolored(creature.Shape, creature.Id, new Dictionary<char, uint> { ['A'] = c.A, ['a'] = c.a, ['E'] = c.E, ['Z'] = c.Z });
        return found ? image : Silhouette(image, "creature:" + creature.Id);
    }

    /// <summary>A colour made darker (0 = black, 1 = unchanged).</summary>
    private static uint Shade(uint argb, double keep) => Mix(argb, 0xFF000000, keep);

    /// <summary>A colour moved towards white (0 = unchanged, 1 = white).</summary>
    private static uint Tint(uint argb, double towardsWhite) => Mix(argb, 0xFFFFFFFF, 1 - towardsWhite);

    private static uint Mix(uint argb, uint other, double keep)
    {
        uint Channel(int shift) => (uint)Math.Round(((argb >> shift) & 0xFF) * keep + ((other >> shift) & 0xFF) * (1 - keep));
        return 0xFF000000 | Channel(16) << 16 | Channel(8) << 8 | Channel(0);
    }

    // ------------------------------------------------------------------ pets, pests and the weather

    /// <summary>A pet in its own colours, facing right (<paramref name="found"/> false = a dark outline).</summary>
    public BitmapSource PetIcon(PetDef pet, bool found = true)
    {
        var c = pet.Colours;
        var image = Recolored(pet.Shape, pet.Id, new Dictionary<char, uint> { ['A'] = c.A, ['a'] = c.a, ['E'] = c.E, ['Z'] = c.Z });
        return found ? image : Silhouette(image, "pet:" + pet.Id);
    }

    /// <summary>A pest in its own colours (<paramref name="found"/> false = a dark outline).</summary>
    public BitmapSource PestIcon(PestDef pest, bool found = true)
    {
        var c = pest.Colours;
        var image = Recolored(pest.Shape, pest.Id, new Dictionary<char, uint> { ['A'] = c.A, ['a'] = c.a, ['E'] = c.E, ['Z'] = c.Z });
        return found ? image : Silhouette(image, "pest:" + pest.Id);
    }

    public BitmapSource WeatherIcon(WeatherDef weather) => this[weather.Sprite];

    /// <summary>The dark outline of a picture (something you haven't found yet).</summary>
    private BitmapSource Silhouette(BitmapSource known, string id)
    {
        string key = "silhouette:" + id;
        if (_images.TryGetValue(key, out var image)) return image;
        var pixels = new uint[known.PixelWidth * known.PixelHeight];
        known.CopyPixels(pixels, known.PixelWidth * 4, 0);
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i] >> 24 != 0) pixels[i] = 0xAA3A4A3D;
        image = BitmapSource.Create(known.PixelWidth, known.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, known.PixelWidth * 4);
        image.Freeze();
        _images[key] = image;
        return image;
    }

    /// <summary>The dark outline of something you haven't caught yet (for the catch log).</summary>
    public BitmapSource UnknownIcon(FishingItemDef item)
    {
        string key = "unknown:" + item.Id;
        if (_images.TryGetValue(key, out var image)) return image;
        var known = FishingIcon(item);
        var pixels = new uint[known.PixelWidth * known.PixelHeight];
        known.CopyPixels(pixels, known.PixelWidth * 4, 0);
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i] >> 24 != 0) pixels[i] = 0xAA3A4A3D;
        image = BitmapSource.Create(known.PixelWidth, known.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, known.PixelWidth * 4);
        image.Freeze();
        _images[key] = image;
        return image;
    }

    public BitmapSource RodIcon(int tier)
    {
        var c = RodColours[Math.Clamp(tier, 0, Rods.MaxTier)];
        return Recolored("rod", $"t{tier}", new Dictionary<char, uint> { ['A'] = c.A, ['a'] = c.a, ['E'] = c.E, ['Z'] = c.Z });
    }

    /// <summary>A fishing armour piece in its set's colours; tier 0 (not crafted yet) is faded and grey.</summary>
    public BitmapSource FishingArmourIcon(ArmourSlot slot, int tier)
    {
        tier = Math.Clamp(tier, 0, FishingArmour.MaxTier);
        var c = FishingArmourColours[tier];
        return Recolored(FishingArmour.Sprite(slot), $"t{tier}",
            new Dictionary<char, uint> { ['A'] = c.A, ['a'] = c.a, ['E'] = c.E }, faded: tier == 0);
    }

    /// <summary>Rusty Rowan, who runs the junk shop at Driftwood Cove.</summary>
    public BitmapSource Rowan => Recolored("visitor", "rowan",
        new Dictionary<char, uint> { ['T'] = 0xFFA0582A, ['j'] = 0xFF6E3A1A, ['Q'] = 0xFF9A9A9A });

    /// <summary>A sack for packed crops, a crate for dense ones, nothing for plain crops.</summary>
    public BitmapSource? ItemContainer(ItemDef item) => item.Kind switch
    {
        ItemKind.Packed => this["sack"],
        ItemKind.Dense => this["crate"],
        _ => null,
    };

    /// <summary>Shirt, overalls and overalls-shadow colours for each outfit (see Cosmetics.Outfits).</summary>
    private static readonly Dictionary<string, (uint Shirt, uint Overalls, uint OverallsDark)> OutfitColours = new()
    {
        ["classic"] = (0xFFE04A3C, 0xFF4A7BD1, 0xFF2C4F8F),
        ["harvest"] = (0xFFF39A3C, 0xFF9C7048, 0xFF6E4A30),
        ["meadow"] = (0xFFF5F1E6, 0xFF4A9E3F, 0xFF2E6B2E),
        ["twilight"] = (0xFFC9A0FF, 0xFF4B3F8C, 0xFF2E2660),
        ["golden"] = (0xFFFFF0A0, 0xFFE8B923, 0xFFA87B16),
        ["wanderer"] = (0xFF59C7EE, 0xFF6E6E6E, 0xFF444444),
        ["beachcomber"] = (0xFFF5F1E6, 0xFF2A8A9A, 0xFF1A5A66),
        ["showground"] = (0xFFF2C230, 0xFFC0392B, 0xFF7A1E16),
    };

    /// <summary>
    /// A farmer frame in a hat and outfit. <paramref name="hoeTier"/> 0 or more = empty hands (the
    /// strip draws the tool separately); -1 = the frame as drawn. Other hats replace the straw hat in sprites.txt
    /// (h/H/e) and are lined up with its band, which moves down a pixel on some walking frames.
    /// </summary>
    public BitmapSource Farmer(string frame, int hoeTier, string hat, string outfit)
    {
        string key = $"{frame}#hoe{hoeTier}#{hat}#{outfit}";
        if (_images.TryGetValue(key, out var image)) return image;

        var sprite = _sheet[frame];
        var swaps = new Dictionary<uint, uint>();
        void Swap(char letter, uint colour)
        {
            if (_sheet.Palette.TryGetValue(letter, out var original)) swaps[original] = colour;
        }

        if (hoeTier >= 0)
        {
            // Take the little hoe drawn in sprites.txt out of the farmer's hands: the strip draws
            // the crop's real tool picture there instead.
            Swap('N', 0);
            Swap('n', 0);
            Swap('b', 0);
        }
        var (shirt, overalls, overallsDark) = OutfitColours.TryGetValue(outfit, out var colours) ? colours : OutfitColours["classic"];
        Swap('R', shirt);
        Swap('U', overalls);
        Swap('u', overallsDark);

        bool newHat = hat != Cosmetics.DefaultHat && _sheet.Contains("hat_" + hat);
        var hatColours = new HashSet<uint>();
        foreach (char letter in "hHe")
            if (_sheet.Palette.TryGetValue(letter, out var c)) hatColours.Add(c);
        uint band = _sheet.Palette.GetValueOrDefault('e');

        var pixels = (uint[])sprite.Pixels.Clone();
        int bandRow = -1;
        for (int y = 0; y < sprite.Height && bandRow < 0; y++)
            for (int x = 0; x < sprite.Width; x++)
                if (sprite.Pixels[y * sprite.Width + x] == band) { bandRow = y; break; }

        for (int i = 0; i < pixels.Length; i++)
        {
            uint original = sprite.Pixels[i];
            if (newHat && hatColours.Contains(original)) pixels[i] = 0;          // take off the straw hat
            else if (swaps.TryGetValue(original, out var swapped)) pixels[i] = swapped;
        }

        if (newHat)
        {
            var hatSprite = _sheet["hat_" + hat];
            int offset = bandRow < 0 ? 0 : bandRow - 4;
            for (int y = 0; y < hatSprite.Height; y++)
            for (int x = 0; x < hatSprite.Width && x < sprite.Width; x++)
            {
                uint colour = hatSprite.Pixels[y * hatSprite.Width + x];
                int row = y + offset;
                if (colour >> 24 == 0 || row < 0 || row >= sprite.Height) continue;
                pixels[row * sprite.Width + x] = colour;
            }
        }

        image = ToBitmap(sprite, pixels);
        _images[key] = image;
        return image;
    }

    /// <summary>The four blue shades every tool picture's blade is drawn with (the Masterwork look).</summary>
    private static readonly uint[] BladeBlues = { 0xFF1D6F6A, 0xFF36B3A8, 0xFF7FE6DA, 0xFFE6FFFB };

    /// <summary>The blade's shades for each tier, dark to light: none (faded), Basic iron, Reinforced gold, Masterwork blue.</summary>
    private static readonly uint[][] BladeColours =
    {
        new uint[] { 0xFF4A4A4A, 0xFF6E6E6E, 0xFF8E8E8E, 0xFFB0B0B0 },
        new uint[] { 0xFF4A4F57, 0xFF8A929C, 0xFFC9CED6, 0xFFF4F6F8 },
        new uint[] { 0xFF8A5A0A, 0xFFD99A1C, 0xFFFFD84A, 0xFFFFF6C8 },
        BladeBlues,
    };

    /// <summary>
    /// A crop's tool picture (from Assets/Tools) with its blade in the tier's colour: iron, gold or
    /// blue. Tier 0 (not crafted yet) is shown faded and grey.
    /// </summary>
    public BitmapSource ToolIcon(CropDef crop, int tier)
    {
        tier = Math.Clamp(tier, 0, Tools.MaxTier);
        string key = $"tool:{crop.Id}#{tier}";
        if (_images.TryGetValue(key, out var image)) return image;

        var pixels = LoadPicture("Tools", Tools.Texture(crop), out int width, out int height);

        var swaps = new Dictionary<uint, uint>();
        for (int i = 0; i < BladeBlues.Length; i++) swaps[BladeBlues[i]] = BladeColours[tier][i];
        for (int i = 0; i < pixels.Length; i++)
        {
            if (swaps.TryGetValue(pixels[i], out var swapped)) pixels[i] = swapped;
            else if (tier == 0 && pixels[i] >> 24 != 0) pixels[i] = Grey(pixels[i]);
            if (tier == 0 && pixels[i] >> 24 != 0) pixels[i] = (pixels[i] & 0x00FFFFFF) | 0x99000000; // faded
        }

        image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        image.Freeze();
        _images[key] = image;
        return image;
    }

    private static uint Grey(uint argb)
    {
        uint r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
        uint y = (r * 30 + g * 59 + b * 11) / 100;
        return (argb & 0xFF000000) | (y << 16) | (y << 8) | y;
    }

    /// <summary>An armour piece's picture (from Assets/Armour); tier 0 (not crafted yet) is faded and grey.</summary>
    public BitmapSource ArmourIcon(ArmourSlot slot, int tier) =>
        Picture("Armour", Armour.Texture(slot, tier), faded: tier <= 0);

    /// <summary>A talisman's picture (from Assets/Talismans); tier 0 (not crafted yet) is faded and grey.</summary>
    public BitmapSource TalismanIcon(TalismanFamily family, int tier) =>
        Picture("Talismans", Talismans.Texture(family, tier), faded: tier <= 0);

    /// <summary>A 16x16 picture from the app's Assets folder, optionally faded to grey.</summary>
    private BitmapSource Picture(string folder, string name, bool faded)
    {
        string key = $"{folder}/{name}#{(faded ? "faded" : "")}";
        if (_images.TryGetValue(key, out var image)) return image;

        var pixels = LoadPicture(folder, name, out int width, out int height);
        if (faded)
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i] >> 24 != 0) pixels[i] = (Grey(pixels[i]) & 0x00FFFFFF) | 0x99000000;

        image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        image.Freeze();
        _images[key] = image;
        return image;
    }

    private static uint[] LoadPicture(string folder, string name, out int width, out int height)
    {
        var source = new BitmapImage(new Uri($"pack://application:,,,/Assets/{folder}/{name}.png"));
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        width = converted.PixelWidth;
        height = converted.PixelHeight;
        var pixels = new uint[width * height];
        converted.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }

    /// <summary>The Compactor: grey when you don't have one, iron for the Compactor, purple for the Dense Compactor.</summary>
    public BitmapSource CompactorIcon(int tier)
    {
        var (light, dark) = tier switch
        {
            1 => (0xFFB0B0B0u, 0xFF6A6A6Au),
            2 => (0xFFA97FDCu, 0xFF6E4597u),
            _ => (0xFF8A8A8Au, 0xFF4A4A4Au),
        };
        return Recolored("icon_compactor", $"t{tier}", new Dictionary<char, uint> { ['I'] = light, ['i'] = dark });
    }

    /// <summary>A rare find's picture, or its dark outline if you haven't found one yet.</summary>
    public BitmapSource RareFindIcon(RareFindDef find, bool found)
    {
        if (found) return this[find.Sprite];
        string key = find.Sprite + "#unknown";
        if (_images.TryGetValue(key, out var image)) return image;
        var sprite = _sheet[find.Sprite];
        var pixels = (uint[])sprite.Pixels.Clone();
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i] >> 24 != 0) pixels[i] = 0xAA3A4A3D;
        image = ToBitmap(sprite, pixels);
        _images[key] = image;
        return image;
    }

    /// <summary>A visitor in their own shirt and hair colours.</summary>
    public BitmapSource Visitor(VisitorDef visitor)
    {
        static uint Hex(string hex) => 0xFF000000 | Convert.ToUInt32(hex, 16);
        return Recolored("visitor", visitor.Id, new Dictionary<char, uint>
        {
            ['T'] = Hex(visitor.Shirt),
            ['j'] = Hex(visitor.ShirtDark),
            ['Q'] = Hex(visitor.Hair),
        });
    }

    /// <summary>
    /// Colours for the little bits that fly out when a crop breaks: one brush per coloured pixel
    /// of the grown crop, so picking one at random matches the crop's look.
    /// </summary>
    public IReadOnlyList<Brush> ParticleBrushes(CropDef crop)
    {
        if (_particles.TryGetValue(crop.Id, out var brushes)) return brushes;

        var byColour = new Dictionary<uint, Brush>();
        var list = new List<Brush>();
        foreach (uint argb in _sheet[crop.RipeSprite].Pixels)
        {
            if (argb >> 24 == 0) continue;
            if (!byColour.TryGetValue(argb, out var brush))
            {
                brush = new SolidColorBrush(ToColor(argb));
                brush.Freeze();
                byColour[argb] = brush;
            }
            list.Add(brush);
        }
        _particles[crop.Id] = list;
        return list;
    }

    /// <summary>A copy of a sprite with some palette colours swapped (0 = transparent).</summary>
    private BitmapSource Recolored(string name, string variant, IReadOnlyDictionary<char, uint> map, bool faded = false)
    {
        string key = name + "#" + variant + (faded ? "#faded" : "");
        if (_images.TryGetValue(key, out var image)) return image;

        var swaps = new Dictionary<uint, uint>();
        foreach (var (letter, colour) in map)
            if (_sheet.Palette.TryGetValue(letter, out var original)) swaps[original] = colour;

        var sprite = _sheet[name];
        var pixels = (uint[])sprite.Pixels.Clone();
        for (int i = 0; i < pixels.Length; i++)
        {
            if (swaps.TryGetValue(pixels[i], out var swapped)) pixels[i] = swapped;
            if (faded && pixels[i] >> 24 != 0) pixels[i] = (Grey(pixels[i]) & 0x00FFFFFF) | 0x99000000;
        }

        image = ToBitmap(sprite, pixels);
        _images[key] = image;
        return image;
    }

    private static BitmapSource ToBitmap(Sprite sprite, uint[] argb)
    {
        // Sprite pixels are 0xAARRGGBB, which is exactly Bgra32's byte order in memory.
        var pixels = new int[argb.Length];
        Buffer.BlockCopy(argb, 0, pixels, 0, pixels.Length * sizeof(int));
        var image = BitmapSource.Create(sprite.Width, sprite.Height, 96, 96, PixelFormats.Bgra32, null,
            pixels, sprite.Width * sizeof(int));
        image.Freeze();
        return image;
    }

    private static Color ToColor(uint argb) =>
        Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
}
