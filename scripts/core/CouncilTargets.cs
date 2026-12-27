using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CouncilTargets
{
    internal sealed record Rating(CouncilMilitary.Route Route, CouncilSiege.Estimate Siege,
        int Forces, int? Economy, int Access, int Security, int Fronts, int Garrison)
    {
        // Neutral prior for an unsurveyed economy. Never read its actual production.
        internal int Score => Forces + (Economy ?? 12) + Access + Security;
    }

    internal static Rating[] Rank(WorldState w, int faction, FactionPolicy policy) =>
        CouncilMilitary.Routes(w, faction).Select(r => Evaluate(w, faction, policy, r))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Route.Target.Id)
            .ThenBy(x => x.Route.Source.Id).ToArray();

    // Accept only routes from CouncilMilitary.Routes for this meeting.
    internal static Rating Evaluate(WorldState w, int faction, FactionPolicy policy, CouncilMilitary.Route route)
    {
        var city = route.Target;
        var plan = new AnnualMilitaryPlan(MilitaryPosture.Limited, city.OwnerFactionId, route.Source.Id, city.Id);
        var e = CouncilSiege.Assess(w, faction, plan, policy)!;
        int forces = e.Odds switch
        {
            CouncilSiege.Outlook.Strong => 35, CouncilSiege.Outlook.Favorable => 29,
            CouncilSiege.Outlook.Even => 21, CouncilSiege.Outlook.Poor => 6, _ => 14
        };
        if (e.State == CouncilSiege.Readiness.Hold) forces = 0;
        else if (e.FoodGap > 0) forces = Math.Max(0, forces - 12);
        int? economy = null;
        if (e.Defenders.HasValue)
        {
            int output = Math.Clamp(city.Farm + city.Commercial, 0, 200) / 20;
            int stocks = Math.Clamp(city.Food / 1000 + city.Gold / 500, 0, 7);
            int industry = Math.Clamp(city.HorseStableLevel + city.SiegeWorkshopLevel +
                city.BowWorkshopLevel + city.ResourceDepotLevel, 0, 4);
            economy = output + stocks + industry * 2;
        }
        var roads = city.ConnectedCityIds.Append(route.Source.Id).Distinct().Where(x => x != city.Id)
            .Select(w.GetCity).OfType<CityData>().ToArray();
        int access = Math.Min(20, roads.Length * 3 + roads.Count(c => c.OwnerFactionId == faction) * 2);
        var borders = CouncilSiege.Flanks(w, faction, city, 0);
        int peak = borders.Where(c => w.CanFactionViewCity(faction, c.Id)).Select(c => c.Troops).DefaultIfEmpty().Max();
        int garrison = CouncilSiege.Reserve(policy, peak);
        int security = Math.Max(0, 20 - borders.Length * 3 - e.UnseenSupport * 2 - e.UnseenFlanks * 2
            - (e.StrongestFlank > Math.Min(e.Reserve, route.Source.Troops) ? 5 : 0)
            - (e.Mobile < garrison ? 5 : 0));
        return new(route, e, forces, economy, access, security, borders.Length, garrison);
    }
}
