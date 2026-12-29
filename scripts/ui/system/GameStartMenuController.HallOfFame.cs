using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private PanelContainer? _fame;
    private ColorRect? _fameDetail;

    private void BackFromFame()
    {
        if (_fameDetail != null)
        {
            _fameDetail.QueueFree();
            _fameDetail = null;
            _fame!.Show();
            return;
        }
        _fame?.QueueFree();
        _fame = null;
        GetNode<Control>("Root/CenterContainer").Show();
    }

    private void OpenHallOfFame()
    {
        if (_root == null || _localization is not { } text || _fame != null) return;
        string T(string key) => text.T("fame." + key);
        GetNode<Control>("Root/CenterContainer").Hide();
        var panel = _fame = new PanelContainer { Name = "HallOfFame" };
        _root.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        panel.OffsetLeft = panel.OffsetTop = 44;
        panel.OffsetRight = panel.OffsetBottom = -44;
        var style = new StyleBoxFlat { BgColor = new Color("16171bf9"), BorderColor = new Color("bc9759") };
        style.SetBorderWidthAll(2);
        style.SetContentMarginAll(30);
        panel.AddThemeStyleboxOverride("panel", style);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 18);
        panel.AddChild(body);
        var title = new Label { Text = T("title"), HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 36);
        title.AddThemeColorOverride("font_color", new Color("ffda86"));
        body.AddChild(title);
        var filters = new HBoxContainer();
        filters.AddThemeConstantOverride("separation", 14);
        body.AddChild(filters);
        OptionButton Options(string name, params string[] labels)
        {
            var button = new OptionButton { Name = name, CustomMinimumSize = new(175, 46) };
            filters.AddChild(button);
            foreach (var label in labels) button.AddItem(T(label));
            return button;
        }
        var group = Options("FameGroup", Enum.GetNames<FameGroup>());
        group.Select((int)(OS.GetCmdlineUserArgs().Contains("--branch-audit") ? FameGroup.Test :
            OS.IsDebugBuild() ? FameGroup.Debug : FameGroup.Standard));
        var scenario = Options("FameStory");
        scenario.CustomMinimumSize = new(275, 46);
        scenario.FitToLongestItem = false;
        scenario.ClipText = true;
        var outcome = Options("FameOutcome", "both", "win", "loss");
        var sort = Options("FameSort", "newest", "oldest", "highest");
        sort.Select(2);
        var query = new LineEdit { Name = "FameSearch", PlaceholderText = T("search"), ClearButtonEnabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        filters.AddChild(query);
        var table = new Tree { Name = "FameTable", HideRoot = true, ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddChild(table);
        string[] columns = ["#", text.T("victory.founder"), T("story"), T("outcome"),
            text.T("victory.elapsed"), T("score"), T("grade"), text.T("style.title"), T("date")];
        int[] widths = [50, 165, 245, 115, 265, 85, 85, 205, 155];
        table.Columns = columns.Length;
        for (int i = 0; i < columns.Length; i++)
        {
            table.SetColumnTitle(i, columns[i]);
            table.SetColumnCustomMinimumWidth(i, widths[i]);
            table.SetColumnExpand(i, i == 2);
            table.SetColumnTitleAlignment(i, HorizontalAlignment.Left);
        }
        table.AddThemeFontSizeOverride("font_size", 20);
        table.AddThemeFontSizeOverride("title_button_font_size", 19);
        table.AddThemeConstantOverride("v_separation", 14);
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 15);
        body.AddChild(footer);
        var info = new Label { Name = "FameStatus", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        footer.AddChild(info);
        Button ActionButton(Control parent, string name, string label, Action action)
        {
            var button = new Button { Name = name, Text = label, CustomMinimumSize = new(205, 48) };
            ApplyButtonTheme(button);
            parent.AddChild(button);
            button.Pressed += action;
            return button;
        }
        List<FameEntry> entries = new(), shown = new();
        int skipped = 0;
        void View()
        {
            if (_fameDetail != null || table.GetSelected() is not { } row) return;
            var entry = shown[row.GetMetadata(0).AsInt32()];
            panel.Hide();
            var detail = _fameDetail = new ColorRect { Name = "FameRecord", Color = new Color("101115") };
            _root.AddChild(detail);
            detail.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var card = HudController.BuildRecord(detail, text, entry);
            var context = new Label { Text = entry.Story(text) + "    ·    " + Date(entry),
                HorizontalAlignment = HorizontalAlignment.Center };
            context.AddThemeColorOverride("font_color", new Color("d8c499"));
            card.AddChild(context);
            card.MoveChild(context, 1);
            ActionButton(card, "FameReturn", T("list"), BackFromFame);
        }
        var view = ActionButton(footer, "FameView", T("view"), View);
        ActionButton(footer, "FameBack", text.T("ui.back"), BackFromFame);
        table.ItemActivated += View;
        string Date(FameEntry e) => e.Finished.ToLocalTime().ToString("yyyy-MM-dd");
        string Style(FameEntry e) => e.Style?.Primary is { } primary ? text.T("style." + primary) : "—";
        void Refresh()
        {
            string search = query.Text.Trim();
            var matches = entries.Where(e =>
                (scenario.Selected <= 0 || e.Story(text) == scenario.Text) &&
                (outcome.Selected == 0 || e.Defeat == (outcome.Selected == 2)) &&
                $"{e.Zh.Lineage} {e.En.Lineage} {Date(e)} {e.Score} {Style(e)}".Contains(search, StringComparison.OrdinalIgnoreCase));
            shown = (sort.Selected switch
            {
                1 => matches.OrderBy(e => e.Finished),
                2 => matches.OrderByDescending(e => e.Score).ThenByDescending(e => e.Finished),
                _ => matches.OrderByDescending(e => e.Finished)
            }).ToList();
            table.Clear();
            var root = table.CreateItem();
            for (int index = 0; index < shown.Count; index++)
            {
                var e = shown[index];
                var result = e.For(text);
                var row = table.CreateItem(root);
                row.SetMetadata(0, index);
                string[] cells = [(index + 1).ToString(), result.OpeningRuler, e.Story(text), T(e.Defeat ? "loss" : "win"),
                    result.ElapsedMonths is int m ? text.Format("victory.duration", m / 12, m % 12, m) : "—",
                    e.Score?.ToString() ?? "—", e.Grade ?? "—", Style(e), Date(e)];
                for (int i = 0; i < cells.Length; i++)
                {
                    row.SetText(i, cells[i]);
                    row.SetTooltipText(i, cells[i]);
                }
                row.SetCustomColor(3, new Color(e.Defeat ? "eb9981" : "ffda86"));
                row.SetCustomColor(6, new Color("ffda86"));
                if (e.Merit != null) row.SetTooltipText(6, text.T(e.Merit.TitleKey(e.Defeat)));
                if (index == 0) row.Select(0);
            }
            view.Disabled = shown.Count == 0;
            info.Text = entries.Count == 0 ? T("empty") : shown.Count == 0 ? T("none") : text.Format("fame.count", shown.Count);
            if (skipped > 0) info.Text += "    " + text.Format("fame.skipped", skipped);
        }
        void LoadGroup()
        {
            entries = HallOfFame.Load(HallOfFame.Root, (FameGroup)group.Selected, out skipped);
            scenario.Clear();
            scenario.AddItem(T("all"));
            foreach (string story in entries.Select(e => e.Story(text)).Distinct().Order()) scenario.AddItem(story);
            Refresh();
        }
        group.ItemSelected += _ => LoadGroup();
        scenario.ItemSelected += _ => Refresh();
        outcome.ItemSelected += _ => Refresh();
        sort.ItemSelected += _ => Refresh();
        query.TextChanged += _ => Refresh();
        LoadGroup();
    }
}
