using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ThreeKingdom.Core;

internal static class FameExport
{
    internal static string Folder(string root) => Path.Combine(root, "exports");

    internal static string Write(string root, bool csv, string content)
    {
        string directory = Folder(root);
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, $"{(csv ? "campaigns" : "chronicle")}-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.{(csv ? "csv" : "md")}");
        string temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, content, new UTF8Encoding(csv));
            File.Move(temp, path);
            return path;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static string[] Values(FameEntry e, LocalizationService text)
    {
        var r = e.For(text);
        string Style(RulingStyle? s) => s.HasValue ? text.T("style." + s) : "";
        string award = (e.Verdict ?? Historian.Assess(e)).Title;
        return [text.T("fame." + e.Group), e.Story(text), r.OpeningRuler, r.Ruler, r.Lineage,
            text.T(e.Defeat ? "fame.loss" : "fame.win"), r.StartDate, r.Date, r.ElapsedMonths.ToString()!,
            r.MonthsInPower.ToString()!, r.PeakCities.ToString(), r.Cities.ToString(), r.Officers.ToString(),
            r.Battles.ToString(), r.Wins.ToString(), r.Losses.ToString(), (r.Battles - r.Wins - r.Losses).ToString(),
            r.Quests.ToString(), e.Score.ToString()!, e.Grade ?? "", Style(e.Style?.Primary), Style(e.Style?.Secondary),
            text.T("historian.title." + award), e.Finished.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz")];
    }

    private static readonly string[] Fields = ["fame.category", "fame.story", "victory.founder", "victory.final",
        "victory.lineage", "fame.outcome", "victory.start", "victory.end", "fame.elapsedMonths", "defeat.months",
        "defeat.peak", "victory.cities", "victory.officers", "victory.battles", "victory.wins", "defeat.losses",
        "victory.undecided", "victory.quests", "fame.score", "fame.grade", "style.title", "fame.secondary",
        "fame.distinction", "fame.date"];

    internal static string Csv(IEnumerable<FameEntry> entries, LocalizationService text)
    {
        static string Cell(string value)
        {
            // Treat custom player and MOD names as literal spreadsheet text.
            if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        var sb = new StringBuilder();
        void Row(IEnumerable<string> values) => sb.AppendJoin(",", values.Select(Cell)).Append("\r\n");
        Row(Fields.Select(text.T).Append(text.T("fame.id")));
        foreach (var entry in entries) Row(Values(entry, text).Append(entry.Id.ToString()));
        return sb.ToString();
    }

    internal static string Markdown(FameEntry entry, CampaignBook book, LocalizationService text)
    {
        var sb = new StringBuilder();
        static string Literal(string value) => value.ReplaceLineEndings(" ").Replace("\\", "\\\\")
            .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
            .Replace("[", "\\[").Replace("*", "\\*").Replace("_", "\\_").Replace("|", "\\|");
        void Heading(string key) => sb.AppendLine().Append("## ").AppendLine(text.T(key)).AppendLine();
        void Item(string line) => sb.Append("- ").AppendLine(Literal(line));
        sb.Append("# ").Append(text.T("fame.history")).Append(" · ").AppendLine(Literal(entry.Story(text))).AppendLine();
        var values = Values(entry, text);
        for (int i = 0; i < Fields.Length; i++)
            Item(text.T(Fields[i]) + " · " + (string.IsNullOrWhiteSpace(values[i]) ? "—" : values[i]));
        Item(text.T("victory.rate") + " · " + (entry.For(text).WinRate is decimal rate ? $"{rate:0.#}%" : "—"));
        Item(text.T("fame.id") + " · " + entry.Id);
        if (entry.Merit is { } m)
        {
            Heading("style.score");
            foreach (var (key, score) in new[] { ("military", m.Military), ("domestic", m.Domestic),
                ("diplomacy", m.Diplomacy), ("talent", m.Talent), ("economy", m.Economy),
                ("welfare", m.Welfare), ("history", m.History), ("achievement", m.Achievement) })
                Item(text.T("merit." + key) + " · " + score);
            if (m.Partial) Item(text.T("merit.partial"));
        }
        Heading("historian.tab");
        sb.AppendLine(Literal(Historian.Commentary(entry, text)));
        foreach (string section in new[] { "timeline", "wars", "rulers" })
        {
            Heading("book." + section);
            if (book.Partial) sb.AppendLine(text.T("book.partial")).AppendLine();
            var rows = book.Rows.Where(r => section switch
            {
                "wars" => r.Kind == "war", "rulers" => r.Kind == "ruler", _ => r.Kind != "ruler"
            }).ToArray();
            if (rows.Length == 0) sb.AppendLine("—");
            foreach (var r in rows)
            {
                string date = r.Date > 0 ? text.FormatYearMonth(r.Year, (r.Date - 1) % 12 + 1) : "—";
                Item($"{date} · {text.T("book." + r.Kind)} · {r.Text(text)}");
            }
        }
        Heading("book.atlas");
        var frames = new AtlasPlayback(book.Timeline).Frames;
        if (frames.Length == 0) sb.AppendLine(text.T("atlas.empty"));
        foreach (var frame in frames)
        {
            int stamp = frame.Snapshot.Month - 1;
            Item(text.FormatYearMonth(stamp / 12, stamp % 12 + 1) + (frame.Opening ? " " + text.T("atlas.opening") : "") +
                $" · {text.T("atlas.cities")} {frame.Count(frame.Snapshot.PlayerId)} · {text.T("atlas.realms")} {frame.Realms} · {text.T("atlas.neutral")} {frame.Count(0)}");
        }
        Heading("book.heroes");
        if (book.Honors?.Top is not { Length: > 0 } top)
            sb.AppendLine(text.T(book.Honors == null ? "honor.legacy" : "honor.none"));
        else
        {
            if (book.Honors.Partial) sb.AppendLine(text.T("honor.partial")).AppendLine();
            foreach (var o in top.OfType<Honoree>())
            {
                Item($"{(text.IsTraditionalChinese ? o.Zh : o.En)} · {text.T("honor.total")} {o.Total} · {text.T("honor.battle")} {o.BattleScore} · {text.T("honor.civil")} {o.CivilScore} · {text.T("honor.strategy")} {o.StrategyScore}");
                if (o.Field is { } field && o.Service is { } service)
                {
                    sb.Append("  - ").AppendLine(text.Format("honor.field", field.Battles, field.Losses) + " · " +
                        text.Format("honor.feats", field.Routs, field.Joint, field.Duels, field.Gate));
                    sb.Append("  - ").AppendLine(text.Format("honor.quick", service.Quick, service.QuickWon) + " · " +
                        text.Format("honor.affairs", service.Affairs) + " · " +
                        text.Format("honor.xp", service.Searches, service.Diplomacy, service.Spy));
                }
            }
        }
        Heading("fame.dialogue");
        if (book.Replay is { Valid: true } replay)
            foreach (var line in replay.Scene(entry.Defeat, text.IsTraditionalChinese).Lines)
                Item(line.Speaker + " · " + line.Text);
        else sb.AppendLine(text.T("book.noReplay"));
        return sb.ToString();
    }
}
