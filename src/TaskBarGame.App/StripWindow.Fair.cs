using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TaskBarGame.Core;

namespace TaskBarGame.App;

/// <summary>
/// The Harvest Fair on the strip: the contest crop's picture next to the weather while a contest runs
/// (its border shows the medal you're on), and pop-ups when a contest starts, a medal is reached and it ends.
/// </summary>
public partial class StripWindow
{
    private Border _fairBadge = new();
    private Image _fairBadgeIcon = new();
    private TextBlock _fairTip = new();

    private FrameworkElement BuildFairBadge()
    {
        double size = Math.Round(_fontSize * 1.15);
        _fairTip = new TextBlock();
        _fairBadgeIcon = new Image { Width = size, Height = size, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(_fairBadgeIcon, BitmapScalingMode.NearestNeighbor);
        _fairBadge = new Border
        {
            Child = _fairBadgeIcon,
            BorderThickness = new Thickness(0, 0, 0, Math.Max(2, _unit)),
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = new ToolTip { Content = _fairTip },
            Visibility = Visibility.Collapsed,
        };
        ToolTipService.SetInitialShowDelay(_fairBadge, 200);
        _fairBadge.MouseLeftButtonUp += (_, e) => { OpenPanelOn("FarmingTab"); e.Handled = true; };
        return _fairBadge;
    }

    private void UpdateFairHud()
    {
        var crop = Engine.ContestCrop;
        _fairBadge.Visibility = crop is null ? Visibility.Collapsed : Visibility.Visible;
        if (crop is null) return;
        var source = _host.Sprites.CropIcon(crop);
        if (!ReferenceEquals(_fairBadgeIcon.Source, source)) _fairBadgeIcon.Source = source;
        var medal = Engine.ContestMedalNow;
        var brush = FairBrush(medal);
        if (!ReferenceEquals(_fairBadge.BorderBrush, brush)) _fairBadge.BorderBrush = brush;
        _fairTip.Text = $"Harvest Fair: {crop.Name} contest, {Format.Duration(Engine.FairSecondsLeft)} left\n"
                        + $"{Format.Number(Engine.ContestScore)} {crop.Name} so far"
                        + (medal == Medal.None ? "" : $" ({medal})") + "\n"
                        + $"Bronze {Format.Number(Engine.MedalMark(Medal.Bronze))} · Silver {Format.Number(Engine.MedalMark(Medal.Silver))} · "
                        + $"Gold {Format.Number(Engine.MedalMark(Medal.Gold))}\nClick for the Farming tab";
    }

    private static readonly Brush[] FairBrushes =
    {
        Format.Brush(HarvestFair.ColorHex(Medal.None)), Format.Brush(HarvestFair.ColorHex(Medal.Bronze)),
        Format.Brush(HarvestFair.ColorHex(Medal.Silver)), Format.Brush(HarvestFair.ColorHex(Medal.Gold)),
    };

    private static Brush FairBrush(Medal medal) => FairBrushes[(int)medal];

    private void OnContestStarted(ContestStart start)
    {
        string body = $"For 20 minutes, every {start.Crop.Name} you harvest counts. Bronze {Format.Number(start.Bronze)}, "
                      + $"Silver {Format.Number(start.Silver)}, Gold {Format.Number(start.Gold)}.";
        bool planted = Engine.FieldCrop == start.Crop;
        QueueToast($"HARVEST FAIR: {start.Crop.Name.ToUpperInvariant()} CONTEST", planted ? body + " It's already planted!" : body,
            FairBrush(Medal.Gold), 8, PopupKind.Collection,
            planted || Engine.IsFishing ? ("See the fair", () => OpenPanelOn("FarmingTab"))
                : ($"Plant {start.Crop.Name}", () => { Engine.PlantField(start.Crop.Id); _host.Save(); }));
    }

    private void OnContestMedalReached(ContestMedal medal)
    {
        if (!_expanded || _hiddenForFullscreen || _unit <= 0 || !Settings.ShowFloatingText) return;
        double x = Canvas.GetLeft(_farmer) + 8 * _unit;
        AddTextFloater($"{medal.Medal.ToString().ToUpperInvariant()}!", x, _tileTop - 8 * _unit - _fontSize, FairBrush(medal.Medal), life: 2);
    }

    private void OnContestEnded(ContestMedal result)
    {
        string title = result.Medal == Medal.None ? $"{result.Crop.Name.ToUpperInvariant()} CONTEST OVER"
            : $"{result.Medal.ToString().ToUpperInvariant()} MEDAL!";
        string body = result.Medal == Medal.None
            ? $"{Format.Number(result.Score)} {result.Crop.Name}: not quite a medal this time. The next contest is in {Format.Duration(HarvestFair.BreakSeconds)}."
            : $"{Format.Number(result.Score)} {result.Crop.Name} in the {result.Crop.Name} contest: +{result.Ribbons} Fair Ribbon{(result.Ribbons == 1 ? "" : "s")}.";
        QueueToast(title, body, FairBrush(result.Medal), 7, PopupKind.Collection, ("Ribbon stall", () => OpenPanelOn("FarmingTab")));
    }
}
