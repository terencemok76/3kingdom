using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Persist the actual breakdown. Later balance changes must not rerank completed campaigns.
internal sealed record CampaignMerit(int Version, int Military, int Domestic, int Diplomacy, int Talent,
    int Economy, int Welfare, int History, int Achievement, bool Objectives, bool Partial)
{
    internal int Total => Military + Domestic + Diplomacy + Talent + Economy + Welfare + History + Achievement;
    internal string Grade => GradeFor(Total);
    internal static string GradeFor(int score) => score switch
    {
        >= 9500 => "SSS", >= 9000 => "SS", >= 8000 => "S", >= 7000 => "A",
        >= 6000 => "B", >= 5000 => "C", >= 3000 => "D", _ => "E"
    };
    internal string TitleKey(bool defeat) => defeat && Grade == "SSS" ? "merit.uncrowned" : "merit." + Grade;
    internal bool Valid => Version == 1 && Military is >= 0 and <= 2000 && Domestic is >= 0 and <= 1500 &&
        Diplomacy is >= 0 and <= 1000 && Talent is >= 0 and <= 1000 && Economy is >= 0 and <= 1000 &&
        Welfare is >= 0 and <= 1000 && History is >= 0 and <= 1000 && Achievement is >= 0 and <= 1500;

    private static double Unit(double n) => Math.Clamp(n, 0, 1);
    private static int Points(int max, double fraction) =>
        (int)Math.Round(max * Unit(fraction), MidpointRounding.AwayFromZero);

    internal static CampaignMerit Calculate(WorldState world, CampaignResult result, bool defeat)
    {
        var h = world.History!;
        var player = world.Factions.First(f => f.IsPlayer);
        int id = player.Id;
        var opening = h.Opening?.PlayerId == id ? h.Opening : null;
        var months = h.Months.Where(m => m.PlayerId == id).ToArray();
        var held = months.Where(m => m.Cities > 0).ToArray();
        var measured = held.Where(m => m.Indicators != null).ToArray();
        int map = Math.Max(1, world.Cities.Count);
        int peak = Math.Max(result.PeakCities, held.Select(m => m.Cities).DefaultIfEmpty().Max());
        int initial = opening?.Cities ?? peak;
        double reach = Unit((double)peak / map);
        double growth = Unit((double)(peak - initial) / Math.Max(1, map - initial));
        double challenge = opening == null ? 0 : Unit(1 - (initial - 1) / Math.Max(1, map * .25));

        long deployed = h.QuickCommitted, lost = h.QuickLost;
        foreach (var b in world.BattleReports.Where(b => !b.IncompleteSettlement))
        {
            if (b.AttackerFactionId == id) { deployed += b.AttackerCommittedTroops; lost += b.AttackerLostTroops; }
            else if (b.DefenderFactionId == id) { deployed += b.DefenderCommittedTroops; lost += b.DefenderLostTroops; }
        }
        double rate = (double)(result.WinRate ?? 0) / 100;
        double preservation = deployed > 0 ? Unit(1 - (double)lost / deployed) : rate;
        double evidence = Unit((result.Wins + result.Losses) / 6d);
        int military = Points(2000, evidence * (.60 * rate + .20 * preservation) + .20 * Unit(result.Wins / 12d));

        // Each month has equal weight, independent of city count and campaign length.
        double Average(Func<CampaignSnapshot, double> f) => held.Length == 0 ? 0 : held.Average(f);
        double Measured(Func<CampaignSnapshot, double> f) => measured.Length == 0 ? 0 : measured.Average(f);
        double development = Average(m => Unit((m.Farm + m.Commerce + m.Defense) / (300d * m.Cities)));
        double buildings = Measured(m => Unit(m.Indicators!.Buildings / (7d * m.Cities)));
        int domestic = Points(1500, measured.Length == 0 ? development : .8 * development + .2 * buildings);

        int partners = measured.SelectMany(m => m.Indicators!.Partners)
            .Except(opening?.Indicators?.Partners ?? []).Count();
        int surrendered = world.Factions.Count(f => f.SurrenderedToFactionId == id);
        double credit = measured.Length == 0 ? player.DiplomaticCredit / 100d :
            .5 * (Measured(m => m.Indicators!.Credit) + player.DiplomaticCredit) / 100;
        int diplomacy = Points(1000, .60 * Unit(credit) + .40 * Unit((partners + 2 * surrendered) /
            (double)Math.Clamp(world.Factions.Count - 1, 1, 4)));

        var staff = months.Select(m => m.Indicators).OfType<CampaignIndicators>().Where(i => i.Officers > 0).ToArray();
        int startStaff = opening?.Indicators?.Officers ?? staff.FirstOrDefault()?.Officers ?? 0;
        int bestStaff = staff.Select(i => i.Officers).DefaultIfEmpty(result.Officers).Max();
        double recruitment = Unit((bestStaff - startStaff) / Math.Max(5d, startStaff));
        double loyalty = staff.Length == 0 ? 0 : staff.Average(i => Unit(i.Loyalty / (100d * i.Officers)));
        double training = staff.Length == 0 ? 0 : staff.Average(i => Unit(2d * i.Ranked / i.Officers));
        int talent = Points(1000, .4 * recruitment + .4 * loyalty + .2 * training);

        double reserves = Average(m => .45 * Unit(m.Gold / (2500d * m.Cities)) +
            .55 * Unit(m.Food / Math.Max(3000d * m.Cities, m.Garrison)));
        double resources = Measured(m => Unit(m.Indicators!.Materials / (300d * m.Cities)));
        int economy = Points(1000, measured.Length == 0 ? reserves : .85 * reserves + .15 * resources);
        double support = Average(m => Unit(m.Loyalty / (100d * m.Cities)));
        double population = Average(m => Unit(m.Population / (45000d * m.Cities)));
        double foodSecurity = h.CitySettlements == 0 ? Average(m => m.Food > 0 ? 1 : 0) :
            Unit(1 - (double)h.Shortages / h.CitySettlements);
        double relief = Measured(m => Unit((double)m.Indicators!.Relief / m.Cities));
        int welfare = Points(1000, .55 * support + .25 * population + .2 * Unit(foodSecurity + relief));

        var tasks = world.Quests.Where(q => q.FactionId == id &&
            q.Status is QuestStatus.Completed or QuestStatus.Failed or QuestStatus.Expired or QuestStatus.Abandoned).ToArray();
        var events = world.StoryEvents.Where(e => e.FactionId == id && e.Status != StoryEventStatus.Pending).ToArray();
        bool objectives = world.Mode == CampaignMode.Historical && world.StoryOptions.Missions && tasks.Length > 0;
        bool decisions = world.Mode == CampaignMode.Historical && world.StoryOptions.Decisions && events.Length > 0;
        double expansion = .6 * growth + .4 * reach;
        double quests = objectives ? (double)tasks.Count(q => q.Status == QuestStatus.Completed) / tasks.Length : expansion;
        double choices = decisions ? (double)events.Count(e => e.Status is StoryEventStatus.Accepted or StoryEventStatus.Declined) / events.Length : expansion;
        int history = Points(1000, .5 * expansion + .35 * quests + .15 * choices);
        double survival = Unit((result.ElapsedMonths ?? 0) / 60d);
        int achievement = Points(1500, .6 * (defeat ? 0 : 1) + .2 * reach +
            .1 * challenge * (defeat ? growth : 1) + .1 * (defeat ? survival : 1));

        return new(1, military, domestic, diplomacy, talent, economy, welfare, history, achievement,
            objectives || decisions, opening?.Indicators == null || measured.Length != held.Length);
    }
}
