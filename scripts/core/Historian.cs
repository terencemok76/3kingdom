using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Archive the award, not translated prose. Old entries can still use their verified totals.
internal sealed record Historian(string Title)
{
    internal static Historian Assess(FameEntry entry, CampaignHistory? history = null, bool unresolved = false)
    {
        var r = entry.Zh;
        var m = entry.Merit;
        bool victory = !entry.Defeat;
        if (victory && !unresolved && r.Battles == 0 && r.ElapsedMonths > 0 && history?.Opening is { Cities: > 0 } start &&
            r.Cities > start.Cities && history.QuickCommitted == 0)
            return new("peace");
        if (!victory && r.PeakCities == 1 && r.ElapsedMonths >= 12 && r.Wins > 0 &&
            history?.Opening is { Cities: 1 } opening && HeldCity(history, opening))
            return new("fortress");
        if (victory && m is { Partial: false, Welfare: >= 850, Diplomacy: >= 800 }) return new("hearts");
        if (r.Wins >= 20 && r.WinRate >= 80) return new("general");
        bool Favours(RulingStyle style) => entry.Style?.Primary == style || entry.Style?.Secondary == style;
        if (m is { Partial: false, Welfare: >= 800 } && Favours(RulingStyle.Benevolence) &&
            entry.Style!.Decisions.Benevolence >= 5)
            return new("people");
        if (m is { Partial: false, Talent: >= 800 } && Favours(RulingStyle.Talent) &&
            entry.Style!.Decisions.Talent >= 5)
            return new("talent");
        if (m is { Partial: false, Economy: >= 850, Domestic: >= 1050 }) return new("prosperity");
        if (r.Quests >= 10) return new("pledge");
        if (victory && r.RulerCount >= 2) return new("legacy");
        return new("none");
    }

    private static bool HeldCity(CampaignHistory history, CampaignSnapshot opening)
    {
        int city = opening.CityOwners.FirstOrDefault(p => p.Value == opening.PlayerId).Key;
        int streak = 0, last = opening.Month - 1;
        foreach (var month in history.Months)
        {
            if (month.Month != last + 1) streak = 0;
            last = month.Month;
            if (month.Cities == 1 && month.PlayerId == opening.PlayerId &&
                month.CityOwners.TryGetValue(city, out int owner) && owner == opening.PlayerId)
            {
                if (++streak >= 12) return true;
            }
            else streak = 0;
        }
        return false;
    }

    internal static string Commentary(FameEntry entry, LocalizationService text)
    {
        var r = entry.For(text);
        string F(string key, params object[] args) => text.Format("historian." + key, args);
        string opening = F(entry.Defeat ? "fall" : "unity", r.Date, r.Ruler);
        string preference = entry.Style?.Primary is { } style ? F("way." + style) : "";
        int undecided = r.Battles - r.Wins - r.Losses;
        string evidence = r.Battles > 0 ? F(undecided > 0 ? "open" : "battles", r.Battles, r.Wins, r.Losses, undecided) :
            r.Quests > 0 ? F("quests", r.Quests) : F("domain", r.PeakCities);
        string close = entry.Defeat
            ? F(r.Wins > 0 ? "resist" : "lament")
            : F(r.RulerCount > 1 ? "heirs" : "rebuild");
        return string.Join(text.IsTraditionalChinese ? "" : " ",
            new[] { opening, preference, evidence, close }.Where(s => s.Length > 0));
    }
}
