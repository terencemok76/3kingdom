using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private Control? _battleArchive;
    private Control? _archivedReport;
    private Action? _leaveCareer;

    private void BackFromBattleHistory()
    {
        if (_archivedReport != null)
        {
            _archivedReport.QueueFree();
            _archivedReport = null;
            _battleArchive?.Show();
            return;
        }
        if (_leaveCareer != null) { _leaveCareer(); return; }
        _battleArchive?.QueueFree();
        _battleArchive = null;
    }

    internal void OpenBattleHistory(int officerId = 0)
    {
        if (_battleArchive != null || _battleReportDialog != null || _localization is not { } loc ||
            _turnManager?.World is not { } world) return;
        int player = _turnManager.GetPlayerFactionId();
        var history = BattleReportPlayerRules.History(world.BattleReports, player);
        var careers = BattleReportPlayerRules.Careers(history);
        string T(string key) => loc.T("ui.archive." + key);
        string Officer(int id) => world.GetOfficer(id) is { } o ? loc.GetOfficerName(o) : $"#{id}";
        string City(int id) => world.GetCity(id) is { } c ? loc.GetCityName(c) : "?";
        string Dates(WorldState.BattleReportData r)
        {
            var end = $"{r.Year}/{r.Month:00}";
            return r.StartedYear > 0 && r.StartedMonth > 0 && (r.StartedYear != r.Year || r.StartedMonth != r.Month)
                ? $"{r.StartedYear}/{r.StartedMonth:00} – {end}" : end;
        }

        var root = GD.Load<PackedScene>(BattleReportDialogScenePath).Instantiate<Control>();
        _battleArchive = root;
        root.Name = "BattleArchive";
        root.ZIndex = 900;
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        var panel = root.GetNode<Control>("Center/ReportPanel");
        panel.CustomMinimumSize = new Vector2(1040, 680);
        var content = panel.GetNode<VBoxContainer>("Root/Body/Content");
        foreach (var child in content.GetChildren())
        {
            content.RemoveChild(child);
            child.QueueFree();
        }
        var header = panel.GetNode<HBoxContainer>("Root/Header/TitleRow");
        header.GetNode<Label>("TitleLabel").Text = T("title");
        header.GetNode<Button>("CloseButton").Pressed += () => { _leaveCareer = null; BackFromBattleHistory(); };
        var tools = new HBoxContainer();
        content.AddChild(tools);
        Button ButtonFor(string key)
        {
            var button = new Button { Text = T(key), CustomMinimumSize = new Vector2(140, 40) };
            if (MainHudViewButton != null) CopyButtonTheme(MainHudViewButton, button);
            tools.AddChild(button);
            return button;
        }
        var battles = ButtonFor("battles");
        var officers = ButtonFor("officers");
        var search = new LineEdit
        {
            Name = "Search", PlaceholderText = T("search"), ClearButtonEnabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        tools.AddChild(search);
        var summary = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        summary.AddThemeColorOverride("font_color", new Color("f3d395"));
        summary.AddThemeFontSizeOverride("font_size", 19);
        content.AddChild(summary);
        var table = new Tree
        {
            Name = "Records", HideRoot = true, SelectMode = Tree.SelectModeEnum.Row,
            ColumnTitlesVisible = true, SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        table.AddThemeFontSizeOverride("font_size", 18);
        table.AddThemeConstantOverride("v_separation", 10);
        table.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("1c1b1c") });
        table.AddThemeStyleboxOverride("selected", new StyleBoxFlat { BgColor = new Color("59452b") });
        table.AddThemeStyleboxOverride("selected_focus", new StyleBoxFlat { BgColor = new Color("59452b") });
        content.AddChild(table);
        var footer = new HBoxContainer();
        content.AddChild(footer);
        var hint = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
        footer.AddChild(hint);
        var back = new Button { CustomMinimumSize = new Vector2(120, 38) };
        var open = new Button { CustomMinimumSize = new Vector2(160, 38) };
        foreach (var b in new[] { back, open })
        {
            if (MainHudViewButton != null) CopyButtonTheme(MainHudViewButton, b);
            footer.AddChild(b);
        }
        back.Pressed += BackFromBattleHistory;
        var actions = new List<Action>();
        bool ranking = false;
        int focus = officerId;
        string savedSearch = "";
        void Refresh()
        {
            search.PlaceholderText = T(ranking ? "find_officer" : "search");
            var query = search.Text.Trim();
            bool Matches(string text) => text.Contains(query, StringComparison.OrdinalIgnoreCase);
            table.Clear();
            actions.Clear();
            battles.Disabled = !ranking && focus == 0;
            officers.Disabled = ranking;
            back.Text = T(_leaveCareer != null ? "return" : "close");
            open.Text = T(ranking ? "career" : "open");
            var titles = ranking
                ? new[] { loc.T("ui.report.officer"), T("count"), loc.T("ui.report.hits"), loc.T("ui.report.routs"),
                    loc.T("ui.report.joint"), loc.T("ui.report.duels"), loc.T("ui.report.gate") }
                : focus > 0
                    ? new[] { T("date"), T("route"), loc.T("ui.report.hits"), loc.T("ui.report.routs"),
                        loc.T("ui.report.joint"), loc.T("ui.report.duels"), loc.T("ui.report.gate"), T("outcome") }
                    : new[] { T("date"), T("route"), T("participants"), T("kind"), T("days"), T("outcome") };
            int[] widths = ranking ? new[] { 210, 120, 142, 100, 95, 120, 132 }
                : focus > 0 ? new[] { 177, 180, 108, 76, 72, 99, 111, 117 }
                : new[] { 184, 217, 220, 96, 70, 150 };
            table.Columns = titles.Length;
            for (int i = 0; i < titles.Length; i++)
            {
                table.SetColumnTitle(i, titles[i]);
                table.SetColumnCustomMinimumWidth(i, widths[i]);
                table.SetColumnExpand(i, true);
                table.SetColumnClipContent(i, true);
            }
            var parent = table.CreateItem();
            void Row(string[] cells, Action action, Color tint)
            {
                var item = table.CreateItem(parent);
                item.SetMetadata(0, actions.Count);
                actions.Add(action);
                for (int i = 0; i < cells.Length; i++)
                {
                    item.SetText(i, cells[i]);
                    item.SetTooltipText(i, cells[i]);
                    item.SetTextAlignment(i, HorizontalAlignment.Center);
                }
                item.SetCustomColor(ranking ? 0 : cells.Length - 1, tint);
                if (actions.Count == 1) item.Select(0);
            }

            if (ranking)
            {
                summary.Text = T("scope");
                foreach (var career in careers)
                {
                    var name = Officer(career.OfficerId);
                    if (!Matches(name)) continue;
                    Row(new[] { name, career.Battles.ToString(), $"{career.Losses:N0}", career.Routs.ToString(),
                        career.Joint.ToString(), career.Duels.ToString(), $"{career.Gate:N0}" }, () =>
                    {
                        savedSearch = search.Text;
                        focus = career.OfficerId;
                        ranking = false;
                        _leaveCareer = () => Switch(true, savedSearch);
                        search.Text = "";
                        Refresh();
                    }, new Color("f3d395"));
                }
            }
            else
            {
                int wins = 0, defeats = 0;
                foreach (var r in history)
                {
                    if (focus > 0 && !r.OfficerRecords.Any(x => x.OfficerId == focus)) continue;
                    var dates = Dates(r);
                    var route = City(r.SourceCityId) + " → " + City(r.TargetCityId);
                    var escort = r.CaravanEscortOutcome != CaravanEscortOutcome.None;
                    var sides = (escort ? loc.T("ui.battle.caravan_report_ambush_side") : ReportFactionName(world, loc, r, r.AttackerFactionId))
                        + " / " + ReportFactionName(world, loc, r, r.DefenderFactionId);
                    var kind = T(escort ? "escort" : r.Stage == CampaignStage.FieldBattle ? "field" : "city");
                    if (!Matches($"{dates} {route} {sides} {kind}") &&
                        !r.OfficerRecords.Any(x => Matches(Officer(x.OfficerId))) &&
                        !r.CapturedOfficerIds.Any(id => Matches(Officer(id))) &&
                        !r.ParticipantContributions.Any(x => Matches(ReportFactionName(world, loc, r, x.FactionId)))) continue;
                    bool? won = r.IncompleteSettlement ? null : escort ? r.CaravanEscortOutcome != CaravanEscortOutcome.Plundered
                        : BattleReportPlayerRules.DidPlayerWin(r, player);
                    if (won == true) wins++;
                    if (won == false) defeats++;
                    var outcome = won == null ? T("pending") : r.CaravanEscortOutcome switch
                    {
                        CaravanEscortOutcome.Delivered => loc.T("ui.battle.caravan_report_delivered"),
                        CaravanEscortOutcome.ReturnedToSource => loc.T("ui.battle.caravan_report_returned"),
                        _ => T(won.Value ? "win" : "loss")
                    };
                    var cells = new[] { dates, route, sides, kind, r.BattleDays > 0 ? r.BattleDays.ToString() : "—", outcome };
                    if (focus > 0)
                    {
                        var contributions = r.OfficerRecords.Where(x => x.OfficerId == focus).ToList();
                        cells = new[] { dates, route, $"{contributions.Sum(x => x.EnemyLosses):N0}",
                            contributions.Sum(x => x.Routs).ToString(), contributions.Sum(x => x.JointAttacks).ToString(),
                            contributions.Sum(x => x.DuelsWon).ToString(), $"{contributions.Sum(x => x.GateDamage):N0}", outcome };
                    }
                    Row(cells, () =>
                    {
                        if (_archivedReport != null) return;
                        root.Hide();
                        _archivedReport = CreateBattleReportDialog(world, loc, player, r, true, BackFromBattleHistory);
                        _archivedReport.ZIndex = 901;
                        _archivedReport.MouseFilter = Control.MouseFilterEnum.Stop;
                        if (focus > 0) _archivedReport.GetNode<TabContainer>("Center/ReportPanel/Root/Body/Content/ReportPages").CurrentTab = 1;
                    }, new Color(won == true ? "efcd81" : won == false ? "f19885" : "c6c6c6"));
                }
                var total = careers.Find(x => x.OfficerId == focus);
                summary.Text = focus == 0 ? loc.Format("ui.archive.summary", actions.Count, wins, defeats, actions.Count - wins - defeats)
                    : total == null ? Officer(focus) + " · " + T("empty")
                    : loc.Format("ui.archive.individual", Officer(focus), total.Battles, total.Losses, total.Routs, total.Joint, total.Duels, total.Gate);
            }
            open.Disabled = actions.Count == 0;
            hint.Text = actions.Count == 0 ? T(ranking ? "empty" : "none") : "";
        }
        void Switch(bool showCareers, string text = "")
        {
            _leaveCareer = null;
            focus = 0;
            ranking = showCareers;
            search.Text = text;
            Refresh();
        }
        void Activate()
        {
            if (table.GetSelected() is { } selected) actions[selected.GetMetadata(0).AsInt32()]();
        }
        battles.Pressed += () => Switch(false);
        officers.Pressed += () => Switch(true);
        search.TextChanged += _ => Refresh();
        table.ItemActivated += Activate;
        open.Pressed += Activate;
        (GetNodeOrNull<Control>("Root") as Node ?? this).AddChild(root);
        root.Show();
        Refresh();
    }
}
