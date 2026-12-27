using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class Governance
{
    internal enum Rating { Pending, Excellent, Steady, Review }

    internal static Rating Assess(GovernorRecord row) => row.Months.Count < 3 ? Rating.Pending :
        row.Productive.Count * 4 >= row.Months.Count * 3 ? Rating.Excellent :
        row.Productive.Count * 2 >= row.Months.Count ? Rating.Steady : Rating.Review;

    internal static OfficerData? Governor(WorldState w, CityData c) =>
        c.OfficerIds.Select(w.GetOfficer).FirstOrDefault(o => o != null && o.CityId == c.Id &&
            o.IsAliveIn(w.Year) && o.CaptiveFactionId <= 0 && o.JailedCityId <= 0 &&
            OfficerAppointmentRules.HasAppointment(o, OfficerAppointmentRules.Governor));

    internal static GoalReview? Goal(WorldState w, FactionData f)
    {
        if (f.LastAnnualPlan is not { } p || p.Year != w.Year) return null;
        if (p.CityId == AnnualCouncil.Nationwide)
        {
            var cities = w.Cities.Where(c => c.OwnerFactionId == f.Id).ToArray();
            return new(p, AnnualCouncil.NationalValue(cities, p.Domestic), cities.Length == 0,
                f.DomesticPolicy != p.Domestic, cities.All(c => c.PrefectAuthorizationType == PrefectAuthorizationType.Full),
                cities.All(c => Governor(w, c) != null), cities.Any(c => c.Food < 1800),
                cities.Any(c => c.Gold < CityDevelopmentDirectionRules.DevelopmentReserve),
                p.Domestic == DomesticPolicy.Defense && cities.Any(c => c.Stone < 2),
                p.Domestic == DomesticPolicy.Expansion && cities.Any(c => c.Loyalty <= StabilityForecast.LoyaltyGoal));
        }
        var city = w.GetCity(p.CityId);
        bool lost = city == null || city.OwnerFactionId != f.Id;
        if (lost || city == null) return new(p, 0, true, false, false, false, false, false, false, false);
        return new(p, AnnualCouncil.Value(city, p.Domestic), false, f.DomesticPolicy != p.Domestic,
            city.PrefectAuthorizationType == PrefectAuthorizationType.Full, Governor(w, city) != null,
            city.Food < 1800, city.Gold < CityDevelopmentDirectionRules.DevelopmentReserve,
            p.Domestic == DomesticPolicy.Defense && city.Stone < 2,
            p.Domestic == DomesticPolicy.Expansion && city.Loyalty <= StabilityForecast.LoyaltyGoal);
    }

    internal static int Percent(GoalReview goal)
    {
        if (goal.Lost) return 0;
        var p = goal.Plan;
        if (goal.Value >= p.Target) return 100;
        if (p.Target <= p.Baseline) return 0;
        return (int)Math.Clamp(100L * (goal.Value - p.Baseline) / (p.Target - p.Baseline), 0, 99);
    }

    internal static GovernorRecord? Record(WorldState w, int factionId, int cityId, int officerId)
    {
        if (officerId <= 0 || w.GetFaction(factionId) is not { IsPlayer: true } f) return null;
        if (f.Governance?.Year != w.Year) f.Governance = new() { Year = w.Year };
        var rows = f.Governance.Records;
        var row = rows.FirstOrDefault(r => r.CityId == cityId && r.OfficerId == officerId);
        if (row == null) rows.Add(row = new() { CityId = cityId, OfficerId = officerId });
        if (!row.Months.Contains(w.Month)) row.Months.Add(w.Month);
        return row;
    }

    internal static GovernorRecord? Local(WorldState w, CityData c) =>
        Record(w, c.OwnerFactionId, c.Id, Governor(w, c)?.Id ?? 0);

    internal static void Produced(GovernorRecord row, int month)
    {
        if (!row.Productive.Contains(month)) row.Productive.Add(month);
    }

    internal static void Observe(WorldState w, CityData c, (string Zh, string En) block)
    {
        if (c.PrefectAuthorizationType == PrefectAuthorizationType.None || Local(w, c) is not { } row) return;
        if (string.IsNullOrEmpty(block.Zh) || row.Blocked.Contains(w.Month)) return;
        row.Blocked.Add(w.Month);
        row.LastBlockZh = block.Zh;
        row.LastBlockEn = block.En;
    }

    internal static void Delivered(WorldState w, PendingCommandData order, SupportDelivery cargo)
    {
        if (cargo.Gold + cargo.Food + cargo.Horses + cargo.Wood + cargo.Metal + cargo.Stone + cargo.Rams + cargo.Troops <= 0 ||
            Record(w, order.ActorFactionId, order.SourceCityId, order.GovernorId) is not { } row) return;
        row.Deliveries.Add(cargo);
        Produced(row, w.Month);
    }

    internal static void CloseYear(WorldState w, FactionData f)
    {
        if (f.LastYearReview?.Year == w.Year) return;
        var report = f.Governance?.Year == w.Year ? f.Governance : new GovernanceReport { Year = w.Year };
        report.ClosingGoal = Goal(w, f);
        report.CityResults = AnnualMissions.Results(w, f).ToList();
        f.LastYearReview = report;
        f.Governance = null;
    }
}
