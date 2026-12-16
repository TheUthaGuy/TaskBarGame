using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using TaskBarGame.App.Interop;
using TaskBarGame.Core;

namespace TaskBarGame.App;

/// <summary>
/// The field strip above the taskbar: one long row of crops, the farmer sweeping it with their hoe,
/// a small coins/levels display, floating "+12 Wheat" numbers and level-up popups.
/// </summary>
public partial class StripWindow : Window
{
    /// <summary>See-through space above the strip where popups float up.</summary>
    private const double PopupSpace = 140;

    /// <summary>The window is at least this wide so popups have room even with a short row.</summary>
    private const double MinWindowWidth = 360;

    /// <summary>Gap between the strip and the left/right edge of the screen.</summary>
    private const double ScreenMargin = 8;

    /// <summary>The farmer's crops are added up and shown as one "+N" this often.</summary>
    private const double FloaterInterval = 0.9;

    private static readonly Brush StripBrush = Format.Brush("#E61B231C");
    private static readonly Brush GrassBrush = Format.Brush("#5C8A45");
    private static readonly Brush HoverBrush = Format.Brush("#30FFFFFF");
    private static readonly Brush TextBrush = Format.Brush("#EEF3EA");
    private static readonly Brush GoldBrush = Format.Brush("#F5C542");
    private static readonly Brush XpBrush = Format.Brush("#5FD4E8");
    private static readonly Brush GardenBrush = Format.Brush("#7BC950");
    private static readonly Brush CraftBrush = Format.Brush("#C9A0FF");
    private static readonly Brush DangerBrush = Format.Brush("#E5675A");
    private static readonly Brush ToastBrush = Format.Brush("#F21B231C");
    private static readonly Effect TextShadow = CreateTextShadow();
    private static readonly IReadOnlyList<Brush> TeleportBrushes = new[]
    {
        Format.Brush("#A97FDC"), Format.Brush("#6E4597"), Format.Brush("#59C7EE"), Format.Brush("#D2F6FF"),
    };

    private readonly GameHost _host;
    private readonly List<TileView> _tiles = new();
    private readonly List<Floater> _floaters = new();
    private readonly List<Particle> _particles = new();
    private readonly Random _rng = new();
    private readonly Queue<Toast> _toastQueue = new();
    private readonly DispatcherTimer _collapseTimer;
    private readonly ScaleTransform _farmerFlip = new(1, 1);
    private readonly TranslateTransform _lockBob = new();

    // Layout, in WPF units (1/96 inch). Recalculated by BuildLayout().
    private double _unit;        // size of one sprite pixel
    private double _tile;        // size of one 16x16 sprite = one crop in the row
    private double _pad;         // padding inside the strip
    private double _fontSize;
    private double _stripLeft;   // where the strip starts inside the window
    private double _stripWidth;
    private double _stripHeight;
    private double _tileTop;     // y of the crops and the farmer
    private double _homeX;       // where the farmer stands while the strip is tucked away

    private Canvas _stripLayer = new();
    private Canvas _homeLayer = new();
    private Canvas _fxLayer = new();
    private Image _farmer = new();
    private Image _tool = new();                       // the crop's tool, in the farmer's hand
    private readonly RotateTransform _toolSwing = new();
    private Rectangle _farmerHit = new();
    private Grid? _lockSlot;
    private Grid? _visitorSpot;                         // where waiting visitors stand
    private Image _visitorImage = new();
    private Image _visitorBubble = new();
    private TextBlock _visitorCount = new();
    private bool _builtVisitors;
    private TextBlock? _lockTip;
    private TextBlock _coinsText = new();
    private TextBlock _levelsText = new();

    private IntPtr _hwnd;
    private int _builtLength = -1;
    private bool _expanded = true;
    private bool _menuOpen;
    private bool _hiddenForFullscreen;
    private bool _lockReady;
    private bool _layoutRequested;
    private bool _teleportArrivalShown;
    private double _layoutDpi;
    private double _time;
    private double _slowTimer;
    private double _verySlowTimer;
    private Toast? _toast;
    private PanelWindow? _panel;

    // Upgrades you could craft the last time we looked (to pop up when a new one becomes ready).
    private HashSet<string>? _readyUpgrades;

    // Click and drag along the row to farm every crop you pass over.
    private bool _dragFarming;
    private int _dragLastTile = -1;

    // Hidden with the keyboard shortcut (or the menu) until it's pressed again.
    private bool _hiddenByUser;

    // The farmer's hat and outfit (checked a few times a second, not every frame).
    private string _hatId = Cosmetics.DefaultHat;
    private string _outfitId = Cosmetics.DefaultOutfit;

    private const int PanelHotkeyId = 1, StripHotkeyId = 2;

    // The farmer's breaks since the last "+N" floater.
    private CropDef? _pendingCrop;
    private long _pendingDrops;
    private long _pendingCoins;
    private double _sinceFloater;

