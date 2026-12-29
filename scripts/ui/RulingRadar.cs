using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal static class RulingRadar
{
    private static readonly string[] Axes = ["military", "domestic", "diplomacy", "talent", "economy", "welfare", "strategy"];

    internal static VBoxContainer Build(LocalizationService text, StyleReport? report)
    {
        string T(string key) => text.T("style." + key);
        var body = new VBoxContainer { Name = "StyleProfile", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);
        Label Caption(string name, string value, int size, string color)
        {
            var label = new Label { Name = name, Text = value, HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color(color));
            body.AddChild(label);
            return label;
        }
        int total = report?.Total ?? 0;
        var counts = report?.Axes ?? new int[7];
        int ceiling = total == 0 ? 100 : 10 * (int)Math.Ceiling(10d * counts.Max() / total);
        Caption("StylePrimary", report?.Primary is { } primary ? text.Format("style.primary", T(primary.ToString())) :
            total == 0 ? T("empty") : T("few"), 25, "ffda86");
        if (report?.Primary != null)
            Caption("StyleSecondary", text.Format("style.secondary", report.Secondary is { } secondary ?
                T(secondary.ToString()) : "—"), 19, "e6dcc9");
        var chart = new Control { Name = "StyleRadar", CustomMinimumSize = new(0, 350),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddChild(chart);
        var dirs = Enumerable.Range(0, 7).Select(i => Vector2.Up.Rotated(Mathf.Tau * i / 7)).ToArray();
        var values = new float[7];
        var labels = new Label[7];
        for (int i = 0; i < 7; i++)
        {
            double share = total > 0 ? 100d * counts[i] / total : 0;
            values[i] = (float)(share / ceiling);
            var label = new Label { Name = "Axis_" + Axes[i], HorizontalAlignment = HorizontalAlignment.Center,
                Text = T("axis." + Axes[i]) + "\n" + (total > 0 ? $"{share:0.#}%" : "—"),
                TooltipText = text.Format("style.count", counts[i]), MouseFilter = Control.MouseFilterEnum.Stop };
            label.AddThemeFontSizeOverride("font_size", 17);
            label.AddThemeColorOverride("font_color", new Color(counts[i] > 0 ? "f4e3bf" : "bcb8b0"));
            labels[i] = label;
            chart.AddChild(label);
        }
        void Layout()
        {
            var center = chart.Size / 2;
            for (int i = 0; i < 7; i++)
            {
                var size = labels[i].GetCombinedMinimumSize();
                labels[i].Size = size;
                var pos = center + dirs[i] * 151 - size / 2;
                // Keep wide translations clear of the two lateral vertices.
                if (i == 2) pos.X = Math.Max(pos.X, center.X + 122);
                if (i == 5) pos.X = Math.Min(pos.X, center.X - 122 - size.X);
                labels[i].Position = pos.Clamp(Vector2.Zero, (chart.Size - size).Max(Vector2.Zero));
            }
            chart.QueueRedraw();
        }
        chart.Resized += Layout;
        chart.Draw += () =>
        {
            var center = chart.Size / 2;
            const float radius = 112;
            var edge = new Color("ac935f");
            var grid = new Color("62616a");
            var line = new Color("6dd6cd");
            for (int i = 0; i < 7; i++)
            {
                int j = (i + 1) % 7;
                var a = dirs[i] * radius;
                var b = dirs[j] * radius;
                chart.DrawLine(center, center + a, grid, 1, true);
                for (int tick = 1; tick <= 4; tick++)
                    chart.DrawLine(center + a * (tick / 4f), center + b * (tick / 4f), tick == 4 ? edge : grid, 1, true);
            }
            if (total == 0) return;
            var points = dirs.Select((v, i) => center + v * radius * values[i]).ToArray();
            for (int i = 0; i < 7; i++)
            {
                int j = (i + 1) % 7;
                if (values[i] > 0 && values[j] > 0)
                    chart.DrawColoredPolygon([center, points[i], points[j]], new Color("399e9677"));
                if (values[i] > 0 || values[j] > 0) chart.DrawLine(points[i], points[j], line, 2, true);
                if (values[i] > 0) chart.DrawCircle(points[i], 4, new Color("ffda86"));
            }
        };
        Caption("StyleScale", text.Format("style.scale", total, ceiling), 16, "a3ded7");
        Caption("StyleNote", total == 0 ? T("noData") : report!.Decisions.Partial ? T("partial") : T("note"), 16, "d8c499");
        return body;
    }
}
