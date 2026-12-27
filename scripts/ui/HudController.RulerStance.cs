using System;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private void ShowStanceChoice(WorldState world, int player, LocalizationService t)
    {
        var ruler = world.GetOfficer(world.GetFaction(player)!.RulerOfficerId)!;
        var home = MainCityRules.FindMainCity(world, player)!;
        var root = new ColorRect { Name = "RulerStance", Color = new Color("08080be0"), MouseFilter = Control.MouseFilterEnum.Stop };
        _storyDialog = root;
        GetNode<Control>("Root").AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { Size = new(1160, 680) };
        root.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        panel.AddThemeStyleboxOverride("panel", CreateMonthlyReportPanelStyle());
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 18);
        panel.AddChild(layout);
        QuestLabel(layout, t.T("stance.title"), 29, "ffda86");
        bool missions = StoryExperience.Options(world).Missions;
        if (missions) QuestLabel(layout, t.T("stance.hint"), 19);
        var options = new HBoxContainer();
        options.AddThemeConstantOverride("separation", 12);
        layout.AddChild(options);
        var row = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 28);
        layout.AddChild(row);
        var actor = new VBoxContainer { CustomMinimumSize = new(255, 0) };
        row.AddChild(actor);
        actor.AddChild(new TextureRect { Texture = BuildOfficerPortraitTexture(ruler.Id), CustomMinimumSize = new(255, 255),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        QuestLabel(actor, t.GetOfficerName(ruler) + "   ·   " + t.GetCityName(home), 20, "f5dcac");
        var detail = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        detail.AddThemeConstantOverride("separation", 15);
        row.AddChild(detail);
        var title = QuestLabel(detail, "", 23, "ffda86");
        var effect = QuestLabel(detail, "", 19, "a9d6c2");
        var first = QuestLabel(detail, "", 19);
        var second = QuestLabel(detail, "", 19);
        first.Visible = second.Visible = missions;
        RulerStance? selection = null;
        var confirm = QuestButton(layout, "ConfirmStance", t.T("stance.confirm"), () =>
        {
            if (_storyDialog != root || _turnManager?.World != world || selection is not { } choice ||
                !RulerStanceRules.Choose(world, player, choice)) return;
            _storyDialog = null;
            root.QueueFree();
            var task = RulerStanceRules.Step(choice, 1).Task;
            AddLog(t.T("stance." + choice) + (missions ? "   ·   " + t.Format("mission.assigned", t.T("quest." + task.Id),
                t.GetCityName(home), task.Months) : ""), isPlayerRelated: true);
            RefreshMonth();
        }, true);
        confirm.Disabled = true;
        string Summary(RulerStance choice, int stage)
        {
            var task = RulerStanceRules.Step(choice, stage).Task;
            return t.Format("stance.step", stage, t.T("quest." + task.Id), task.Months, task.Reward) +
                "\n" + t.T("quest.desc." + task.Id);
        }
        var group = new ButtonGroup();
        foreach (var choice in Enum.GetValues<RulerStance>())
        {
            var button = QuestButton(options, "Stance_" + choice, t.T("stance." + choice), () =>
            {
                selection = choice;
                title.Text = t.T("stance." + choice);
                effect.Text = ImperialCourtRules.StanceEffect(world, t, choice);
                first.Text = Summary(choice, 1);
                second.Text = Summary(choice, 2);
                confirm.Text = t.T("stance.confirm") + "   ·   " + title.Text;
                confirm.Disabled = false;
            });
            button.ButtonGroup = group;
            button.ToggleMode = true;
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.Disabled = !RulerStanceRules.Available(world, choice);
            if (button.Disabled) button.TooltipText = t.T("stance.unavailable");
        }
        title.Text = t.T("stance.select");
        first.Text = string.Join("\n", Array.ConvertAll(Enum.GetValues<RulerStance>(), choice =>
            t.T("stance." + choice) + "     " + t.T("quest." + RulerStanceRules.Step(choice, 1).Task.Id) +
            "   →   " + t.T("quest." + RulerStanceRules.Step(choice, 2).Task.Id)));
    }
}