    public StripWindow(GameHost host)
    {
        _host = host;
        InitializeComponent();

        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (ShouldStayExpanded()) return;
            SetExpanded(false);
        };

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.MakeOverlayWindow(_hwnd);
            HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
            RegisterHotkeys();
        };
        Closed += (_, _) => UnregisterHotkeys();
        _host.HotkeysChanged += RegisterHotkeys;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        Closed += (_, _) => Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        Loaded += (_, _) =>
        {
            _expanded = Settings.StripMode == StripMode.Always;
            CheckReadyUpgrades(quietly: true);
            RequestLayout();
        };
        DpiChanged += (_, e) =>
        {
            // Only rebuild when the scaling really changed: this event can fire repeatedly without a change.
            if (Math.Abs(e.NewDpi.DpiScaleX - _layoutDpi) > 0.001) RequestLayout();
        };
        MouseEnter += (_, _) => OnMouseEntered();
        MouseLeave += (_, _) =>
        {
            _dragFarming = false;
            OnMouseLeft();
        };
        MouseMove += OnDragFarmingMove;
        MouseLeftButtonUp += (_, _) => _dragFarming = false;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += (_, _) => SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;

        _host.Frame += OnFrame;
        _host.CaughtUp += report =>
        {
            if (!report.IsEmpty || report.VisitorsArrived > 0) ShowOfflineReport(report);
        };
        _host.SettingsChanged += () =>
        {
            RegisterHotkeys();
            RequestLayout();
            if (Settings.StripMode == StripMode.Always) SetExpanded(true);
            else if (!ShouldStayExpanded()) SetExpanded(false);
        };
        Engine.Broke += OnBroke;
        Engine.LeveledUp += OnLeveledUp;
        Engine.CollectionTierReached += OnCollectionTier;
        Engine.Crafted += OnCrafted;
        Engine.OrderFilled += OnOrderFilled;
        _host.Updater.Found += OnUpdateFound;
        _host.Updater.InstalledInBackground += OnUpdateInstalled;
        _host.Updater.InstallFailed += message => QueueToast("UPDATE DIDN'T INSTALL", message, DangerBrush, 8);
        _host.Farmer.Teleported += () => SpawnTeleportSparkles(Engine.FieldLength);
        Engine.Changed += () =>
        {
            if (Engine.FieldLength != _builtLength || Engine.VisitorsUnlocked != _builtVisitors
                || Engine.Location != _builtLocation) RequestLayout();
        };
        Engine.Travelled += RequestLayout;
        _host.Angler.Caught += OnCaught;
        _host.Angler.CreatureSurfaced += OnCreatureSurfaced;
        Engine.FishCollectionTierReached += OnFishCollectionTier;
        Engine.VisitorArrived += OnVisitorArrived;
        Engine.RareFound += OnRareFound;
        Engine.WeatherChanged += OnWeatherChanged;
        Engine.PetFound += OnPetFound;
        Engine.PetLeveledUp += OnPetLeveledUp;
        Engine.PestAppeared += OnPestAppeared;
        Engine.PestSquashed += OnPestSquashed;
        Engine.ContestStarted += OnContestStarted;
        Engine.HotspotStarted += OnHotspotStarted;
        Engine.ContestMedalReached += OnContestMedalReached;
        Engine.ContestEnded += OnContestEnded;
    }

    /// <summary>The panel, if it's open.</summary>
    public PanelWindow? Panel => _panel;

    private GameEngine Engine => _host.Engine;
    private GameSettings Settings => _host.Settings;
    private bool HoverMode => Settings.StripMode == StripMode.OnHover;

    // ================================================================== layout

    /// <summary>
    /// Rebuilds the strip as soon as WPF is free. Never rebuild straight from an event: events like
    /// Loaded can fire in the middle of WPF's own layout pass, and changing the strip's children then
    /// crashes ("the collection changed").
    /// </summary>
    private void RequestLayout()
    {
        if (_layoutRequested) return;
        _layoutRequested = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            _layoutRequested = false;
            BuildLayout();
        });
    }

    /// <summary>Creates every element of the strip. Called when the field length, size, position or DPI change.</summary>
    private void BuildLayout()
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        _layoutDpi = dpi;
        double baseScale = Settings.Size switch
        {
            StripSize.Small => 1,
            StripSize.Large => 3,
            _ => 2,
        };
        // Round to whole screen pixels so the pixel art stays crisp at any Windows scaling.
        _unit = Math.Max(1, Math.Round(baseScale * dpi)) / dpi;
        _tile = 16 * _unit;
        _pad = Math.Max(3, 3 * _unit);
        _fontSize = baseScale switch { 1 => 10, 2 => 12, _ => 14 };

        int length = Engine.FieldLength;
        var lake = Engine.CurrentLake;
        bool canGrow = lake is null && FieldProgression.Next(length) is not null;
        double rowWidth = (length + 2) * _tile; // the row plus a teleport pad at each end (or the lake)
        double lockWidth = canGrow ? _tile + _pad : 0;
        bool visitors = Engine.VisitorsUnlocked;
        double visitorWidth = visitors ? _tile + _pad : 0;
        double travelWidth = _tile + _pad;
        double hudWidth = _fontSize * 11.9; // the coins, and the weather and levels under them

        _stripWidth = _pad + rowWidth + lockWidth + visitorWidth + travelWidth + 2 * _pad + hudWidth + _pad;
        _stripHeight = Math.Max(20 * _unit, _fontSize * 2.9 + 8);
        _tileTop = PopupSpace + _stripHeight - _tile - 2 * _unit;

        double windowWidth = Math.Max(_stripWidth, MinWindowWidth);
        Width = windowWidth;
        Height = PopupSpace + _stripHeight;
        Root.Width = Width;
        Root.Height = Height;

        _stripLeft = Settings.Anchor switch
        {
            StripAnchor.Right => windowWidth - _stripWidth,
            StripAnchor.Center => Math.Round((windowWidth - _stripWidth) / 2),
            _ => 0,
        };
        double homePadWidth = _tile + 2 * _pad;
        double homePadLeft = Settings.Anchor switch
        {
            StripAnchor.Right => _stripLeft + _stripWidth - homePadWidth,
            StripAnchor.Center => _stripLeft + Math.Round((_stripWidth - homePadWidth) / 2),
            _ => _stripLeft,
        };
        _homeX = homePadLeft + _pad;

        Root.Children.Clear();
        _tiles.Clear();
        _floaters.Clear();
        _particles.Clear();

        _stripLayer = new Canvas();
        _homeLayer = new Canvas();
        _fxLayer = new Canvas { IsHitTestVisible = true };
        Root.Children.Add(_stripLayer);
        Root.Children.Add(_homeLayer);
        BuildWeatherLayer();

        BuildStrip(length, lake, canGrow, rowWidth + lockWidth + visitorWidth + travelWidth, hudWidth);
        if (visitors) BuildVisitorSpot(TileLeft(length + 1) + _pad + lockWidth);
        else _visitorSpot = null;
        _builtVisitors = visitors;
        BuildTravelButton(TileLeft(length + 1) + _pad + lockWidth + visitorWidth);
        _builtLocation = Engine.Location;
        BuildHomePad(homePadLeft, homePadWidth);
        BuildPet();
        BuildFarmer();
        Root.Children.Add(_fxLayer);

        _builtLength = length;
        ApplyExpanded();
        Reposition();
        UpdateTiles();
        UpdateSlow();
        if (_toast is not null) ShowToastElement(_toast);
    }

    private void BuildStrip(int length, LakeDef? lake, bool canGrow, double rowWidth, double hudWidth)
    {
        var panel = new Border
        {
            Width = _stripWidth,
            Height = _stripHeight,
            Background = StripBrush,
            BorderBrush = GrassBrush,
            BorderThickness = new Thickness(0, _unit, 0, 0),
            CornerRadius = new CornerRadius(3 * _unit, 3 * _unit, 0, 0),
        };
        panel.MouseRightButtonUp += (_, e) => { OpenMainMenu(panel); e.Handled = true; };
        Place(_stripLayer, panel, _stripLeft, PopupSpace);

        if (lake is not null)
        {
            BuildLake(lake, length);
        }
        else
        {
            _lakeArea = null;
            for (int i = 0; i < length; i++)
                _tiles.Add(BuildTile(i));

            // Teleport pads: the farmer steps on the end pad and comes out of the start pad.
            foreach (int slot in new[] { -1, length })
            {
                var pad = SpriteImage(_host.Sprites["pad"], _tile);
                pad.ToolTip = slot < 0 ? "Teleport pad: the farmer arrives here" : "Teleport pad: back to the start of the row";
                Place(_stripLayer, pad, TileLeft(slot), _tileTop);
            }
        }

        if (canGrow)
        {
            BuildLockSlot(TileLeft(length + 1) + _pad);
        }
        else
        {
            _lockSlot = null;
            _lockTip = null;
        }

        // Coins and levels, to the right of the row. Clicking it opens the panel.
        _coinsText = new TextBlock
        {
            Foreground = GoldBrush,
            FontWeight = FontWeights.Bold,
            FontSize = _fontSize + 1,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(Math.Max(3, _unit * 1.5), 0, 0, 0),
        };
        _levelsText = new TextBlock
        {
            Foreground = TextBrush,
            FontSize = _fontSize - 1,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1, 0, 0),
        };
        var coinRow = new StackPanel { Orientation = Orientation.Horizontal };
        coinRow.Children.Add(CropMenu.PixelImage(_host.Sprites["coin"], Math.Round(_fontSize * 1.1)));
        coinRow.Children.Add(_coinsText);

        var hud = new StackPanel
        {
            Width = hudWidth,
            Height = _stripHeight - _unit,
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = "Open the panel (right-click for options)",
        };
        hud.Children.Add(new Border { Height = Math.Max(0, (_stripHeight - _fontSize * 2.9) / 2 - _unit) });
        hud.Children.Add(coinRow);
        var levelsRow = new StackPanel { Orientation = Orientation.Horizontal };
        levelsRow.Children.Add(BuildFairBadge());
        levelsRow.Children.Add(BuildWeatherIcon());
        levelsRow.Children.Add(_levelsText);
        hud.Children.Add(levelsRow);
        hud.MouseLeftButtonUp += (_, e) => { TogglePanel(); e.Handled = true; };
        hud.MouseRightButtonUp += (_, e) => { OpenMainMenu(hud); e.Handled = true; };
        Place(_stripLayer, hud, _stripLeft + _pad + rowWidth + 2 * _pad, PopupSpace + _unit);
    }

    private TileView BuildTile(int index)
    {
        double x = TileLeft(index);
        var hover = new Border { Background = HoverBrush, Visibility = Visibility.Hidden };
        var crop = SpriteImage(null, _tile);
        var pest = SpriteImage(null, _tile);
        pest.RenderTransform = _pestWiggle;
        var tip = new TextBlock();
        var cell = new Grid
        {
            Width = _tile,
            Height = _tile,
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = new ToolTip { Content = tip },
        };
        ToolTipService.SetInitialShowDelay(cell, 500);
        cell.Children.Add(hover);
        cell.Children.Add(SpriteImage(_host.Sprites["soil"], _tile));
        cell.Children.Add(crop);
        cell.Children.Add(pest);
        cell.MouseEnter += (_, _) => hover.Visibility = Visibility.Visible;
        cell.MouseLeave += (_, _) => hover.Visibility = Visibility.Hidden;
        cell.MouseLeftButtonDown += (_, e) =>
        {
            _dragFarming = true;
            _dragLastTile = index;
            OnTileClicked(index);
            e.Handled = true;
        };
        cell.MouseRightButtonUp += (_, e) => { OpenPlantMenu(cell); e.Handled = true; };
        Place(_stripLayer, cell, x, _tileTop);
        return new TileView(index, crop, pest, tip);
    }

    private void BuildLockSlot(double x)
    {
        _lockTip = new TextBlock();
        var lockIcon = SpriteImage(_host.Sprites["lock"], _tile);
        lockIcon.RenderTransform = _lockBob;
        _lockSlot = new Grid
        {
            Width = _tile,
            Height = _tile,
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Opacity = 0.85,
            ToolTip = new ToolTip { Content = _lockTip },
        };
        ToolTipService.SetInitialShowDelay(_lockSlot, 200);
        _lockSlot.Children.Add(SpriteImage(_host.Sprites["soil_locked"], _tile));
        _lockSlot.Children.Add(lockIcon);
        _lockSlot.MouseLeftButtonUp += (_, e) => { OnLockClicked(x); e.Handled = true; };
        _lockSlot.MouseRightButtonUp += (_, e) => { OpenMainMenu(_lockSlot); e.Handled = true; };
        Place(_stripLayer, _lockSlot, x, _tileTop);
    }

    /// <summary>The spot after the field where a waiting visitor stands, with a "!" above them.</summary>
    private void BuildVisitorSpot(double x)
    {
        _visitorImage = SpriteImage(null, _tile);
        _visitorBubble = SpriteImage(_host.Sprites["bubble"], _tile);
        _visitorBubble.IsHitTestVisible = false;
        _visitorBubble.RenderTransform = _lockBob;
        _visitorCount = new TextBlock
        {
            Foreground = TextBrush,
            FontWeight = FontWeights.Bold,
            FontSize = Math.Max(9, _fontSize - 2),
            Effect = TextShadow,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
        };
        _visitorSpot = new Grid
        {
            Width = _tile,
            Height = _tile,
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = new ToolTip { Content = new TextBlock() },
        };
        ToolTipService.SetInitialShowDelay(_visitorSpot, 200);
        _visitorSpot.Children.Add(_visitorImage);
        _visitorSpot.Children.Add(_visitorCount);
        _visitorSpot.MouseLeftButtonUp += (_, e) => { OpenPanelOn("VisitorsTab"); e.Handled = true; };
        _visitorSpot.MouseRightButtonUp += (_, e) => { OpenMainMenu(_visitorSpot); e.Handled = true; };
        Place(_stripLayer, _visitorSpot, x, _tileTop);
        Place(_stripLayer, _visitorBubble, x + 2 * _unit, _tileTop - 9 * _unit);
    }

    /// <summary>Shows the first waiting visitor (and how many are waiting), or an empty spot.</summary>
    private void UpdateVisitorSpot()
    {
        if (_visitorSpot is null) return;
        var visitors = Engine.Visitors;
        var tip = (TextBlock)((ToolTip)_visitorSpot.ToolTip).Content;
        if (visitors.Count == 0)
        {
            _visitorImage.Source = null;
            _visitorBubble.Visibility = Visibility.Hidden;
            _visitorCount.Text = "";
            tip.Text = $"Visitors wait here. The next one comes in about {Format.Duration(Engine.State.Garden.NextVisitorSeconds)}.";
            return;
        }
        var first = visitors[0];
        var source = _host.Sprites.Visitor(first.Visitor);
        if (!ReferenceEquals(_visitorImage.Source, source)) _visitorImage.Source = source;
        _visitorBubble.Visibility = Visibility.Visible;
        _visitorCount.Text = visitors.Count > 1 ? visitors.Count.ToString() : "";
        tip.Text = visitors.Count == 1
            ? $"{first.Visitor.Name} wants {DescribeWants(first)}. Click to see visitors."
            : $"{visitors.Count} visitors are waiting. Click to see what they want.";
    }

    private static string DescribeWants(VisitorRequest request) =>
        string.Join(" and ", request.Wants.Select(w => $"{Format.Number(w.Count)} {w.Item.Name}"));

    private static readonly IReadOnlyList<Brush> RareBrushes = new[]
    {
        Format.Brush("#FFF0A0"), Format.Brush("#F5C542"), Format.Brush("#FFFFFF"), Format.Brush("#E8B923"),
    };

    /// <summary>A rare find: gold sparkles and "RARE!" over the crop, and a pop-up.</summary>
    private void OnRareFound(RareDrop drop)
    {
        if (_expanded && !_hiddenForFullscreen && drop.TileIndex >= 0 && drop.TileIndex < _tiles.Count && _unit > 0)
        {
            double left = TileLeft(drop.TileIndex), pixel = Math.Max(2, _unit);
            for (int i = 0; i < 18; i++)
            {
                var shape = new Rectangle { Width = pixel, Height = pixel, Fill = RareBrushes[_rng.Next(RareBrushes.Count)], IsHitTestVisible = false };
                var particle = new Particle(shape)
                {
                    X = left + _tile * (0.1 + 0.8 * _rng.NextDouble()),
                    Y = _tileTop + _tile * (0.2 + 0.6 * _rng.NextDouble()),
                    Vx = (_rng.NextDouble() * 2 - 1) * 10 * pixel,
                    Vy = -(12 + _rng.NextDouble() * 16) * pixel,
                    Gravity = -4 * pixel,
                    Life = 0.8 + _rng.NextDouble() * 0.6,
                };
                Place(_fxLayer, shape, particle.X, particle.Y);
                _particles.Add(particle);
            }
            AddTextFloater("RARE!", left + _tile / 2, _tileTop - 4 * _unit, GoldBrush, life: 2.2);
        }

        string body = drop.First
            ? $"New in your album: {drop.Find.Bonus.Describe()}, for good! (Collections tab)"
            : $"Another one! It sells for {Format.Coins((long)Engine.RareFindPrice(drop.Find))} (Collections tab).";
        QueueToast($"RARE DROP: {drop.Find.Name.ToUpperInvariant()}!", body, GoldBrush, 8, PopupKind.RareDrop,
            ("See the album", () => OpenPanelOn("CollectionsTab")));
    }

    private void OnVisitorArrived(VisitorRequest request)
    {
        UpdateVisitorSpot();
        QueueToast($"VISITOR: {request.Visitor.Name.ToUpperInvariant()}",
            $"Wants {DescribeWants(request)} for {Format.Coins(request.Coins)} and {request.Tokens} tokens.",
            GardenBrush, 8, PopupKind.Visitor, ("See visitors", () => OpenPanelOn("VisitorsTab")));
    }

    /// <summary>Opens the panel (if it isn't open) on one tab.</summary>
    public void OpenPanelOn(string tabName)
    {
        if (_panel is null) TogglePanel();
        _panel?.ShowTab(tabName);
        _panel?.Activate();
    }

    /// <summary>The small patch the farmer stands on while the strip is tucked away (hover mode).</summary>
    private void BuildHomePad(double left, double width)
    {
        var pad = new Border
        {
            Width = width,
            Height = _stripHeight,
            Background = StripBrush,
            BorderBrush = GrassBrush,
            BorderThickness = new Thickness(0, _unit, 0, 0),
            CornerRadius = new CornerRadius(3 * _unit, 3 * _unit, 0, 0),
            Cursor = Cursors.Hand,
            ToolTip = "Hover to see your field, click to open the panel",
        };
        pad.MouseLeftButtonUp += (_, e) => { TogglePanel(); e.Handled = true; };
        pad.MouseRightButtonUp += (_, e) => { OpenMainMenu(pad); e.Handled = true; };
        Place(_homeLayer, pad, left, PopupSpace);
        var soil = SpriteImage(_host.Sprites["soil"], _tile);
        soil.IsHitTestVisible = false;
        Place(_homeLayer, soil, _homeX, _tileTop);
    }

    private void BuildFarmer()
    {
        // The tool goes behind the farmer, so their hand is drawn over the handle (gripping it).
        _tool = SpriteImage(null, _tile);
        _tool.IsHitTestVisible = false;
        _tool.RenderTransform = _toolSwing;
        _tool.Visibility = Visibility.Hidden;
        Root.Children.Add(_tool);

        _farmer = SpriteImage(_host.Sprites["farmer_idle"], _tile);
        _farmer.IsHitTestVisible = false;
        _farmer.RenderTransformOrigin = new Point(0.5, 0.5);
        _farmer.RenderTransform = _farmerFlip;
        Root.Children.Add(_farmer);
        Canvas.SetTop(_farmer, _tileTop);

        // Only the farmer's head is clickable, so you can still click the crop they're standing on.
        _farmerHit = new Rectangle
        {
            Width = 10 * _unit,
            Height = 8 * _unit,
            Fill = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = "Click me to open the panel!",
        };
        _farmerHit.MouseLeftButtonUp += (_, e) => { TogglePanel(); e.Handled = true; };
        _farmerHit.MouseRightButtonUp += (_, e) => { OpenMainMenu(_farmerHit); e.Handled = true; };
        Root.Children.Add(_farmerHit);
        Canvas.SetTop(_farmerHit, _tileTop + 2 * _unit);
    }

    /// <summary>Left edge of a crop in the row (-1 is the start pad, FieldLength the end pad).</summary>
    private double TileLeft(int index) => _stripLeft + _pad + (index + 1) * _tile;

    private Image SpriteImage(ImageSource? source, double size)
    {
        var image = new Image { Source = source, Width = size, Height = size, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    private static void Place(Canvas canvas, UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        canvas.Children.Add(element);
    }

    /// <summary>Sits the window just above the taskbar of the chosen monitor (the main one by default).</summary>
    private void Reposition()
    {
        if (_hwnd != IntPtr.Zero && ChosenMonitor() is { } monitor && NativeMethods.WindowRect(_hwnd) is { } rect)
        {
            // In real pixels, so it works when monitors use different Windows scaling.
            var work = monitor.WorkArea;
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int margin = (int)Math.Round(ScreenMargin * scale);
            int x = Settings.Anchor switch
            {
                StripAnchor.Right => work.X + work.Width - margin - rect.Width,
                StripAnchor.Center => work.X + (work.Width - rect.Width) / 2,
                _ => work.X + margin,
            };
            x = Math.Max(work.X, Math.Min(x, work.X + work.Width - rect.Width));
            int y = work.Y + work.Height - rect.Height;
            if (rect.X != x || rect.Y != y) NativeMethods.MoveWindow(_hwnd, x, y);
            return;
        }

        var area = SystemParameters.WorkArea;
        double left = Settings.Anchor switch
        {
            StripAnchor.Right => area.Right - ScreenMargin - Width,
            StripAnchor.Center => area.Left + (area.Width - Width) / 2,
            _ => area.Left + ScreenMargin,
        };
        left = Math.Max(area.Left, Math.Min(left, area.Right - Width));
        double top = area.Bottom - Height;
        if (Math.Abs(Left - left) > 0.5) Left = left;
        if (Math.Abs(Top - top) > 0.5) Top = top;
    }

    /// <summary>The monitor picked in Settings, or the main one (also if the picked one is unplugged).</summary>
    private static MonitorInfo? ChosenMonitorFor(string? deviceName)
    {
        var monitors = NativeMethods.Monitors();
        return monitors.FirstOrDefault(m => m.DeviceName == deviceName)
               ?? monitors.FirstOrDefault(m => m.IsPrimary)
               ?? monitors.FirstOrDefault();
    }

    private MonitorInfo? ChosenMonitor() => ChosenMonitorFor(Settings.Monitor);

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Reposition);

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea))
            Dispatcher.BeginInvoke(Reposition);
    }

    // ================================================================== show / hide on hover

    private void OnMouseEntered()
    {
        _collapseTimer.Stop();
        if (HoverMode && !_expanded) SetExpanded(true);
    }

    private void OnMouseLeft()
    {
        if (HoverMode && !ShouldStayExpanded()) _collapseTimer.Start();
    }

    private bool ShouldStayExpanded() =>
        !HoverMode || IsMouseOver || _menuOpen || _panel is not null;

    private void SetExpanded(bool expanded)
    {
        if (_expanded == expanded) return;
        _expanded = expanded;
        ApplyExpanded();
    }

    private void ApplyExpanded()
    {
        _stripLayer.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;
        _homeLayer.Visibility = _expanded ? Visibility.Collapsed : Visibility.Visible;
        UpdateFarmer();
    }

    // ================================================================== every frame

    private void OnFrame(double dt)
    {
        if (_unit <= 0) return; // not laid out yet
        _time += dt;
        UpdateTiles();
        UpdatePests();
        UpdateFarmer();
        UpdatePet(dt);
        UpdateWeather(dt);
        if (_expanded && Engine.IsFishing && _lakeArea is not null) UpdateLake(dt);
        _lockBob.Y = _lockReady ? -Math.Round(Math.Abs(Math.Sin(_time * 3)) * 2) * _unit : 0;
        UpdateFloaters(dt);
        UpdateParticles(dt);
        UpdateToast(dt);

        _sinceFloater += dt;
        if (_sinceFloater >= FloaterInterval) FlushFarmerFloater();

        _slowTimer += dt;
        if (_slowTimer >= 0.25)
        {
            _slowTimer = 0;
            UpdateSlow();
        }

        _verySlowTimer += dt;
        if (_verySlowTimer >= 1.5)
        {
            _verySlowTimer = 0;
            UpdateWindowState();
        }
    }

    private void UpdateTiles()
    {
        if (!_expanded) return;
        var crop = Engine.FieldCrop;
        foreach (var view in _tiles)
        {
            if (view.Index >= Engine.FieldLength) continue;
            var source = Engine.GrowthStage(view.Index) switch
            {
                0 => _host.Sprites["stage0"],
                1 => _host.Sprites["stage1"],
                2 => _host.Sprites["stage2"],
                _ => _host.Sprites.CropIcon(crop),
            };
            if (!ReferenceEquals(view.Crop.Source, source)) view.Crop.Source = source;
        }
    }

    private void UpdateFarmer()
    {
        var farmer = _host.Farmer;
        bool blink = _time % 4.0 < 0.15;
        string frame;
        double x;
        int facing;

        if (_expanded && Engine.IsFishing && _lakeArea is not null)
        {
            UpdateAnglerFarmer();
            return;
        }
        Canvas.SetTop(_farmer, _tileTop);
        Canvas.SetTop(_farmerHit, _tileTop + 2 * _unit);

        if (!_expanded)
        {
            frame = blink ? "farmer_blink" : "farmer_idle";
            x = _homeX;
            facing = 1;
        }
        else
        {
            bool step = (int)(farmer.ActionTime / 0.14) % 2 == 0;
            frame = farmer.IsTeleporting ? "farmer_idle"
                : farmer.IsSwinging ? "farmer_swing"
                : farmer.Action != FarmerAction.Walking ? (blink ? "farmer_blink" : "farmer_idle")
                : farmer.IsFarming ? (step ? "farmer_farm1" : "farmer_farm2")
                : (step ? "farmer_walk1" : "farmer_walk2");
            x = Math.Round((TileLeft(0) + farmer.Position * _tile) / _unit) * _unit;
            facing = farmer.Facing;
        }

        // The farmer wears the hat and outfit picked in the Wardrobe. While farming, they hold the
        // tool for the planted crop (drawn separately below, so it can swing).
        bool holdsHoe = frame is "farmer_swing" or "farmer_farm1" or "farmer_farm2";
        var source = _host.Sprites.Farmer(frame, holdsHoe ? 0 : -1, _hatId, _outfitId);
        if (!ReferenceEquals(_farmer.Source, source)) _farmer.Source = source;
        _farmerFlip.ScaleX = facing;
        Canvas.SetLeft(_farmer, x);
        Canvas.SetLeft(_farmerHit, x + 3 * _unit);

        // Teleporting: fade out on the end pad, then fade in on the start pad.
        double opacity = 1;
        if (_expanded && farmer.IsTeleporting)
        {
            double t = farmer.TeleportProgress;
            opacity = t < 0.5 ? 1 - t * 2 : t * 2 - 1;
            if (t >= 0.5 && !_teleportArrivalShown)
            {
                _teleportArrivalShown = true;
                SpawnTeleportSparkles(-1);
            }
        }
        else
        {
            _teleportArrivalShown = false;
        }
        _farmer.Opacity = opacity;
        UpdateTool(frame, x, facing, opacity);
    }

    /// <summary>Where the farmer's hand is in each farming frame (sprite pixels).</summary>
    private static (int X, int Y) HandIn(string frame) => frame switch
    {
        "farmer_swing" => (13, 10),
        "farmer_farm2" => (12, 12),
        _ => (12, 11),
    };

    /// <summary>
    /// The tool in the farmer's hand: held up and forward while they walk the row, and swung down
    /// onto each crop they break (a quick chop, then back up).
    /// </summary>
    private void UpdateTool(string frame, double farmerX, int facing, double opacity)
    {
        int tier = Engine.ActiveTool.Tier;
        bool farming = frame is "farmer_swing" or "farmer_farm1" or "farmer_farm2";
        if (!_expanded || !farming || tier <= 0 || facing <= 0)
        {
            _tool.Visibility = Visibility.Hidden;
            return;
        }

        // Every tool picture has its handle in the bottom-left corner; the hand holds it here.
        const double gripX = 4.5, gripY = 11.5;
        var (handX, handY) = HandIn(frame);
        var source = _host.Sprites.ToolIcon(Engine.FieldCrop, tier);
        if (!ReferenceEquals(_tool.Source, source)) _tool.Source = source;
        Canvas.SetLeft(_tool, farmerX + (handX + 0.5 - gripX) * _unit);
        Canvas.SetTop(_tool, _tileTop + (handY + 0.5 - gripY) * _unit);

        _toolSwing.CenterX = gripX * _unit;
        _toolSwing.CenterY = gripY * _unit;
        var farmer = _host.Farmer;
        double t = farmer.IsSwinging ? Math.Clamp(farmer.SinceSwing / FarmerAgent.SwingDuration, 0, 1) : 1;
        const double down = 95; // degrees: the blade comes down in front of the farmer
        _toolSwing.Angle = t < 0.35 ? down * t / 0.35 : down * (1 - (t - 0.35) / 0.65);

        _tool.Opacity = opacity;
        _tool.Visibility = Visibility.Visible;
    }

    /// <summary>Things that don't need updating 30 times a second.</summary>
    private void UpdateSlow()
    {
        _hatId = Cosmetics.WornHat(Engine).Id;
        _outfitId = Cosmetics.WornOutfit(Engine).Id;
        _coinsText.Text = Format.Number(Engine.State.Coins);
        UpdateVisitorSpot();
        UpdateWeatherHud();
        UpdateFairHud();
        // While a new version is waiting, say so under the coins (the panel's Settings tab has the button).
        var updater = _host.Updater;
        if (updater.State is UpdateState.Available or UpdateState.Installed && updater.Release is { } release)
        {
            _levelsText.Text = updater.State == UpdateState.Installed ? "Update installed: restart" : $"Version {release.Version} is out!";
            _levelsText.Foreground = GardenBrush;
        }
        else
        {
            _levelsText.Text = Engine.IsFishing
                ? $"Fishing {Engine.FishingLevel} · Garden {Engine.GardenLevel}"
                : $"Farming {Engine.FarmingLevel} · Garden {Engine.GardenLevel}";
            _levelsText.Foreground = TextBrush;
        }
        UpdateTravelButton();
        if (_lakeArea?.ToolTip is ToolTip { Content: TextBlock lakeTip } && Engine.CurrentLake is { } lake)
            lakeTip.Text = $"{lake.Name}: the farmer is fishing (about {Format.Number((long)Engine.CatchesPerHour)} catches an hour)\n"
                           + $"Fishing Speed {Engine.FishingSpeed} · Treasure Chance {Engine.TreasureChance:0.##}%"
                           + (Engine.ActiveBait is { } bait ? $" · {bait.Name}: {Format.Number(Engine.GetItem(bait))} left" : "")
                           + "\nClick to open the Fishing tab";

        foreach (var view in _tiles)
            if (view.Index < Engine.FieldLength) view.Tip.Text = DescribeTile(view.Index);

        if (_lockSlot is not null && _lockTip is not null)
        {
            bool canGrow = Engine.CanExpandField(out var next, out string reason);
            _lockTip.Text = next is null
                ? "Your field is as long as it gets"
                : $"Expand the field to {next.Length} crops: {Format.Number(next.Coins)} coins, Garden Level {next.GardenLevel}\n"
                  + (canGrow ? "Click to expand!" : reason);
            _lockSlot.Opacity = canGrow ? 1 : 0.7;
            _lockReady = canGrow;
        }
    }

    /// <summary>Keeps the strip on top, in place, and out of the way of fullscreen apps.</summary>
    private void UpdateWindowState()
    {
        if (_hwnd == IntPtr.Zero) return;

        bool hide = _hiddenByUser || (Settings.HideInFullscreen && NativeMethods.IsFullscreenAppInFront(_hwnd));
        if (hide != _hiddenForFullscreen)
        {
            _hiddenForFullscreen = hide;
            if (hide) Hide();
            else Show();
        }
        _host.UpdateFrameRate(stripHidden: _hiddenForFullscreen);
        CheckReadyUpgrades();
        CheckNewCosmetics();
        if (_hiddenForFullscreen) return;

        Reposition();
        NativeMethods.KeepOnTop(_hwnd);
    }

    private string DescribeTile(int index)
    {
        var crop = Engine.FieldCrop;
        string tool = Tools.Name(crop, Engine.ActiveTool.Tier);
        if (Engine.PestAt(index) is { } pest) return DescribePest(pest);
        if (Engine.IsGrown(index))
            return $"{crop.Name}: grown!\nClick to break it yourself (+{GameEngine.HandBreakFortuneBonus} Harvest Fortune), "
                   + "or hold the button and drag along the row\n"
                   + $"Right-click to plant something else · Farmer's tool: {tool}";

        double left = crop.RegrowSeconds - Engine.Tiles[index];
        return $"{crop.Name}: grows back in {Format.Duration(left)}\nClick to tend it · Right-click to plant something else";
    }

    // ================================================================== clicks & menus

    private void OnTileClicked(int index)
    {
        if (index >= Engine.FieldLength) return;
        if (Engine.SquashPest(index, byHand: true) is not null) return; // OnPestSquashed shows the loot
        if (Engine.Break(index, handBreak: true) is not null) return; // OnBroke shows the numbers

        if (Engine.Tend(index))
        {
            var sparkle = SpriteImage(_host.Sprites["sparkle"], 5 * Math.Max(1, _unit));
            AddFloater(sparkle, TileLeft(index) + _tile / 2, _tileTop, life: 0.6, rise: 6 * _unit + 6);
        }
    }

    /// <summary>
    /// While the left button is held down on the row, farms every crop the mouse passes over
    /// (even ones it skips over when moved quickly).
    /// </summary>
    private void OnDragFarmingMove(object sender, MouseEventArgs e)
    {
        if (!_dragFarming) return;
        if (e.LeftButton != MouseButtonState.Pressed || !_expanded || Engine.IsFishing)
        {
            _dragFarming = false;
            return;
        }

        var point = e.GetPosition(Root);
        if (point.Y < _tileTop - _tile || point.Y > Height) return; // well above the row: ignore
        int tile = (int)Math.Floor((point.X - TileLeft(0)) / _tile);
        if (tile < 0 || tile >= Engine.FieldLength)
        {
            _dragLastTile = Math.Clamp(tile, -1, Engine.FieldLength);
            return;
        }
        if (tile == _dragLastTile) return;

        int step = tile > _dragLastTile ? 1 : -1;
        int from = _dragLastTile < 0 || _dragLastTile >= Engine.FieldLength ? Math.Clamp(_dragLastTile + step, 0, Engine.FieldLength - 1) : _dragLastTile + step;
        for (int i = from; step > 0 ? i <= tile : i >= tile; i += step)
            OnTileClicked(i);
        _dragLastTile = tile;
    }

    private void OnLockClicked(double x)
    {
        if (Engine.TryExpandField(out string reason))
        {
            QueueToast("FIELD EXPANDED", $"Your row is now {Engine.FieldLength} crops long.", GardenBrush, 4);
            _host.Save();
        }
        else
        {
            AddTextFloater(reason, x + _tile / 2, _tileTop, DangerBrush, life: 1.6);
        }
    }

    private void OpenPlantMenu(FrameworkElement target)
    {
        var menu = CropMenu.Create(_host, "Plant the field with...", Engine.FieldCrop.Id,
            crop => Engine.PlantField(crop.Id));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem("Open the panel", TogglePanel));
        ShowMenu(menu, target);
    }

    private void OpenMainMenu(FrameworkElement target)
    {
        var menu = new ContextMenu();
        var open = MakeItem(_panel is null ? "Open the panel" : "Close the panel", TogglePanel);
        open.FontWeight = FontWeights.Bold;
        menu.Items.Add(open);

        var travel = new MenuItem { Header = "Go to" };
        foreach (var place in TravelItems()) travel.Items.Add(place);
        menu.Items.Add(travel);

        var plant = new MenuItem { Header = "Plant the field with" };
        foreach (var crop in Crops.All)
        {
            bool unlocked = Engine.IsCropUnlocked(crop);
            var item = MakeItem(unlocked ? crop.Name : $"{crop.Name}  (Garden Level {crop.UnlockGardenLevel})",
                () => Engine.PlantField(crop.Id));
            item.Icon = CropMenu.PixelImage(_host.Sprites.CropIcon(crop), 16);
            item.IsEnabled = unlocked;
            item.FontWeight = crop == Engine.FieldCrop ? FontWeights.Bold : FontWeights.Normal;
            plant.Items.Add(item);
        }
        menu.Items.Add(plant);

        long value = Engine.CropsValue();
        var sell = MakeItem($"Sell all crops (+{Format.Number(value)} coins)", () => Engine.SellAllCrops());
        sell.IsEnabled = value > 0;
        menu.Items.Add(sell);
        menu.Items.Add(new Separator());

        menu.Items.Add(CheckItem("Always show the field", Settings.StripMode == StripMode.Always,
            () => Settings.StripMode = StripMode.Always));
        menu.Items.Add(CheckItem("Only show it when I hover", Settings.StripMode == StripMode.OnHover,
            () => Settings.StripMode = StripMode.OnHover));

        var size = new MenuItem { Header = "Size" };
        foreach (var option in Enum.GetValues<StripSize>())
            size.Items.Add(CheckItem(option.ToString(), Settings.Size == option, () => Settings.Size = option));
        menu.Items.Add(size);

        var position = new MenuItem { Header = "Position" };
        foreach (var option in Enum.GetValues<StripAnchor>())
            position.Items.Add(CheckItem(option.ToString(), Settings.Anchor == option, () => Settings.Anchor = option));
        menu.Items.Add(position);

        menu.Items.Add(CheckItem("Farmer farms by themselves", Settings.FarmerAutoHarvest,
            () => Settings.FarmerAutoHarvest = !Settings.FarmerAutoHarvest));
        if (Hotkey.Parse(Settings.StripHotkey) is { } stripKey && _host.StripHotkeyError.Length == 0)
            menu.Items.Add(MakeItem($"Hide the strip (press {stripKey} to bring it back)", ToggleHiddenByUser));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem("Quit TaskBarGame", () => ((App)Application.Current).Quit()));
        ShowMenu(menu, target);
    }

    private static MenuItem MakeItem(string header, Action onClick)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => onClick();
        return item;
    }

    private MenuItem CheckItem(string header, bool isChecked, Action apply)
    {
        var item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isChecked };
        item.Click += (_, _) =>
        {
            apply();
            // Wait for the menu to close before rebuilding the strip underneath it.
            Dispatcher.BeginInvoke(_host.ApplySettings);
        };
        return item;
    }

    private void ShowMenu(ContextMenu menu, FrameworkElement target)
    {
        menu.PlacementTarget = target;
        menu.Placement = PlacementMode.Top;
        menu.Opened += (_, _) => _menuOpen = true;
        menu.Closed += (_, _) =>
        {
            _menuOpen = false;
            if (HoverMode && !ShouldStayExpanded()) _collapseTimer.Start();
        };
        menu.IsOpen = true;
    }

    // ================================================================== the panel

    public void TogglePanel()
    {
        if (_panel is not null)
        {
            _panel.Close();
            return;
        }

        _panel = new PanelWindow(_host);
        _panel.Closed += (_, _) =>
        {
            _panel = null;
            if (HoverMode && !ShouldStayExpanded()) _collapseTimer.Start();
        };

        if (SavedPanelPosition(_panel) is { } saved)
        {
            // Where you last dragged it (as long as that's still on a screen).
            _panel.Left = saved.X;
            _panel.Top = saved.Y;
        }
        else
        {
            var area = SystemParameters.WorkArea;
            double stripScreenLeft = Left + _stripLeft;
            double left = Settings.Anchor switch
            {
                StripAnchor.Right => stripScreenLeft + _stripWidth - _panel.Width,
                StripAnchor.Center => stripScreenLeft + (_stripWidth - _panel.Width) / 2,
                _ => stripScreenLeft,
            };
            _panel.Left = Math.Max(area.Left, Math.Min(left, area.Right - _panel.Width));
            _panel.Top = Math.Max(area.Top, Top + PopupSpace - _panel.Height - 8);
        }
        bool placeNearStrip = SavedPanelPosition(_panel) is null;
        _panel.Show();
        if (placeNearStrip)
        {
            PlacePanelNearStrip(_panel);
            // Moving onto a monitor with different scaling resizes the panel: place it again.
            _panel.DpiChanged += (sender, _) => Dispatcher.BeginInvoke(() =>
            {
                if (sender is PanelWindow panel && panel.IsVisible) PlacePanelNearStrip(panel);
            });
        }
        _panel.Activate();
    }

    /// <summary>Puts the panel just above the strip, on the strip's monitor (in real pixels).</summary>
    private void PlacePanelNearStrip(PanelWindow panel)
    {
        var panelHwnd = new WindowInteropHelper(panel).Handle;
        if (_hwnd == IntPtr.Zero || panelHwnd == IntPtr.Zero) return;
        if (NativeMethods.WindowRect(_hwnd) is not { } strip || NativeMethods.WindowRect(panelHwnd) is not { } rect) return;
        if (NativeMethods.MonitorOf(_hwnd) is not { } monitor) return;

        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int stripLeft = strip.X + (int)Math.Round(_stripLeft * scale);
        int stripWidth = (int)Math.Round(_stripWidth * scale);
        int x = Settings.Anchor switch
        {
            StripAnchor.Right => stripLeft + stripWidth - rect.Width,
            StripAnchor.Center => stripLeft + (stripWidth - rect.Width) / 2,
            _ => stripLeft,
        };
        int y = strip.Y + (int)Math.Round((PopupSpace - 8) * scale) - rect.Height;
        var work = monitor.WorkArea;
        x = Math.Max(work.X, Math.Min(x, work.X + work.Width - rect.Width));
        y = Math.Max(work.Y, Math.Min(y, work.Y + work.Height - rect.Height));
        NativeMethods.MoveWindow(panelHwnd, x, y);
    }

    // ================================================================== keyboard shortcuts

    /// <summary>(Re)registers Ctrl+Alt+F and Ctrl+Alt+H (or whatever was picked in Settings).</summary>
    private void RegisterHotkeys()
    {
        if (_hwnd == IntPtr.Zero) return;
        UnregisterHotkeys();
        if (_host.HotkeysPaused) return; // Settings is waiting for you to press a new one

        _host.PanelHotkeyError = Register(PanelHotkeyId, Settings.PanelHotkey);
        _host.StripHotkeyError = Register(StripHotkeyId, Settings.StripHotkey);

        string Register(int id, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            if (Hotkey.Parse(text) is not { } hotkey) return $"\"{text}\" isn't a shortcut the game understands.";
            return NativeMethods.RegisterHotKey(_hwnd, id, hotkey.NativeModifiers, hotkey.NativeKey)
                ? ""
                : $"{hotkey} is already used by another app. Pick a different one.";
        }
    }

    private void UnregisterHotkeys()
    {
        if (_hwnd == IntPtr.Zero) return;
        NativeMethods.UnregisterHotKey(_hwnd, PanelHotkeyId);
        NativeMethods.UnregisterHotKey(_hwnd, StripHotkeyId);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != NativeMethods.WM_HOTKEY) return IntPtr.Zero;
        switch (wParam.ToInt32())
        {
            case PanelHotkeyId:
                TogglePanel();
                handled = true;
                break;
            case StripHotkeyId:
                ToggleHiddenByUser();
                handled = true;
                break;
        }
        return IntPtr.Zero;
    }

    /// <summary>Hides the strip (and the farmer) until the shortcut is pressed again.</summary>
    public void ToggleHiddenByUser()
    {
        _hiddenByUser = !_hiddenByUser;
        UpdateWindowState();
    }

    /// <summary>The panel's saved spot, if its title bar would still be on screen there.</summary>
    private Point? SavedPanelPosition(Window panel)
    {
        if (Settings.PanelLeft is not { } left || Settings.PanelTop is not { } top) return null;
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var titleBar = new Rect(left + 40, top + 5, Math.Max(1, panel.Width - 80), 40);
        return screen.Contains(titleBar) ? new Point(left, top) : null;
    }

    // ================================================================== breaking crops: numbers & bits

    private void OnBroke(BreakResult result)
    {
        if (!_expanded || _hiddenForFullscreen || result.TileIndex < 0 || result.TileIndex >= _tiles.Count) return;

        SpawnBreakParticles(result.TileIndex, result.Crop);
        if (!Settings.ShowFloatingText) return;

        if (result.HandBreak)
        {
            double centerX = TileLeft(result.TileIndex) + _tile / 2;
            AddTextFloater($"+{result.Drops} {result.Crop.Name}", centerX, _tileTop - _unit, CropBrush(result.Crop));
            AddTextFloater($"+{Format.Number(result.FarmingXp, 1)} Farming XP", centerX, _tileTop + _fontSize, XpBrush, delay: 0.15);
            return;
        }

        // The farmer breaks several crops a second: add them up and show one number now and then.
        if (_pendingCrop is not null && _pendingCrop != result.Crop) FlushFarmerFloater();
        _pendingCrop = result.Crop;
        _pendingDrops += result.Drops;
        _pendingCoins += result.CoinsFromAutoSell;
    }

    private void FlushFarmerFloater()
    {
        _sinceFloater = 0;
        if (_pendingCrop is null || _pendingDrops == 0) return;

        double centerX = TileLeft(0) + _host.Farmer.Position * _tile + _tile / 2;
        AddTextFloater($"+{Format.Number(_pendingDrops)} {_pendingCrop.Name}", centerX, _tileTop - _unit, CropBrush(_pendingCrop));
        if (_pendingCoins > 0)
            AddTextFloater($"+{Format.Number(_pendingCoins)} coins", centerX, _tileTop + _fontSize, GoldBrush, delay: 0.2);

        _pendingCrop = null;
        _pendingDrops = 0;
        _pendingCoins = 0;
    }

    private void AddTextFloater(string text, double centerX, double y, Brush brush, double life = 1.3, double delay = 0)
    {
        if (_unit <= 0) return;
        var label = new TextBlock
        {
            Text = text,
            Foreground = brush,
            FontWeight = FontWeights.Bold,
            FontSize = _fontSize,
            Effect = TextShadow,
            IsHitTestVisible = false,
        };
        AddFloater(label, centerX, y, life, rise: 7 * _unit + _fontSize, delay);
    }

    private void AddFloater(FrameworkElement element, double centerX, double y, double life, double rise, double delay = 0)
    {
        if (_unit <= 0) return;
        element.IsHitTestVisible = false;
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double width = element.DesiredSize.Width;
        double x = Math.Clamp(centerX - width / 2, 0, Math.Max(0, Width - width));
        element.Opacity = 0;
        Place(_fxLayer, element, x, y);
        _floaters.Add(new Floater(element, y, rise, life, -delay));
    }

    private void UpdateFloaters(double dt)
    {
        for (int i = _floaters.Count - 1; i >= 0; i--)
        {
            var f = _floaters[i];
            f.Age += dt;
            if (f.Age >= f.Life)
            {
                _fxLayer.Children.Remove(f.Element);
                _floaters.RemoveAt(i);
                continue;
            }
            if (f.Age < 0) continue;

            double t = f.Age / f.Life;
            double eased = 1 - (1 - t) * (1 - t);
            Canvas.SetTop(f.Element, f.StartY - f.Rise * eased);
            f.Element.Opacity = t < 0.65 ? 1 : 1 - (t - 0.65) / 0.35;
        }
    }

    /// <summary>Little bits of crop that pop out and fall when a crop is broken.</summary>
    private void SpawnBreakParticles(int tile, CropDef crop)
    {
        if (_unit <= 0) return;
        var brushes = _host.Sprites.ParticleBrushes(crop);
        if (brushes.Count == 0) return;

        double left = TileLeft(tile);
        double pixel = Math.Max(2, _unit);
        for (int i = 0; i < 6; i++)
        {
            double size = _rng.NextDouble() < 0.4 ? 2 * pixel : pixel;
            var shape = new Rectangle
            {
                Width = size,
                Height = size,
                Fill = brushes[_rng.Next(brushes.Count)],
                IsHitTestVisible = false,
            };
            var particle = new Particle(shape)
            {
                X = left + _tile * (0.2 + 0.6 * _rng.NextDouble()),
                Y = _tileTop + _tile * (0.25 + 0.5 * _rng.NextDouble()),
                Vx = (_rng.NextDouble() * 2 - 1) * 14 * pixel,
                Vy = -(10 + _rng.NextDouble() * 18) * pixel,
                Gravity = 120 * pixel,
                Life = 0.45 + _rng.NextDouble() * 0.3,
            };
            Place(_fxLayer, shape, particle.X, particle.Y);
            _particles.Add(particle);
        }
    }

    /// <summary>Purple sparkles that float up from a teleport pad.</summary>
    private void SpawnTeleportSparkles(int slot)
    {
        if (_unit <= 0 || !_expanded || _hiddenForFullscreen) return;
        double left = TileLeft(slot);
        double pixel = Math.Max(2, _unit);
        for (int i = 0; i < 10; i++)
        {
            var shape = new Rectangle
            {
                Width = pixel,
                Height = pixel,
                Fill = TeleportBrushes[_rng.Next(TeleportBrushes.Count)],
                IsHitTestVisible = false,
            };
            var particle = new Particle(shape)
            {
                X = left + _tile * (0.15 + 0.7 * _rng.NextDouble()),
                Y = _tileTop + _tile * (0.3 + 0.6 * _rng.NextDouble()),
                Vx = (_rng.NextDouble() * 2 - 1) * 4 * pixel,
                Vy = -(8 + _rng.NextDouble() * 12) * pixel,
                Gravity = -6 * pixel,
                Life = 0.5 + _rng.NextDouble() * 0.4,
            };
            Place(_fxLayer, shape, particle.X, particle.Y);
            _particles.Add(particle);
        }
    }

    private void UpdateParticles(double dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _fxLayer.Children.Remove(p.Shape);
                _particles.RemoveAt(i);
                continue;
            }
            p.Vy += p.Gravity * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            Canvas.SetLeft(p.Shape, p.X);
            Canvas.SetTop(p.Shape, p.Y);
            double t = p.Age / p.Life;
            p.Shape.Opacity = t < 0.6 ? 1 : 1 - (t - 0.6) / 0.4;
        }
    }

    // ================================================================== popups (toasts)

    private void OnLeveledUp(LevelUp levelUp)
    {
        string title = $"{levelUp.Skill.ToString().ToUpperInvariant()} LEVEL {levelUp.NewLevel}!";
        var brush = levelUp.Skill switch
        {
            SkillKind.Farming => XpBrush,
            SkillKind.Fishing => FishingBrush,
            _ => GardenBrush,
        };
        string body = levelUp.Rewards.Count > 0 ? string.Join(" · ", levelUp.Rewards) : "Keep going!";
        QueueToast(title, body, brush, 4.5, PopupKind.LevelUp);
    }

    private void OnCollectionTier(CollectionTierUp tierUp)
    {
        QueueToast(
            $"{tierUp.Crop.Name.ToUpperInvariant()} COLLECTION {Format.Roman(tierUp.NewTier)}",
            $"+{CollectionTiers.FortunePerTier} {tierUp.Crop.Name} Fortune · +{CollectionTiers.GardenXpPerTier * tierUp.NewTier} Garden XP",
            CropBrush(tierUp.Crop), 4, PopupKind.Collection);
    }

    private void OnCrafted(Recipe recipe)
    {
        QueueToast($"CRAFTED {recipe.ResultName.ToUpperInvariant()}", Describe.Effect(Engine, recipe), CraftBrush, 4, PopupKind.Crafted);
        CheckReadyUpgrades(quietly: true); // what you just crafted isn't "ready" any more
    }

    private void OnOrderFilled(BazaarFill fill)
    {
        if (!fill.Order.IsDone) return; // only tell you once it's all done
        var item = Items.Get(fill.Order.ItemId);
        string body = fill.Order.Kind == BazaarOrderKind.SellOffer
            ? $"Sold {Format.Number(fill.Order.Amount)} {item.Name} for {Format.Coins((long)Math.Floor(fill.Order.Amount * fill.Order.Price))}."
            : $"Bought {Format.Number(fill.Order.Amount)} {item.Name}. They're in your inventory.";
        string title = fill.Order.Kind == BazaarOrderKind.SellOffer ? "BAZAAR: SELL OFFER FILLED" : "BAZAAR: BUY ORDER FILLED";
        QueueToast(title, body, GoldBrush, 5, PopupKind.BazaarOrder);
    }

    public void ShowOfflineReport(OfflineReport report)
    {
        string body = report.Catches > 0
            ? $"Your farmer reeled in {Format.Number(report.Catches)} catches while you were away "
              + $"({Format.Duration(report.Away.TotalSeconds)}): +{Format.Number(report.FishCaught)} items, "
              + $"+{Format.Number((long)report.FishingXp)} Fishing XP"
              + (report.Treasures > 0 ? $", {Format.Number(report.Treasures)} treasure" : "")
              + (report.CreaturesLanded > 0 ? $", {Format.Number(report.CreaturesLanded)} lake creature{(report.CreaturesLanded == 1 ? "" : "s")} landed." : ".")
            : $"Your farmer broke {Format.Number(report.Breaks)} crops while you were away "
              + $"({Format.Duration(report.Away.TotalSeconds)}): +{Format.Number(report.Drops)} items, "
              + $"+{Format.Number((long)report.FarmingXp)} Farming XP.";
        if (report.Caught.Count > 0)
        {
            // The three best catches by what they're worth.
            var best = report.Caught
                .Select(c => (Item: Items.Get(c.Key), Count: c.Value))
                .OrderByDescending(c => c.Count * Engine.MarketPrice(c.Item))
                .Take(3)
                .Select(c => $"{Format.Number(c.Count)} {c.Item.Name}");
            body += $" Best: {string.Join(", ", best)}.";
        }
        if (report.BaitRanOut is { } bait) body += $" The {bait} ran out.";
        if (report.FishingLevelAfter > report.FishingLevelBefore)
            body += $" Fishing {report.FishingLevelBefore} → {report.FishingLevelAfter}!";
        if (report.FarmingLevelAfter > report.FarmingLevelBefore)
            body += $" Farming {report.FarmingLevelBefore} → {report.FarmingLevelAfter}!";
        if (report.GardenLevelAfter > report.GardenLevelBefore)
            body += $" Garden {report.GardenLevelBefore} → {report.GardenLevelAfter}!";
        if (report.VisitorsArrived > 0)
            body += report.VisitorsArrived == 1 ? " A visitor is waiting." : $" {report.VisitorsArrived} visitors are waiting.";
        if (report.CompostMade > 0) body += $" The Composter made {Format.Number(report.CompostMade)} Compost.";
        if (report.RareFinds > 0) body += report.RareFinds == 1 ? " They found something rare!" : $" They found {report.RareFinds} rare things!";
        if (report.PestsSquashed > 0)
            body += report.PestsSquashed == 1 ? " They squashed a pest." : $" They squashed {Format.Number(report.PestsSquashed)} pests.";
        if (report.PetsFound.Count > 0)
            body += $" A pet turned up: {string.Join(", ", report.PetsFound)}! (Pets tab)";
        QueueToast("WELCOME BACK!", body, GoldBrush, 9, PopupKind.WelcomeBack);
    }

    private static App CurrentApp => (App)Application.Current;

    private void OnUpdateFound(ReleaseInfo release)
    {
        QueueToast("NEW VERSION OUT!",
            $"{release.Name} is out (you have {Updater.CurrentVersion}). Update now: your farm is saved and the game restarts.",
            GardenBrush, 30, PopupKind.Update,
            Updater.CanInstall ? ("Update now", () =>
            {
                QueueToast("UPDATING...", $"Downloading version {release.Version}. The game restarts when it's ready.", GardenBrush, 6);
                CurrentApp.UpdateNow();
            }) : ("See what's new", () => OpenWebPage(release.PageUrl)));
    }

    private void OnUpdateInstalled(ReleaseInfo release)
    {
        QueueToast("UPDATE INSTALLED",
            $"Version {release.Version} starts the next time the game opens.",
            GardenBrush, 30, PopupKind.Update, ("Restart now", CurrentApp.RestartIntoNewVersion));
    }

    /// <summary>Right after updating: says which version you're on now.</summary>
    public void ShowUpdated(Version version)
    {
        QueueToast($"UPDATED TO VERSION {version}!", "Your farm is just as you left it. See what's new in Settings → Updates.",
            GardenBrush, 8, PopupKind.Update);
    }

    internal static void OpenWebPage(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    /// <summary>Pops up when a milestone unlocks a hat or outfit.</summary>
    private void CheckNewCosmetics()
    {
        var fresh = Cosmetics.TakeNewlyUnlocked(Engine);
        if (fresh.Count == 0) return;
        string title = fresh.Count > 1 ? $"{fresh.Count} NEW LOOKS UNLOCKED!"
            : fresh[0].Slot == CosmeticSlot.Hat ? "NEW HAT UNLOCKED!" : "NEW OUTFIT UNLOCKED!";
        string body = $"{string.Join(", ", fresh.Select(c => c.Name))}. Try {(fresh.Count > 1 ? "them" : "it")} on in the panel's Wardrobe tab.";
        QueueToast(title, body, CraftBrush, 7, PopupKind.Cosmetic);
    }

    /// <summary>
    /// Pops up when an upgrade becomes craftable. <paramref name="quietly"/> just remembers what's
    /// ready (used when the game starts, so you aren't told about upgrades you already knew of).
    /// </summary>
    private void CheckReadyUpgrades(bool quietly = false)
    {
        // Upgrades you could craft, and the treasure and clothes Rusty Rowan could trade you.
        var ready = Engine.ReadyRecipes().Select(r => (Id: r.Id, Name: r.ResultName, Fishing: r.IsFishing))
            .Concat(Engine.ReadyJunkTrades().Select(t => (Id: "trade:" + t.Id, Name: TradeName(t), Fishing: true)))
            .ToList();
        var ids = ready.Select(r => r.Id).ToHashSet();
        bool first = _readyUpgrades is null;
        var fresh = first ? new List<(string Id, string Name, bool Fishing)>() : ready.Where(r => !_readyUpgrades!.Contains(r.Id)).ToList();
        _readyUpgrades = ids;
        if (quietly || fresh.Count == 0) return;

        bool allFishing = fresh.All(r => r.Fishing);
        string tab = allFishing ? "Fishing" : fresh.Any(r => r.Fishing) ? "Upgrades and Fishing" : "Upgrades";
        string body = fresh.Count == 1
            ? (fresh[0].Id.StartsWith("trade:", StringComparison.Ordinal)
                ? $"{Trades.ShopkeeperName} can trade you {fresh[0].Name} for your junk. Open the panel's Fishing tab."
                : $"You can craft the {fresh[0].Name}. Open the panel's {tab} tab.")
            : $"You can get {fresh.Count} upgrades: {string.Join(", ", fresh.Select(r => r.Name))}.";
        QueueToast("UPGRADE READY!", body, CraftBrush, 5, PopupKind.UpgradeReady,
            ("Show me", () => OpenPanelOn(allFishing ? "FishingTab" : "UpgradesTab")));
    }

    /// <summary>"a Brass Hook", "the Bucket Hat".</summary>
    private static string TradeName(TradeDef trade) =>
        Cosmetics.Find(trade.Cosmetic) is { } cosmetic ? $"the {cosmetic.Name}"
        : trade.ResultCount == 1 ? $"a {trade.Result!.Name}" : $"{trade.ResultCount} {trade.Result!.Name}";

    /// <param name="kind">Which pop-up setting this follows; null for replies to something you just did (always shown).</param>
    /// <param name="action">A button on the pop-up, e.g. ("Update now", ...).</param>
    private void QueueToast(string title, string body, Brush accent, double seconds, PopupKind? kind = null,
        (string Label, Action Run)? action = null)
    {
        if (kind is { } k && !Settings.IsPopupShown(k)) return;
        _toastQueue.Enqueue(new Toast(title, body, accent, seconds) { Action = action });
        if (_toast is null) NextToast();
    }

    private void NextToast()
    {
        if (_toast?.Element is { } old) _fxLayer.Children.Remove(old);
        _toast = _toastQueue.Count > 0 ? _toastQueue.Dequeue() : null;
        if (_toast is not null) ShowToastElement(_toast);
    }

    private void ShowToastElement(Toast toast)
    {
        if (_unit <= 0) return; // shown by BuildLayout once the strip exists
        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = toast.Title,
            Foreground = toast.Accent,
            FontWeight = FontWeights.Bold,
            FontSize = _fontSize + 1,
        });
        text.Children.Add(new TextBlock
        {
            Text = toast.Body,
            Foreground = TextBrush,
            FontSize = _fontSize,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0),
        });
        if (toast.Action is { } action)
        {
            var button = new Button
            {
                Content = action.Label,
                FontSize = _fontSize,
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Style = TryFindResource("AccentButton") as Style,
            };
            button.Click += (_, e) =>
            {
                e.Handled = true;
                NextToast();
                action.Run();
            };
            text.Children.Add(button);
        }
        var border = new Border
        {
            Background = ToastBrush,
            BorderBrush = toast.Accent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6, 10, 7),
            MaxWidth = Math.Min(Width - 8, 340),
            Child = text,
            Cursor = Cursors.Hand,
            ToolTip = toast.Action is null ? "Click to dismiss" : "Click the button, or anywhere else to dismiss",
        };
        border.MouseLeftButtonUp += (_, e) => { NextToast(); e.Handled = true; };
        border.Measure(new Size(border.MaxWidth, double.PositiveInfinity));

        double width = border.DesiredSize.Width;
        double x = Math.Clamp(_stripLeft + (_stripWidth - width) / 2, 0, Math.Max(0, Width - width));
        double y = Math.Max(0, PopupSpace - border.DesiredSize.Height - 4 * _unit - _fontSize - 8);
        Place(_fxLayer, border, x, y);
        toast.Element = border;
        if (toast.Age == 0) border.Opacity = 0;
    }

    private void UpdateToast(double dt)
    {
        if (_toast?.Element is not { } element) return;
        _toast.Age += dt;
        if (_toast.Age >= _toast.Seconds)
        {
            NextToast();
            return;
        }
        double fadeIn = Math.Min(1, _toast.Age / 0.25);
        double fadeOut = Math.Min(1, (_toast.Seconds - _toast.Age) / 0.5);
        element.Opacity = Math.Min(fadeIn, fadeOut);
    }

    // ================================================================== small helpers

    private static Brush CropBrush(CropDef crop) => ViewModels.CropBrushes.Get(crop);

    private static Effect CreateTextShadow()
    {
        var shadow = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 1, BlurRadius = 2, Opacity = 0.9 };
        shadow.Freeze();
        return shadow;
    }

    private sealed record TileView(int Index, Image Crop, Image Pest, TextBlock Tip);

    private sealed class Floater(FrameworkElement element, double startY, double rise, double life, double age)
    {
        public FrameworkElement Element { get; } = element;
        public double StartY { get; } = startY;
        public double Rise { get; } = rise;
        public double Life { get; } = life;
        public double Age { get; set; } = age;
    }

    private sealed class Particle(Rectangle shape)
    {
        public Rectangle Shape { get; } = shape;
        public double X { get; set; }
        public double Y { get; set; }
        public double Vx { get; set; }
        public double Vy { get; set; }
        public double Gravity { get; set; }
        public double Age { get; set; }
        public double Life { get; set; }
    }

    private sealed class Toast(string title, string body, Brush accent, double seconds)
    {
        public string Title { get; } = title;
        public string Body { get; } = body;
        public Brush Accent { get; } = accent;
        public double Seconds { get; } = seconds;
        public double Age { get; set; }
        public FrameworkElement? Element { get; set; }
        public (string Label, Action Run)? Action { get; init; }
    }
}
