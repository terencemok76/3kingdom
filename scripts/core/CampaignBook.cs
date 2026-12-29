using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record BookRow(int Date, string Kind, string Zh, string En)
{
    internal int Year => Date > 0 ? (Date - 1) / 12 : 0;
    internal string Text(LocalizationService text) => text.IsTraditionalChinese ? Zh : En;
}

// Freeze names and story titles in both languages before the scenario or MOD is unloaded.
internal sealed record CampaignBook(BookRow[] Rows, bool Partial, BookAtlas? Atlas = null,
    CampaignHonors? Honors = null, EndingReplay? Replay = null)
{
    // The archive already stores these snapshots under History.
    [System.Text.Json.Serialization.JsonIgnore]
    public CampaignHistory? Timeline { get; init; }
    internal static CampaignBook Build(FameEntry entry, CampaignHistory? history, LocalizationService text,
        WorldState? world = null, UnificationEnding? ending = null)
    {
        var rows = new List<BookRow>();
        var h = history ?? new CampaignHistory();
        var side = world?.Factions.FirstOrDefault(f => f.IsPlayer);
        int id = side?.Id ?? h.Opening?.PlayerId ?? h.Months.FirstOrDefault()?.PlayerId ?? 0;
        var opening = h.Opening;
        int end = world != null ? world.Year * 12 + world.Month : h.Months.LastOrDefault()?.Month ?? 0;
        bool partial = world == null || h.InitialTotals == null;
        void Add(int date, string kind, Func<GameLanguage, string> line) =>
            rows.Add(new(date, kind, line(GameLanguage.TraditionalChinese), line(GameLanguage.English)));
        string T(GameLanguage l, string key, params object[] args) => text.FormatForLanguage(l, "book." + key, args);
        string Date(GameLanguage l, int date) => date <= 0 ? "—" :
            text.FormatForLanguage(l, "fmt.year_month", (date - 1) / 12, (date - 1) % 12 + 1);
        string Officer(GameLanguage l, int ruler)
        {
            if (world?.GetOfficer(ruler) is { } o) return text.GetOfficerName(o, l);
            if (ruler <= 0) return "—";
            if (ruler == opening?.RulerId) return Result(l).OpeningRuler;
            if (ruler == h.Months.LastOrDefault()?.RulerId) return Result(l).Ruler;
            return "#" + ruler;
        }
        string City(GameLanguage l, int city) => world?.GetCity(city) is { } c ?
            (l == GameLanguage.English ? c.NameEn : c.NameZhHant) switch
            { { Length: > 0 } name => name, _ => c.Name } : city > 0 ? "#" + city : "—";
        string Realm(GameLanguage l, int faction, int ruler) => faction <= 0 ? text.TForLanguage(l, "ui.neutral") :
            ruler > 0 ? Officer(l, ruler) : T(l, "side", faction);
        string Title(GameLanguage l, string prefix, string key)
        {
            string value = text.TForLanguage(l, prefix + key);
            return value == prefix + key ? key : value;
        }
        CampaignResult Result(GameLanguage l) => l == GameLanguage.English ? entry.En : entry.Zh;
        if (opening != null)
            Add(opening.Month, "realm", l => T(l, "start", Result(l).OpeningRuler, opening.Cities));
        var prior = opening;
        foreach (var m in h.Months.Where(m => m.PlayerId == id))
        {
            if (prior != null)
            {
                foreach (var (city, owner) in m.CityOwners)
                    if (prior.CityOwners.TryGetValue(city, out int before) && owner != before && (owner == id || before == id))
                        Add(m.Month, "land", l => T(l, owner == id ? "gain" : "lose", City(l, city), m.Cities));
                foreach (int lost in prior.CityOwners.Values.Except(m.CityOwners.Values).Where(v => v > 0 && v != id))
                    if (!h.Falls.Any(f => f.Side == lost && f.Date >= prior.Month && f.Date <= m.Month))
                        Add(m.Month, "fall", l => T(l, "landless", Realm(l, lost, 0)));
            }
            prior = m;
        }
        foreach (var f in h.Falls)
            Add(f.Date, "fall", l => T(l, f.SurrenderTo > 0 ? "surrender" : "destroy",
                Realm(l, f.Side, f.Ruler), Realm(l, f.SurrenderTo, 0)));
        if (world != null)
        {
            foreach (var story in world.Stories.Where(s => s.ViewerFactionId == id && s.Seen))
                Add(story.Year * 12 + story.Month, "event", l => Title(l, "chapter.", story.SceneId));
            foreach (var e in world.StoryEvents.Where(e => e.FactionId == id &&
                         e.Status is StoryEventStatus.Accepted or StoryEventStatus.Declined))
                Add(e.Year * 12 + e.Month, "event", l => T(l, e.Status == StoryEventStatus.Accepted ?
                    "accepted" : "declined", Title(l, "story.", e.EventId), Officer(l, e.RulerId)));
        }
        foreach (var q in h.Missions)
            Add(q.Date, "event", l => T(l, "task", Officer(l, q.Ruler), Title(l, "quest.", q.Id)));

        void War(int date, int source, int target, int a, int d, int ar, int dr, int winner,
            int al, int dl, string mode, int days)
        {
            bool attack = a == id;
            Add(date, "war", l => T(l, "battle", T(l, winner <= 0 ? "draw" : winner == id ? "win" : "loss"),
                T(l, mode, days), City(l, source), City(l, target), Realm(l, a, ar), Realm(l, d, dr),
                attack ? al : dl, attack ? dl : al));
        }
        // Consume each log only up to the handover. Date sorting alone would place the
        // successor's battles before a change of ruler in the same month.
        int quickIndex = 0, reportIndex = 0;
        void AddWars(int quickCount, int reportCount)
        {
            while (quickIndex < quickCount && quickIndex < h.QuickBattles.Count)
            {
                var q = h.QuickBattles[quickIndex++];
                War(q.Date, q.Source, q.Target, q.Attacker, q.Defender, q.AttackerRuler, q.DefenderRuler,
                    q.AttackerWon ? q.Attacker : q.Defender, q.AttackerLoss, q.DefenderLoss, "quick", 0);
            }
            while (world != null && reportIndex < reportCount && reportIndex < world.BattleReports.Count)
            {
                var b = world.BattleReports[reportIndex++];
                if (b.IncompleteSettlement || b.AttackerFactionId != id && b.DefenderFactionId != id) continue;
                War(b.Year > 0 && b.Month is >= 1 and <= 12 ? b.Year * 12 + b.Month : 0,
                    b.SourceCityId, b.TargetCityId, b.AttackerFactionId, b.DefenderFactionId,
                    b.RulersAtSettlement.GetValueOrDefault(b.AttackerFactionId, b.AttackerRulerOfficerId),
                    b.RulersAtSettlement.GetValueOrDefault(b.DefenderFactionId), b.WinnerFactionId,
                    b.AttackerLostTroops, b.DefenderLostTroops, b.BattleDays > 0 ? "days" : "field", b.BattleDays);
            }
        }

        var changes = h.Changes.ToList();
        // Earlier saves can establish a change of ruler, but not the reason or exact within-month totals.
        if (opening != null)
        {
            int prev = opening.RulerId;
            foreach (var m in h.Months.Where(m => m.PlayerId == id && m.RulerId > 0))
            {
                if (h.Changes.Count > 0 && m.Month >= h.Changes[0].Date) break;
                if (prev > 0 && prev != m.RulerId)
                {
                    partial = true;
                    changes.Add(new(m.Month, prev, m.RulerId, "unknown", new(m.Cities, 0, 0, 0, 0, 0)));
                }
                prev = m.RulerId;
            }
        }
        var baseline = h.InitialTotals;
        int since = opening?.Month ?? 0;
        int current = opening?.RulerId ?? changes.FirstOrDefault()?.From ?? side?.LastRulerId ?? 0;
        void Reign(int until, string cause, ReignTotals? totals, bool final)
        {
            Add(since, "ruler", l =>
            {
                string name = final ? Result(l).Ruler : current == opening?.RulerId ?
                    Result(l).OpeningRuler : Officer(l, current);
                string line = T(l, "term", name, Date(l, since), Date(l, until), T(l, cause));
                if (baseline == null || totals == null) return cause == "unknown" ? line : line + "  ·  " + T(l, "unknown");
                return line + "  ·  " + T(l, "merit", baseline.Cities, totals.Cities, totals.Wins - baseline.Wins,
                    totals.Losses - baseline.Losses, totals.Undecided - baseline.Undecided,
                    totals.Tasks - baseline.Tasks, totals.Prestige - baseline.Prestige);
            });
        }
        foreach (var c in changes.OrderBy(c => c.Date))
        {
            AddWars(c.QuickCount, c.ReportCount);
            if (current != c.From) { baseline = null; since = 0; partial = true; }
            current = c.From;
            Reign(c.Date, c.Cause, c.Cause == "unknown" ? null : c.Totals, false);
            Add(c.Date, "crown", l => T(l, "transfer", Officer(l, c.From), Officer(l, c.To), T(l, c.Cause)));
            current = c.To;
            since = c.Date;
            baseline = c.Cause == "unknown" ? null : c.Totals;
        }
        AddWars(h.QuickBattles.Count, world?.BattleReports.Count ?? 0);
        int missing = entry.Zh.Battles - rows.Count(r => r.Kind == "war");
        if (missing > 0)
        {
            partial = true;
            Add(0, "war", l => T(l, "missing", missing));
        }
        string outcome = entry.Defeat ? "defeat" : "unity";
        if (entry.Zh.RulerCount > changes.Count + 1)
        {
            partial = true;
            Add(0, "ruler", l => Result(l).Lineage + "  ·  " + T(l, "unknown"));
            since = 0;
            baseline = null;
        }
        Reign(end, outcome, world != null && side != null ? ReignTotals.Capture(world, side) : null, true);
        Add(end, "realm", l => T(l, outcome) + "  ·  " + Result(l).Ruler);
        return new(rows.OrderBy(r => r.Date == 0 ? int.MaxValue : r.Date).ToArray(), partial,
            world == null ? null : BookAtlas.Capture(world, h),
            world == null ? null : CampaignHonors.Capture(world, id, h),
            world == null || side == null || ending == null ? null :
                EndingReplay.Capture(world, side, entry.Defeat, text, ending.Scene)) { Timeline = history };
    }
}
