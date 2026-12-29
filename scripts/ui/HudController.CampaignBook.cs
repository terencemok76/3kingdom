using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static void ShowBook(Control parent, Control record, LocalizationService text, FameEntry entry,
        CampaignBook book, System.Func<int, Texture2D?> portrait)
    {
        string T(string key) => text.T("book." + key);
        record.Hide();
        var panel = new PanelContainer { Name = "CampaignBook", CustomMinimumSize = new(1350, 730) };
        var style = CreateMonthlyReportCardStyle();
        style.BgColor = new Color("15151afa");
        style.BorderColor = new Color("bc9759");
        style.SetContentMarginAll(26);
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 14);
        panel.AddChild(body);
        var header = new HBoxContainer();
        body.AddChild(header);
        var heading = QuestLabel(header, entry.Story(text) + "   ·   " + entry.For(text).Lineage, 24, "ffda86");
        heading.MaxLinesVisible = 2;
        heading.TooltipText = heading.Text;
        var replay = QuestButton(header, "BookReplay", T("replay"), () =>
        {
            if (book.Replay is not { Valid: true } movie || !panel.Visible) return;
            panel.Hide();
            var stage = new StoryStage();
            parent.GetParent<Control>().AddChild(stage);
            stage.Present(movie.Scene(entry.Defeat, text.IsTraditionalChinese), text,
                text.T(entry.Defeat ? "defeat.title" : "victory.title"),
                id => portrait(movie.Cues.FirstOrDefault(c => c.Actor == id)?.Portrait ?? 0),
                panel.Show, decision: false, replay: true);
        }, true);
        replay.CustomMinimumSize = new(200, 44);
        replay.Disabled = book.Replay is not { Valid: true };
        if (replay.Disabled) replay.TooltipText = T("noReplay");
        QuestButton(header, "CloseBook", T("back"), () =>
        {
            panel.Hide();
            panel.QueueFree();
            record.Show();
        }).CustomMinimumSize = new(200, 44);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 12);
        body.AddChild(bar);
        var group = new ButtonGroup();
        int page = 0;
        var year = new OptionButton { Name = "BookYear", CustomMinimumSize = new(180, 46) };
        year.AddItem(T("years"));
        var years = book.Rows.Where(r => r.Year > 0 && r.Kind != "ruler").Select(r => r.Year).Distinct().Order().ToArray();
        foreach (int y in years) year.AddItem(y.ToString());
        var category = new OptionButton { Name = "BookCategory", CustomMinimumSize = new(220, 46) };
        string[] kinds = ["all", "realm", "event", "land", "war", "fall", "crown"];
        foreach (string key in kinds) category.AddItem(T(key));
        var table = new Tree { Name = "BookTable", Columns = 3, HideRoot = true, ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        table.AddThemeConstantOverride("v_separation", 10);
        table.AddThemeFontSizeOverride("font_size", 18);
        string[] headings = ["date", "kind", "detail"];
        for (int i = 0; i < 3; i++)
        {
            table.SetColumnTitle(i, T(headings[i]));
            table.SetColumnTitleAlignment(i, HorizontalAlignment.Left);
            table.SetColumnExpand(i, i == 2);
            table.SetColumnCustomMinimumWidth(i, i == 0 ? 208 : 158);
        }
        var note = QuestLabel(body, "", 17, "a3ded7");
        body.AddChild(table);
        var selection = QuestLabel(body, "", 19, "ffda86");
        selection.Name = "BookSelection";
        selection.CustomMinimumSize = new(0, 68);
        var atlas = new AtlasView { Name = "BookAtlas", Visible = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddChild(atlas);
        var honors = new HBoxContainer { Name = "BookHonors", Visible = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddChild(honors);
        table.ItemSelected += () => selection.Text = table.GetSelected()?.GetText(2) ?? "";
        void Refresh()
        {
            year.Visible = page < 2;
            category.Visible = page == 0;
            note.Visible = table.Visible = selection.Visible = page < 3;
            atlas.Visible = page == 3;
            honors.Visible = page == 4;
            if (page == 4)
            {
                if (honors.GetChildCount() == 0) BuildHonors(honors, book.Honors, text, portrait);
                return;
            }
            if (page == 3)
            {
                atlas.Open(book, text);
                return;
            }
            table.Clear();
            var root = table.CreateItem();
            var chosen = book.Rows.Where(r => page == 2 ? r.Kind == "ruler" :
                (year.Selected <= 0 || r.Year == years[year.Selected - 1]) &&
                (page == 1 ? r.Kind == "war" : r.Kind != "ruler" &&
                    (category.Selected <= 0 || r.Kind == kinds[category.Selected]))).ToArray();
            foreach (var r in chosen)
            {
                var item = table.CreateItem(root);
                item.SetText(0, r.Date > 0 ? text.FormatYearMonth(r.Year, (r.Date - 1) % 12 + 1) : "—");
                item.SetText(1, T(r.Kind));
                item.SetCustomColor(1, new Color(r.Kind is "war" or "fall" ? "ffb599" : "a3ded7"));
                item.SetText(2, r.Text(text));
                item.SetTooltipText(2, r.Text(text));
            }
            selection.Text = chosen.Length == 0 ? T("empty") : chosen[0].Text(text);
            root.GetFirstChild()?.Select(0);
            var r0 = entry.For(text);
            note.Text = text.Format("book.count", chosen.Length) +
                (page == 1 && year.Selected <= 0 ? "     ·     " + text.Format("book.summary",
                    r0.Battles, r0.Wins, r0.Losses, r0.Battles - r0.Wins - r0.Losses) :
                    page == 2 ? "     ·     " + T("terms") : "") +
                (book.Partial ? "     ·     " + T("partial") : "");
        }
        void Tab(int index, string name, string key)
        {
            var b = QuestButton(bar, name, T(key), () => { page = index; Refresh(); });
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.ToggleMode = true;
            b.ButtonGroup = group;
            b.ButtonPressed = index == 0;
        }
        Tab(0, "BookTimeline", "timeline");
        Tab(1, "BookWars", "wars");
        Tab(2, "BookRulers", "rulers");
        Tab(3, "BookMap", "atlas");
        Tab(4, "BookHeroes", "heroes");
        bar.AddChild(year);
        bar.AddChild(category);
        year.ItemSelected += _ => Refresh();
        category.ItemSelected += _ => Refresh();
        Refresh();
    }
}
