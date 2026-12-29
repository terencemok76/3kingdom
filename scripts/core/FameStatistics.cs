using System;
using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Core;

internal sealed record FamePreference(string[] Names, int Count);

internal sealed record FameStatistics(int Total, int Victories, FameEntry? Fastest, FameEntry? Longest,
    FameEntry? Highest, FamePreference Ruler, FamePreference Scenario, FamePreference Style)
{
    internal int Defeats => Total - Victories;
    internal decimal? Rate => Total == 0 ? null : 100m * Victories / Total;

    internal static FameStatistics Calculate(IEnumerable<FameEntry> filtered, LocalizationService text)
    {
        // Stable ties regardless of the selected leaderboard sort.
        var rows = filtered.OrderByDescending(e => e.Finished).ThenBy(e => e.Id).DistinctBy(e => e.Id).ToArray();
        FamePreference Frequent(Func<FameEntry, string?> label)
        {
            var groups = rows.Select(label).Where(s => !string.IsNullOrWhiteSpace(s) && s != "—")
                .GroupBy(s => s!, StringComparer.OrdinalIgnoreCase).ToArray();
            int best = groups.Select(g => g.Count()).DefaultIfEmpty().Max();
            return new(groups.Where(g => g.Count() == best).Select(g => g.Key).ToArray(), best);
        }
        var timed = rows.Where(e => e.Zh.ElapsedMonths >= 0).ToArray();
        return new(rows.Length, rows.Count(e => !e.Defeat),
            timed.Where(e => !e.Defeat).OrderBy(e => e.Zh.ElapsedMonths).FirstOrDefault(),
            timed.OrderByDescending(e => e.Zh.MonthsInPower).FirstOrDefault(),
            rows.Where(e => e.Score.HasValue).OrderByDescending(e => e.Score).FirstOrDefault(),
            Frequent(e => e.For(text).OpeningRuler), Frequent(e => e.Story(text)),
            Frequent(e => e.Style?.Primary is { } style ? text.T("style." + style) : null));
    }
}
