using System;
using System.Collections.Generic;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static Action<List<FameEntry>> BuildStatistics(VBoxContainer body, LocalizationService text,
        Action<FameEntry> view)
    {
        const string gold = "ffda86", pale = "ede6d6", teal = "91dcd0";
        string T(string key) => text.T("fame." + key);
        body.AddThemeConstantOverride("separation", 15);
        Label Caption(Control parent, string name, string value, int size, string color)
        {
            var label = new Label { Name = name, Text = value, ClipText = true,
                VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color(color));
            parent.AddChild(label);
            return label;
        }
        var metrics = new HBoxContainer();
        metrics.AddThemeConstantOverride("separation", 18);
        body.AddChild(metrics);
        VBoxContainer Tile(Control parent)
        {
            var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var box = new StyleBoxFlat { BgColor = new Color("24242c"), BorderColor = new Color("62563f") };
            box.SetBorderWidthAll(1);
            box.SetContentMarginAll(15);
            panel.AddThemeStyleboxOverride("panel", box);
            parent.AddChild(panel);
            var tile = new VBoxContainer();
            panel.AddChild(tile);
            return tile;
        }
        Label Metric(string key, string color)
        {
            var tile = Tile(metrics);
            Caption(tile, "Title", T(key), 18, pale);
            return Caption(tile, "Stat_" + key, "", 32, color);
        }
        var total = Metric("total", pale);
        var won = Metric("won", gold);
        var lost = Metric("lost", "efa48c");
        var rate = Metric("rate", teal);
        Caption(body, "RecordsHeading", T("records"), 23, gold);
        string Months(int? n) => n == 1 ? T("one") : text.Format("fame.months", n ?? 0);
        Action<FameEntry?> Record(string key, Func<FameEntry, string> format, string hint)
        {
            var row = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 14);
            body.AddChild(row);
            Label Fixed(string name, string value, int width, string color)
            {
                var label = Caption(row, name, value, 20, color);
                label.CustomMinimumSize = new(width, 0);
                label.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
                label.TooltipText = hint;
                return label;
            }
            Fixed("Record", T(key), 220, pale);
            var score = Fixed("Best_" + key, "", 205, gold);
            var detail = Caption(row, "Context", "", 19, pale);
            var button = new Button { Name = "View_" + key, Text = T("view"),
                CustomMinimumSize = new(180, 42), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            ApplyButtonTheme(button);
            row.AddChild(button);
            FameEntry? target = null;
            button.Pressed += () => { if (target != null) view(target); };
            return e =>
            {
                target = e;
                button.Disabled = e == null;
                score.Text = e == null ? "—" : format(e);
                detail.Text = detail.TooltipText = e == null ? "" :
                    $"{e.For(text).OpeningRuler}    ·    {e.Story(text)}    ·    {T(e.Defeat ? "loss" : "win")}    ·    {e.Finished.ToLocalTime():yyyy-MM-dd}";
            };
        }
        var fastest = Record("fastest", e => Months(e.Zh.ElapsedMonths), T("fastHint"));
        var longest = Record("longest", e => Months(e.Zh.MonthsInPower), T("longHint"));
        var best = Record("best", e => $"{e.Score:N0}    {e.Grade}", T("best"));
        var preferences = new HBoxContainer();
        preferences.AddThemeConstantOverride("separation", 18);
        body.AddChild(preferences);
        Action<FamePreference> Preference(string key)
        {
            var tile = Tile(preferences);
            Caption(tile, "Title", T(key), 17, pale);
            var name = Caption(tile, "Most_" + key, "", 22, teal);
            var count = Caption(tile, "Frequency", "", 16, pale);
            return p =>
            {
                name.Text = p.Names.Length == 0 ? "—" : p.Names[0];
                name.TooltipText = count.TooltipText = string.Join(" · ", p.Names);
                count.Text = p.Count == 0 ? "" : text.Format("fame.frequency", p.Count) +
                    (p.Names.Length > 1 ? "    ·    " + text.Format("fame.tied", p.Names.Length - 1) : "");
            };
        }
        var ruler = Preference("favorite");
        var scenario = Preference("preferred");
        var style = Preference("common");
        Caption(body, "Scope", T("scope"), 16, "c4b393");
        return rows =>
        {
            var s = FameStatistics.Calculate(rows, text);
            total.Text = s.Total.ToString();
            won.Text = s.Victories.ToString();
            lost.Text = s.Defeats.ToString();
            rate.Text = s.Rate is decimal percent ? $"{percent:0.#}%" : "—";
            fastest(s.Fastest);
            longest(s.Longest);
            best(s.Highest);
            ruler(s.Ruler);
            scenario(s.Scenario);
            style(s.Style);
        };
    }
}
