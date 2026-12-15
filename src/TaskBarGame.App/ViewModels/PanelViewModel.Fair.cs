using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TaskBarGame.Core;

namespace TaskBarGame.App.ViewModels;

/// <summary>The Harvest Fair card on the Farming tab: the contest, medals, ribbons and the ribbon stall.</summary>
public sealed partial class PanelViewModel
{
    private string _fairTitle = "";
    private string _fairText = "";
    private string _fairMarksText = "";
    private string _fairScoreText = "";
    private string _ribbonsText = "";
    private string _fairMessage = "";
    private double _fairProgress;
    private bool _isContestRunning;
    private bool _canPlantContestCrop;
    private ImageSource? _contestCropIcon;
    private Brush _fairMedalBrush = Brushes.Transparent;

    public string FairTitle { get => _fairTitle; private set => Set(ref _fairTitle, value); }
    public string FairText { get => _fairText; private set => Set(ref _fairText, value); }
    public string FairMarksText { get => _fairMarksText; private set => Set(ref _fairMarksText, value); }
    public string FairScoreText { get => _fairScoreText; private set => Set(ref _fairScoreText, value); }
    public string RibbonsText { get => _ribbonsText; private set => Set(ref _ribbonsText, value); }
    public string FairMessage { get => _fairMessage; private set => Set(ref _fairMessage, value); }

    /// <summary>0..1 of the way to the Gold mark.</summary>
    public double FairProgress { get => _fairProgress; private set => Set(ref _fairProgress, value); }
    public bool IsContestRunning { get => _isContestRunning; private set => Set(ref _isContestRunning, value); }
    public bool CanPlantContestCrop { get => _canPlantContestCrop; private set => Set(ref _canPlantContestCrop, value); }
    public ImageSource? ContestCropIcon { get => _contestCropIcon; private set => Set(ref _contestCropIcon, value); }
    public Brush FairMedalBrush { get => _fairMedalBrush; private set => Set(ref _fairMedalBrush, value); }

    public ICommand PlantContestCropCommand { get; private set; } = null!;
    public IReadOnlyList<RibbonStallRow> RibbonStallRows { get; private set; } = Array.Empty<RibbonStallRow>();

    private void InitFair()
    {
        PlantContestCropCommand = new RelayCommand(() =>
        {
            if (Engine.ContestCrop is { } crop && Engine.PlantField(crop.Id))
            {
                FairMessage = $"Planted {crop.Name} for the contest.";
                _host.Save();
            }
            Refresh();
        });
        RibbonStallRows = HarvestFair.Stall.Select(i => new RibbonStallRow(_host, i, message =>
        {
            FairMessage = message;
            _host.Save();
            Refresh();
        })).ToList();
    }

    private void RefreshFair()
    {
        var fair = Engine.State.Fair;
        var crop = Engine.ContestCrop;
        IsContestRunning = crop is not null;
        RibbonsText = $"{Format.Number(Engine.Ribbons)} Fair Ribbon{(Engine.Ribbons == 1 ? "" : "s")} · "
                      + $"Gold {fair.Medals.GetValueOrDefault(Medal.Gold)}, Silver {fair.Medals.GetValueOrDefault(Medal.Silver)}, "
                      + $"Bronze {fair.Medals.GetValueOrDefault(Medal.Bronze)} from {Format.Number(fair.Contests)} contests";
        foreach (var row in RibbonStallRows) row.Update();

        if (!Engine.IsFairOpen)
        {
            FairTitle = "Harvest Fair";
            FairText = $"Opens at Garden Level {HarvestFair.GardenLevel}: a 20-minute contest for one crop every hour, with medals and Fair Ribbons.";
            ContestCropIcon = null;
            CanPlantContestCrop = false;
            FairMarksText = FairScoreText = "";
            FairProgress = 0;
            return;
        }

        if (crop is null)
        {
            FairTitle = "Harvest Fair";
            FairText = $"The next contest starts in {Format.Duration(Engine.FairSecondsLeft)} (the fair waits while the game is closed). "
                       + "Each one is for a single crop: harvest as much of it as you can in 20 minutes for a Bronze, Silver or Gold medal.";
            ContestCropIcon = null;
            CanPlantContestCrop = false;
            FairMarksText = FairScoreText = "";
            FairProgress = 0;
            FairMedalBrush = Brushes.Transparent;
            return;
        }

        var medal = Engine.ContestMedalNow;
        FairTitle = $"Harvest Fair: {crop.Name} contest";
        FairText = $"{Format.Duration(Engine.FairSecondsLeft)} left. Every {crop.Name} harvested counts (breaking them yourself adds Fortune). "
                   + "The marks were set from how fast you could farm it when the contest started.";
        ContestCropIcon = _host.Sprites.CropIcon(crop);
        CanPlantContestCrop = Engine.FieldCrop != crop && Engine.IsCropUnlocked(crop);
        FairScoreText = $"{Format.Number(Engine.ContestScore)} {crop.Name}" + (medal == Medal.None ? "" : $" · {medal.ToString().ToUpperInvariant()}");
        FairMarksText = string.Join("   ", new[] { Medal.Bronze, Medal.Silver, Medal.Gold }.Select(m =>
            $"{(Engine.ContestScore >= Engine.MedalMark(m) ? "✓ " : "")}{m} {Format.Number(Engine.MedalMark(m))} (+{HarvestFair.Ribbons(m)})"));
        FairProgress = Engine.MedalMark(Medal.Gold) > 0 ? Math.Min(1, (double)Engine.ContestScore / Engine.MedalMark(Medal.Gold)) : 0;
        FairMedalBrush = Format.Brush(HarvestFair.ColorHex(medal == Medal.None ? Medal.Bronze : medal));
    }
}

/// <summary>One thing at the ribbon stall: what it does, its cost, and a button to buy it.</summary>
public sealed class RibbonStallRow : ObservableObject
{
    private readonly GameHost _host;
    private string _levelText = "";
    private string _buttonText = "";
    private string _status = "";
    private bool _canBuy;

    public RibbonStallRow(GameHost host, RibbonStallItem item, Action<string> done)
    {
        _host = host;
        Item = item;
        BuyCommand = new RelayCommand(() =>
        {
            done(host.Engine.BuyFromStall(item, out string reason)
                ? item == HarvestFair.TokenSwap ? $"Got {HarvestFair.TokensPerSwap} Garden Tokens." : $"{item.Name} is now level {host.Engine.StallLevel(item)}."
                : reason);
        });
    }

    public RibbonStallItem Item { get; }
    public string Name => Item.Name;
    public string Description => Item.Description;
    public ICommand BuyCommand { get; }
    public string LevelText { get => _levelText; private set => Set(ref _levelText, value); }
    public string ButtonText { get => _buttonText; private set => Set(ref _buttonText, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool CanBuy { get => _canBuy; private set => Set(ref _canBuy, value); }

    public void Update()
    {
        var engine = _host.Engine;
        int level = engine.StallLevel(Item);
        LevelText = Item.MaxLevel > 0 ? $"Level {level} of {Item.MaxLevel}" : "";
        bool maxed = Item.MaxLevel > 0 && level >= Item.MaxLevel;
        int cost = Item.Cost(level + 1);
        ButtonText = maxed ? "Maxed" : $"{cost} ribbon{(cost == 1 ? "" : "s")}";
        CanBuy = engine.CanBuyFromStall(Item, out string reason);
        Status = CanBuy || maxed ? "" : reason;
    }
}
