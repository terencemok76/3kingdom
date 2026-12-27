using System;
using System.Linq;
using ThreeKingdom.Data;
using static ThreeKingdom.Core.OfficerAppointmentRules;
using Direction = ThreeKingdom.Data.CityDevelopmentDirection;

namespace ThreeKingdom.Core;

internal static class CouncilStrategy
{
    internal enum Horizon { Local, Regional, National }
    internal sealed record District(CityData City, int Borders, int Unscouted, int KnownTroops,
        int FoodGap, int GoldGap, int GarrisonGap, int Pressure, int Links, int GovernorId);
    internal sealed record Advice(Horizon View, int Considered, int Borders, int Unscouted,
        int KnownTroops, int FoodGap, int GoldGap, int GarrisonGap, int Affinity, CouncilDivision? Division);

    internal static District[] Survey(WorldState w, CityData[] cities, FactionPolicy policy) =>
        cities.Select(c =>
        {
            int borders = 0, unknown = 0, troops = 0, links = 0;
            foreach (int id in c.ConnectedCityIds.Distinct())
            {
                if (w.GetCity(id) is not { OwnerFactionId: > 0 } other) continue;
                if (other.OwnerFactionId == c.OwnerFactionId) { links++; continue; }
                if (w.GetDiplomacyRelation(c.OwnerFactionId, other.OwnerFactionId)?.Status is
                    DiplomacyStatusType.Alliance or DiplomacyStatusType.Truce) continue;
                borders++;
                if (!w.CanFactionViewCity(c.OwnerFactionId, id)) { unknown++; continue; }
                troops = Math.Max(troops, other.Troops);
            }
            var budget = CityBudget.Calculate(w, c, policy);
            int food = Math.Max(0, Math.Max(1800, policy.FoodReserve) - budget.FreeFood);
            int gold = Math.Max(0, Math.Max(CityDevelopmentDirectionRules.DevelopmentReserve, policy.GoldReserve) - budget.FreeGold);
            int garrison = Math.Max(0, Math.Max(policy.Garrison, troops) - c.Troops);
            int pressure = borders * 18 + Math.Min(60, garrison / 40) + Math.Max(0, 60 - c.Defense);
            return new District(c, borders, unknown, troops, food, gold, garrison, pressure, links,
                Governance.Governor(w, c)?.Id ?? 0);
        }).ToArray();

