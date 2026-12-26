using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CourtOfficeRules
{
    internal sealed record Office(int Favor, int Merit, int Grain, int Tax, int Cities = 1);
    internal static readonly Office[] Ladder =
    {
        new(0, 0, 0, 0), new(10, 12, 100, 1), new(20, 25, 200, 2),
        new(30, 45, 400, 3), new(40, 70, 450, 4), new(50, 100, 500, 5),
        new(60, 140, 550, 6), new(70, 190, 600, 7, 3), new(80, 250, 700, 8, 3),
        new(90, 330, 800, 9, 5), new(100, 450, 1000, 10, 8)
    };
    internal sealed record Title(int Merit, int Prestige, int Treaty);
    internal static readonly Title[] Titles =
    {
        new(0, 0, 0), new(50, 5, 1), new(100, 10, 2), new(180, 15, 3),
        new(300, 20, 4), new(500, 25, 5)
    };

    internal static void UpgradeFourRanks(ImperialCourtData court)
    {
        foreach (var (id, s) in court.Standings.ToArray())
            if (s.Rank == 4) court.Standings[id] = s with { Rank = 7 };
    }

    internal static int TreatyBonus(WorldState world, int id, DiplomacyActionType action)
    {
        if (action is not (DiplomacyActionType.Alliance or DiplomacyActionType.Truce)) return 0;
        int title = world.ImperialCourt?.Standings.TryGetValue(id, out var s) == true &&
            s.Title > 0 && s.Title < Titles.Length ? Titles[s.Title].Treaty : 0;
        return title + (CourtProtection.IsProtector(world, id) ? 5 : 0);
    }

    internal static int RequiredFavor(WorldState world, int id, Office office) =>
        System.Math.Max(0, office.Favor - (CourtProtection.IsProtector(world, id) ? 5 : 0));

    internal static int TaxBonus(WorldState world, int factionId) =>
        world.ImperialCourt?.Standings.TryGetValue(factionId, out var s) == true &&
        s.Rank > 0 && s.Rank < Ladder.Length ? Ladder[s.Rank].Tax : 0;

    private static int Interval(bool title) => title ? 6 : 3;

    internal static (int Year, int Month) NextReview(WorldState world, bool title)
    {
        int month = (world.Month - 1) / Interval(title) * Interval(title) + Interval(title) + 1;
        return month > 12 ? (world.Year + 1, 1) : (world.Year, month);
    }

    internal static CityData? RewardCity(WorldState world, FactionData faction)
    {
        if (world.ImperialCourt is not { Emperor: not null } court || world.GetCity(court.SeatCityId) == null ||
            world.GetPendingSuccession(faction.Id) != null ||
            world.GetOfficer(faction.RulerOfficerId) is not { CaptiveFactionId: <= 0 } ruler ||
            !faction.OfficerIds.Contains(ruler.Id) || !ruler.IsAliveIn(world.Year)) return null;
        // A campaigning ruler may have no current friendly city.
        return world.Cities.Where(c => c.OwnerFactionId == faction.Id)
            .OrderByDescending(c => c.Id == ruler.CityId).ThenBy(c => c.Id).FirstOrDefault();
    }

    internal static bool Qualified(WorldState world, int id, CourtStanding s, bool title)
    {
        if (title) return s.Title >= 0 && s.Title + 1 < Titles.Length && s.Merit >= Titles[s.Title + 1].Merit;
        if (s.Rank < 0 || s.Rank >= Ladder.Length - 1) return false;
        var next = Ladder[s.Rank + 1];
        return s.Favor >= RequiredFavor(world, id, next) && s.Merit >= next.Merit &&
            world.Cities.Count(c => c.OwnerFactionId == id) >= next.Cities;
    }

    internal static void Settle(WorldState world)
    {
        int period = world.Year * 12 + world.Month;
        if ((world.Month - 1) % Interval(false) != 0 || world.ImperialCourt is not { } court ||
            court.LastReviewPeriod >= period) return;
        court.LastReviewPeriod = period;
        bool reviewTitles = (world.Month - 1) % Interval(true) == 0;
        var grants = new System.Collections.Generic.List<(int Id, int Ruler, CityData City, CourtStanding Standing, int Rank, int Title)>();
        foreach (var faction in world.Factions)
        {
            int id = faction.Id;
            if (!court.Standings.TryGetValue(id, out var s)) continue;
            int rank = Qualified(world, id, s, false) ? s.Rank + 1 : 0;
            int title = reviewTitles && Qualified(world, id, s, true) ? s.Title + 1 : 0;
            if ((rank == 0 && title == 0) || RewardCity(world, faction) is not { } city) continue;
            grants.Add((id, faction.RulerOfficerId, city, s, rank, title));
        }
        // Scale simultaneous awards against the same balance. Rounding stays in the court granary.
        int requested = grants.Sum(g => Ladder[g.Rank].Grain);
        int available = System.Math.Min(requested, court.Granary);
        foreach (var (id, ruler, city, s, rank, title) in grants)
        {
            int grain = requested == 0 ? 0 : (int)((long)Ladder[rank].Grain * available / requested);
            court.Granary -= grain;
            city.Food += grain;
            if (title > 0)
            {
                court.TitlePrestigeByRuler.TryGetValue(ruler, out int earned);
                court.TitlePrestigeByRuler[ruler] = earned + Titles[title].Prestige;
            }
            court.Standings[id] = s with
            {
                Rank = rank > 0 ? rank : s.Rank, Title = title > 0 ? title : s.Title,
                LastAward = new(world.Year, world.Month, ruler, city.Id, rank, title, grain)
            };
        }
    }

    internal static CourtAward? ThisMonth(WorldState world, int id) =>
        ImperialCourtRules.Standing(world, id)?.LastAward is { } award &&
        award.Year == world.Year && award.Month == world.Month ? award : null;

    internal static string Outcome(WorldState world, LocalizationService t, CourtAward award)
    {
        var name = world.GetOfficer(award.RulerId) is { } ruler ? t.GetOfficerName(ruler) : t.T("ui.unknown");
        var city = world.GetCity(award.CityId) is { } source ? t.GetCityName(source) : t.T("ui.unknown");
        var office = Ladder[award.Rank];
        var title = Titles[award.Title];
        if (award.Rank > 0 && award.Title > 0)
            return t.Format("office.both", name, t.T("office.rank" + award.Rank), t.T("office.title" + award.Title),
                city, award.GrainPaid ?? office.Grain, title.Prestige, office.Tax, title.Treaty);
        if (award.Title > 0)
            return t.Format("office.ennobled", name, t.T("office.title" + award.Title), title.Prestige, title.Treaty);
        return t.Format("office.granted", name, t.T("office.rank" + award.Rank), city, award.GrainPaid ?? office.Grain, office.Tax);
    }
}
