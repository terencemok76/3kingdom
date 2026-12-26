using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static string ReportFactionName(WorldState world, LocalizationService loc,
        WorldState.BattleReportData report, int factionId)
    {
        int ruler = report.RulersAtSettlement?.GetValueOrDefault(factionId) ?? 0;
        if (ruler <= 0 && factionId == report.AttackerFactionId) ruler = report.AttackerRulerOfficerId;
        return ruler > 0 && world.GetOfficer(ruler) is { } officer
            ? loc.GetOfficerName(officer) : loc.GetFactionName(world, factionId);
    }

    private static void BuildReportPages(Control dialog, WorldState.BattleReportData report,
        WorldState world, LocalizationService loc, int playerFactionId)
    {
        string T(string key) => loc.T("ui.report." + key);
        var content = dialog.GetNode<VBoxContainer>("Center/ReportPanel/Root/Body/Content");
        var route = content.GetNode<Label>("RouteLabel");
        if (report.Year > 0) route.Text = $"{report.Year}/{report.Month:00}     {route.Text}";
        if (report.BattleDays > 0) route.Text += "     ·     " + loc.Format("ui.report.days", report.BattleDays);
        route.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var summary = new HBoxContainer();
        content.AddChild(summary);
        content.MoveChild(summary, 1);
        content.GetNode<Label>("OutcomeLabel").Reparent(summary, false);
        var winner = content.GetNode<Label>("WinnerLabel");
        winner.Reparent(summary, false);
        winner.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        winner.HorizontalAlignment = HorizontalAlignment.Right;
        winner.VerticalAlignment = VerticalAlignment.Center;
        content.GetNode<Control>("Rule").Hide();
        var pages = new TabContainer
        {
            Name = "ReportPages", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            UseHiddenTabsForMinSize = false
        };
        content.AddChild(pages);
        pages.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        pages.AddThemeFontSizeOverride("font_size", 19);
        pages.AddThemeColorOverride("font_selected_color", new Color("ffde96"));
        pages.AddThemeColorOverride("font_unselected_color", new Color("c7bca6"));
        foreach (var state in new[] { "selected", "unselected", "hovered" })
        {
            pages.AddThemeStyleboxOverride("tab_" + state, new StyleBoxFlat
            {
                BgColor = new Color(state == "selected" ? "463520" : state == "hovered" ? "342e27" : "25221e"),
                BorderWidthBottom = state == "selected" ? 3 : 1,
                BorderColor = new Color(state == "selected" ? "d8ab60" : "695335"),
                ContentMarginLeft = 20, ContentMarginRight = 20, ContentMarginTop = 9, ContentMarginBottom = 9
            });
        }
        VBoxContainer Page(string title)
        {
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            pages.AddChild(scroll);
            pages.SetTabTitle(pages.GetTabCount() - 1, T(title));
            var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            scroll.AddChild(box);
            box.AddThemeConstantOverride("separation", 14);
            box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 1) });
            return box;
        }
        Label TextLine(Control parent, string text, int size = 16, string color = "cbbda4")
        {
            var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color(color));
            parent.AddChild(label);
            return label;
        }

        var overview = Page("overview");
        var forces = content.GetNode<HBoxContainer>("ForceRow");
        forces.Reparent(overview, false);
        void AddRate(string panel, int committed, int lost, string color)
        {
            var box = forces.GetNode<VBoxContainer>(panel + "/Margin/Content");
            box.GetNode<Label>("ForceLabel").AutowrapMode = TextServer.AutowrapMode.WordSmart;
            box.GetNode<Label>("SideLabel").AutowrapMode = TextServer.AutowrapMode.WordSmart;
            var valid = committed > 0 && lost >= 0 && lost <= committed;
            var rate = valid ? 100.0 * lost / committed : 0;
            TextLine(box, valid ? loc.Format("ui.report.rate", rate) : T("unknown"), 18, color);
            if (!valid) return;
            var bar = new ProgressBar
            {
                CustomMinimumSize = new Vector2(0, 8), ShowPercentage = false, Step = 0.01,
                Value = rate, TooltipText = $"{T("loss")}  {lost:N0} / {committed:N0}"
            };
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color("39352e") });
            bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color(color) });
            box.AddChild(bar);
        }
        AddRate("AttackerPanel", report.AttackerCommittedTroops, report.AttackerLostTroops, "f29978");
        AddRate("DefenderPanel", report.DefenderCommittedTroops, report.DefenderLostTroops, "8dcbea");
        if (report.PalaceGuardInitial > 0)
            TextLine(overview, loc.Format("palace.result", report.PalaceGuardRemaining,
                report.PalaceGuardInitial, report.PalaceDefenseRemaining), 18, "ffda86");
        var captured = content.GetNode<Label>("CapturedLabel");
        captured.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        captured.Reparent(overview, false);
        TextLine(overview, T(report.CaravanEscortOutcome == CaravanEscortOutcome.None ? "note" : "transport"));

        var officers = Page("officers");
        var records = report.OfficerRecords.OrderByDescending(r => r.EnemyLosses).ThenByDescending(r => r.Routs)
            .ThenByDescending(r => r.DuelsWon).ThenBy(r => r.OfficerId).ToList();
        if (records.Count == 0) TextLine(officers, T("empty"), 18);
        else
        {
            TextLine(officers, T("credit"));
            var inset = new MarginContainer();
            inset.AddThemeConstantOverride("margin_right", 14);
            officers.AddChild(inset);
            var grid = new GridContainer { Columns = 7 };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 10);
            inset.AddChild(grid);
            void Cell(string text, int column, string color)
            {
                var label = TextLine(grid, text, 17, color);
                label.HorizontalAlignment = column < 2 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                label.AutowrapMode = TextServer.AutowrapMode.Off;
                label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                label.CustomMinimumSize = new Vector2(column switch { 0 => 105, 1 => 140, 2 => 96, 5 or 6 => 89, _ => 57 }, 0);
                label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                label.TooltipText = text;
            }
            string[] headers = { "officer", "side", "hits", "routs", "joint", "duels", "gate" };
            for (int i = 0; i < headers.Length; i++) Cell(T(headers[i]), i, "e5bf77");
            foreach (var row in records)
            {
                var name = world.GetOfficer(row.OfficerId) is { } o ? loc.GetOfficerName(o) : $"#{row.OfficerId}";
                var attack = row.Side == CampaignBattleSide.Attacker;
                var side = T(attack ? "attack_short" : "defense_short");
                Cell(name, 0, row.FactionId == playerFactionId ? "ffdf92" : "f3ead8");
                Cell(side + " · " + ReportFactionName(world, loc, report, row.FactionId), 1, attack ? "f29978" : "8dcbea");
                int[] values = { row.EnemyLosses, row.Routs, row.JointAttacks, row.DuelsWon, row.GateDamage };
                for (int i = 0; i < values.Length; i++)
                    Cell(values[i] == 0 ? "—" : values[i].ToString("N0"), i + 2, values[i] == 0 ? "968a78" : "efe5cf");
            }
        }
        var settlement = Page("settlement");
        if (report.CaravanEscortOutcome == CaravanEscortOutcome.None && !report.IncompleteSettlement)
        {
            TextLine(settlement, T("net"), 19, "e5bf77");
            TextLine(settlement, loc.Format("ui.report.balance", loc.T("ui.campaign.battle_report_attacker"),
                (long)report.AttackerGoldGained - report.AttackerGoldSpent,
                (long)report.AttackerFoodGained - report.AttackerFoodSpent), 18, "f29978");
            TextLine(settlement, loc.Format("ui.report.balance", loc.T("ui.campaign.battle_report_defender"),
                (long)report.DefenderGoldGained - report.DefenderGoldSpent,
                (long)report.DefenderFoodGained - report.DefenderFoodSpent), 18, "8dcbea");
            settlement.AddChild(new HSeparator());
        }
        foreach (var key in new[] { "ResourceLabel", "ParticipantSettlementLabel" })
        {
            var label = content.GetNode<Label>(key);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.Reparent(settlement, false);
        }
        content.MoveChild(content.GetNode<Control>("ButtonRow"), -1);
    }
}
