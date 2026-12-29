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
            if (_fameDetail.FindChild("StoryStage", true, false) is StoryStage { Visible: true } stage)
            {
                stage.ExitReplay();
                return;
            }
            if (_fameDetail.FindChild("CloseBook", true, false) is Button close && close.IsVisibleInTree())
            {
                close.EmitSignal(Button.SignalName.Pressed);
                return;
            }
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
        var stats = new VBoxContainer { Name = "FameStatistics", Visible = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddChild(stats);
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 12);
        body.AddChild(footer);
        var info = new Label { Name = "FameStatus", ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        footer.AddChild(info);
        Button ActionButton(Control parent, string name, string label, Action? action = null)
        {
            var button = new Button { Name = name, Text = label, CustomMinimumSize = new(parent == footer ? 170 : 205, 48) };
            ApplyButtonTheme(button);
            parent.AddChild(button);
            if (action != null) button.Pressed += action;
            return button;
        }
        List<FameEntry> entries = new(), shown = new();
        int skipped = 0;
        FameEntry? Selected() => table.GetSelected() is { } row ? shown[row.GetMetadata(0).AsInt32()] : null;
        void ViewEntry(FameEntry entry)
        {
            if (_fameDetail != null) return;
            panel.Hide();
            var detail = _fameDetail = new ColorRect { Name = "FameRecord", Color = new Color("101115") };
            _root.AddChild(detail);
            detail.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var card = HudController.BuildRecord(detail, text, entry, BuildOfficerPortraitTexture);
            var context = new Label { Text = entry.Story(text) + "    ·    " + Date(entry),
                HorizontalAlignment = HorizontalAlignment.Center };
            context.AddThemeColorOverride("font_color", new Color("d8c499"));
            card.AddChild(context);
            card.MoveChild(context, 1);
            ActionButton(card, "FameReturn", T("list"), BackFromFame);
        }
        var updateStats = BuildStatistics(stats, text, ViewEntry);
        var toggle = ActionButton(footer, "FameStats", T("stats"));
        void Export(bool csv)
        {
            if (shown.Count == 0) return;
            var root = HallOfFame.Root;
            string message;
            bool saved = false;
            try
            {
                var entry = Selected();
                if (!csv && entry == null) return;
                string content = csv ? FameExport.Csv(shown, text) :
                    FameExport.Markdown(entry!, HallOfFame.ReadBook(root, entry!, text), text);
                string path = FameExport.Write(root, csv, content);
                message = text.Format("fame.saved", System.IO.Path.GetFileName(path)) +
                    "\n\n" + FameExport.Folder(root);
                saved = true;
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                message = T("error");
            }
            var dialog = new AcceptDialog { Name = "FameExportResult", Title = T(csv ? "csv" : "md"),
                DialogText = message, DialogAutowrap = true, Exclusive = true };
            panel.AddChild(dialog);
            if (saved)
            {
                dialog.AddButton(T("folder"), true, "folder");
                dialog.CustomAction += _ =>
                {
                    if (OS.ShellOpen(FameExport.Folder(root)) != Error.Ok) dialog.DialogText = FameExport.Folder(root);
                };
            }
            dialog.Confirmed += dialog.QueueFree;
            dialog.Canceled += dialog.QueueFree;
            dialog.PopupCentered(new Vector2I(770, 260));
        }
        var csv = ActionButton(footer, "FameCsv", T("csv"), () => Export(true));
        csv.TooltipText = T("csvHint");
        var md = ActionButton(footer, "FameMarkdown", T("md"), () => Export(false));
        md.TooltipText = T("mdHint");
        void View() { if (Selected() is { } e) ViewEntry(e); }
        var view = ActionButton(footer, "FameView", T("view"), View);
        static void MarkDestructive(Button button)
        {
            foreach (string state in new[] { "normal", "hover", "pressed" })
            {
                var box = (StyleBoxFlat)button.GetThemeStylebox(state).Duplicate();
                box.BgColor = new Color(state switch { "hover" => "ad4039", "pressed" => "682321", _ => "8b302b" });
                box.BorderColor = new Color("d67b66");
                button.AddThemeStyleboxOverride(state, box);
            }
            foreach (string key in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
                button.AddThemeColorOverride(key, Colors.White);
        }
        var delete = ActionButton(footer, "FameDelete", T("delete"));
        MarkDestructive(delete);
        delete.Pressed += () =>
        {
            if (Selected() is not { } entry || stats.Visible) return;
            var dialog = new ConfirmationDialog
            {
                Name = "FameDeleteConfirm", Title = T("delete"), Exclusive = true, DialogAutowrap = true,
                OkButtonText = T("permanent"), CancelButtonText = text.T("ui.cancel"),
                DialogText = $"{T(entry.Group.ToString())}    ·    {entry.Story(text)}    ·    {T(entry.Defeat ? "loss" : "win")}\n" +
                    $"{text.T("victory.founder")}    {entry.For(text).OpeningRuler}    ·    {T("score")}    {entry.Score?.ToString() ?? "—"}    {entry.Grade}\n" +
                    $"{T("date")}    {entry.Finished.ToLocalTime():yyyy-MM-dd HH:mm:ss}\n\n{T("warning")}"
            };
            panel.AddChild(dialog);
            foreach (var button in new[] { dialog.GetOkButton(), dialog.GetCancelButton() })
            {
                ApplyButtonTheme(button);
                foreach (string state in new[] { "normal", "pressed", "hover" })
                {
                    var box = button.GetThemeStylebox(state);
                    box.ContentMarginLeft = box.ContentMarginRight = 32;
                    box.ContentMarginTop = box.ContentMarginBottom = 10;
                }
            }
            MarkDestructive(dialog.GetOkButton());
            dialog.Canceled += dialog.QueueFree;
            dialog.Confirmed += () =>
            {
                dialog.QueueFree();
                bool removed = HallOfFame.Delete(HallOfFame.Root, entry);
                LoadGroup(scenario.Selected > 0 ? scenario.Text : null);
                if (!removed) info.TooltipText = info.Text = T("deleteError");
            };
            dialog.PopupCentered(new Vector2I(670, 300));
            dialog.GetCancelButton().GrabFocus();
        };
        toggle.Pressed += () =>
        {
            stats.Visible = !stats.Visible;
            table.Visible = sort.Visible = view.Visible = delete.Visible = md.Visible = !stats.Visible;
            toggle.Text = T(stats.Visible ? "ranking" : "stats");
            title.Text = stats.Visible ? T("title") + "    ·    " + T("stats") : T("title");
            if (stats.Visible) updateStats(shown);
        };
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
            delete.Disabled = view.Disabled = csv.Disabled = md.Disabled = shown.Count == 0;
            if (stats.Visible) updateStats(shown);
            info.Text = entries.Count == 0 ? T("empty") : shown.Count == 0 ? T("none") : text.Format("fame.count", shown.Count);
            if (skipped > 0) info.Text += "    " + text.Format("fame.skipped", skipped);
            info.TooltipText = info.Text;
        }
        void LoadGroup(string? keepStory = null)
        {
            entries = HallOfFame.Load(HallOfFame.Root, (FameGroup)group.Selected, out skipped);
            scenario.Clear();
            scenario.AddItem(T("all"));
            foreach (string story in entries.Select(e => e.Story(text)).Distinct().Order())
            {
                scenario.AddItem(story);
                if (story == keepStory) scenario.Select(scenario.ItemCount - 1);
            }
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