    internal static AnnualCouncil.Proposal Recommend(WorldState w, FactionData f, OfficerData o, string role,
        District[] realm, FactionPolicy policy)
    {
        bool civil = role == Chancellor;
        bool strategist = role is ChiefStrategist or Strategist;
        bool bold = o.ActionPersonality is OfficerActionPersonality.Bold or OfficerActionPersonality.Reckless;
        int breadth = (2 * o.Intelligence + (civil ? o.Politics : o.Leadership) + o.Ambition) / 4;
        var view = role == Governor || realm.Length == 1 ? Horizon.Local :
            civil || strategist && breadth >= 60 || role == GrandGeneral && breadth >= 80 ? Horizon.National :
            breadth >= 45 || role is ChiefStrategist or GrandGeneral ? Horizon.Regional : Horizon.Local;
        var home = realm.First(x => x.City.Id == o.CityId);
        var area = view switch
        {
            Horizon.National => realm,
            Horizon.Regional => realm.Where(x => x == home || home.City.ConnectedCityIds.Contains(x.City.Id)).ToArray(),
            _ => new[] { home }
        };
        int Affinity(District x) => x.GovernorId > 0 ? CouncilDeliberation.Trust(w, o, x.GovernorId) / 3 : 0;
        int Rank(District x)
        {
            var c = x.City;
            int shortage = Math.Min(60, x.FoodGap / 25) + Math.Min(40, x.GoldGap / 15);
            int unrest = Math.Max(0, 65 - c.Loyalty);
            // Build on an established market when reserves are healthy. Poor cities still take precedence.
            int market = c.Commercial >= 100 ? 0 : c.Commercial * o.Politics / 100 + c.MarketLevel * 8;
            int score = civil ? shortage * 2 + unrest + market :
                strategist ? x.Pressure + shortage + x.Links * 7 + unrest + x.Unscouted * 5 :
                x.Pressure + (bold ? c.SiegeWorkshopLevel * 12 + c.Loyalty / 4 : Math.Max(0, 70 - c.Defense))
                    + Math.Min(25, x.GarrisonGap / 50);
            return score + Affinity(x) + (x == home ? Math.Max(0, 75 - breadth) / 3 : 0);
        }
        var lead = area.OrderByDescending(Rank).ThenBy(x => x.City.Id).First();
        var c = lead.City;
        var focus = lead.FoodGap > 0 ? DomesticPolicy.Recovery :
            c.Loyalty < 55 ? DomesticPolicy.Balanced :
            civil || lead.GoldGap > 0 ? DomesticPolicy.Prosperity :
            c.Defense < 50 || lead.GarrisonGap > 0 ? DomesticPolicy.Defense :
            role == Governor ? DomesticPolicy.Prosperity :
            strategist || role == RearGeneral ? DomesticPolicy.Balanced : DomesticPolicy.Expansion;
        var proposal = CouncilDeliberation.Propose(w, f, o, role, c, focus, policy);
        if (strategist && lead.KnownTroops > c.Troops && !bold)
            proposal = proposal with { Foreign = ForeignPolicy.Peaceful };
        // A supporting city must be able to reach the lead by a friendly road.
        var partner = area.Where(x => x != lead && x.City.ConnectedCityIds.Contains(c.Id))
            .OrderByDescending(x => SupportScore(x, lead, proposal.Domestic) + Affinity(x))
            .ThenBy(x => x.City.Id).FirstOrDefault();
        CouncilDivision? division = partner == null ? null :
            new(c.Id, partner.City.Id, SupportRole(partner, lead, proposal.Domestic));
        return proposal with { Strategy = new(view, area.Length, lead.Borders, lead.Unscouted,
            lead.KnownTroops, lead.FoodGap, lead.GoldGap, lead.GarrisonGap, Affinity(lead), division) };
    }

    private static int SupportScore(District x, District lead, DomesticPolicy d)
    {
        var c = x.City;
        int fit = SupportRole(x, lead, d) switch
        {
            Direction.Agriculture => c.Farm + 10 * c.GranaryLevel,
            Direction.Commerce => c.Commercial + 10 * c.MarketLevel,
            Direction.Workshop => 60 + 15 * c.SiegeWorkshopLevel,
            Direction.Resources => 80,
            _ => x.Links * 15
        };
        return fit - x.Pressure / 2 - (x.FoodGap > 0 || x.GoldGap > 0 ? 60 : 0);
    }

    private static Direction SupportRole(District x, District lead, DomesticPolicy d)
    {
        if (x.FoodGap > 0 || lead.FoodGap > 0) return Direction.Agriculture;
        if (x.GoldGap > 0 || lead.GoldGap > 0 || d == DomesticPolicy.Recovery) return Direction.Commerce;
        if (d == DomesticPolicy.Defense && ResourceRules.GetPreferredDeposit(x.City)?.Type == StrategicResourceType.Stone)
            return Direction.Resources;
        if (d == DomesticPolicy.Expansion && x.City.SiegeWorkshopLevel > 0) return Direction.Workshop;
        if (d == DomesticPolicy.Balanced && x.Links >= 2) return Direction.Logistics;
        if (d != DomesticPolicy.Prosperity && x.City.Commercial < 100 &&
            x.City.Commercial + 10 * x.City.MarketLevel > x.City.Farm + 10 * x.City.GranaryLevel)
            return Direction.Commerce;
        return x.City.Farm < 100 ? Direction.Agriculture : Direction.Commerce;
    }
}
