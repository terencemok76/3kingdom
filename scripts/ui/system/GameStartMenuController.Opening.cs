using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private PanelContainer? _openingOverlay;

    internal void ChooseOpeningDeployment(WorldState world, Action enter)
    {
        var player = world.Factions.FirstOrDefault(f => f.IsPlayer);
        var options = OpeningDeployment.Choices(world, player?.Id ?? 0).ToArray();
        if (options.Length < 2)
        {
            if (options.Length == 1) OpeningDeployment.TryApply(world, options[0]);
            enter();
            return;
        }

        var text = _localization!;
        var ruler = world.GetOfficer(options[0].RulerId)!;
        var layout = OpenOverlay("OpeningDeployment", out _openingOverlay);
        layout.Alignment = BoxContainer.AlignmentMode.Center;
        var portrait = new TextureRect { Texture = BuildOfficerPortraitTexture(ruler.EffectivePortraitId),
            CustomMinimumSize = new(180, 180), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        layout.AddChild(portrait);
        var title = new Label { Text = text.Format("opening.title", text.GetOfficerName(ruler)),
            HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 30);
        title.AddThemeColorOverride("font_color", new Color("ffda76"));
        layout.AddChild(title);
        layout.AddChild(new Label { Text = text.T("opening." + options[0].EventId),
            HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var buttons = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        buttons.AddThemeConstantOverride("separation", 12);
        layout.AddChild(buttons);
        foreach (var option in options)
        {
            var button = PickerAction(buttons, $"DeployTo{option.ToCityId}", "opening.hold", () =>
            {
                if (_openingOverlay == null) return;
                CloseOverlay(ref _openingOverlay);
                if (OpeningDeployment.TryApply(world, option)) enter();
                else ChooseOpeningDeployment(world, enter);
            });
            button.CustomMinimumSize = new(850, 62);
            if (option.Infantry == 0) continue;
            var from = world.GetCity(option.FromCityId)!;
            var to = world.GetCity(option.ToCityId)!;
            button.Text = text.Format("opening.move", text.GetCityName(from), from.Troops, from.Troops - option.Infantry,
                text.GetCityName(to), to.Troops, to.Troops + option.Infantry, option.Infantry, option.FoodCost);
        }
    }
}
