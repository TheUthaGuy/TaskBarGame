using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TaskBarGame.Core;

namespace TaskBarGame.App.ViewModels;

/// <summary>The whetstone on the Upgrades tab: reforging the tools you own.</summary>
public sealed partial class PanelViewModel
{
    private string _reforgeMessage = "";
    private IReadOnlyList<ReforgeRow> _allReforgeRows = Array.Empty<ReforgeRow>();

    /// <summary>Only the tools you've crafted.</summary>
    public ObservableCollection<ReforgeRow> ReforgeRows { get; } = new();

    public string ReforgeMessage { get => _reforgeMessage; private set => Set(ref _reforgeMessage, value); }

    public string ReforgeOddsText { get; } = "Each reforge lands on: " + string.Join(", ",
        Reforging.Edges.Select(e => $"{e.Name} {Reforging.Chance(e):0}% ({e.Bonus.Describe()})"))
        + ". Reinforced tools get 1.5x that and Masterwork tools 2x. A reforge costs 5,000 coins on a Basic tool, 50,000 on a Reinforced one and 500,000 on a Masterwork one.";

    private void InitReforge()
    {
        _allReforgeRows = Crops.All.Select(c => new ReforgeRow(_host, c, message =>
        {
            ReforgeMessage = message;
            _host.Save();
            Refresh();
        })).ToList();
    }

    private void RefreshReforge()
    {
        var owned = _allReforgeRows.Where(r => Engine.GetTool(r.Crop).Tier > 0).ToList();
        if (!owned.SequenceEqual(ReforgeRows))
        {
            ReforgeRows.Clear();
            foreach (var row in owned) ReforgeRows.Add(row);
        }
        foreach (var row in ReforgeRows) row.Update();
    }
}

/// <summary>One tool at the whetstone: its edge, what it gives, and a button to reforge it.</summary>
public sealed class ReforgeRow : ObservableObject
{
    private static readonly Brush NoEdgeBrush = Format.Brush("#A3B19F");

    private readonly GameHost _host;
    private ImageSource? _icon;
    private string _name = "";
    private string _edgeText = "";
    private Brush _edgeBrush = NoEdgeBrush;
    private string _buttonText = "";
    private string _status = "";
    private bool _canReforge;

    public ReforgeRow(GameHost host, CropDef crop, Action<string> done)
    {
        _host = host;
        Crop = crop;
        ReforgeCommand = new RelayCommand(() =>
        {
            var result = host.Engine.Reforge(crop, out string reason);
            done(result is null ? reason
                : result.Before == result.Edge ? $"{Tools.ToolName(crop)}: {result.Edge.Name} again."
                : $"{Tools.ToolName(crop)} is now {result.Edge.Name} ({Rarities.Name(result.Edge.Rarity).ToLowerInvariant()}): {Reforging.Bonus(result.Edge, host.Engine.GetTool(crop).Tier).Describe()}.");
        });
    }

    public CropDef Crop { get; }
    public ICommand ReforgeCommand { get; }
    public ImageSource? Icon { get => _icon; private set => Set(ref _icon, value); }
    public string Name { get => _name; private set => Set(ref _name, value); }
    public string EdgeText { get => _edgeText; private set => Set(ref _edgeText, value); }
    public Brush EdgeBrush { get => _edgeBrush; private set => Set(ref _edgeBrush, value); }
    public string ButtonText { get => _buttonText; private set => Set(ref _buttonText, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool CanReforge { get => _canReforge; private set => Set(ref _canReforge, value); }

    public void Update()
    {
        var engine = _host.Engine;
        int tier = engine.GetTool(Crop).Tier;
        Icon = _host.Sprites.ToolIcon(Crop, tier);
        var edge = engine.ToolEdgeOf(Crop);
        Name = edge is null ? Tools.Name(Crop, tier) : $"{edge.Name} {Tools.Name(Crop, tier)}";
        EdgeText = edge is null ? "No edge yet" : $"{Rarities.Name(edge.Rarity)}: {engine.EdgeBonus(Crop).Describe()}";
        var brush = edge is null ? NoEdgeBrush : Format.Brush(Rarities.ColorHex(edge.Rarity));
        if (EdgeBrush.ToString() != brush.ToString()) EdgeBrush = brush;
        ButtonText = $"Reforge · {Format.Number(Reforging.Cost(tier))}";
        CanReforge = engine.CanReforge(Crop, out string reason);
        Status = CanReforge ? "" : reason;
    }
}
