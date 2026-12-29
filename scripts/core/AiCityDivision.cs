using System.Linq;
using ThreeKingdom.Data;
using Job = ThreeKingdom.Data.InternalAffairsJobType;

namespace ThreeKingdom.Core;

internal enum AiCityRole { Agriculture, Commerce, Military, Production }

// Capital and transport hubs can also have a local specialty. Derive it from public
// borders, domestic facilities and the current plan, without changing player directives.
internal readonly record struct AiCityDivision(AiCityRole Role, bool Capital, bool Hub, bool Front, bool Objective)
{
    internal static AiCityDivision? For(WorldState w, CityData c)
    {
        if (w.GetFaction(c.OwnerFactionId) is not { } f || AiNationalPlanning.Current(w, f) is not { } plan)
            return null;
        bool capital = MainCityRules.FindMainCity(w, f.Id)?.Id == c.Id;
        var adjacent = c.ConnectedCityIds.Distinct().Select(w.GetCity).OfType<CityData>().ToArray();
        bool hub = adjacent.Count(x => x.OwnerFactionId == f.Id) >= 2;
        bool front = adjacent.Any(x => x.OwnerFactionId > 0 && x.OwnerFactionId != f.Id &&
            !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, f.Id, x.OwnerFactionId));
        bool objective = plan.CityId == c.Id;
        var role = objective ? plan.Objective switch
        {
            AiObjective.Agriculture => AiCityRole.Agriculture,
            AiObjective.Commerce => AiCityRole.Commerce,
            _ => AiCityRole.Military
        } : front ? AiCityRole.Military :
            ResourceRules.HasExtractableResource(c) || c.SiegeWorkshopLevel > 0 || c.BowWorkshopLevel > 0
                ? AiCityRole.Production :
            c.MarketLevel * 20 + c.Commercial + (capital || hub ? 10 : 0) >
                c.GranaryLevel * 20 + c.Farm ? AiCityRole.Commerce : AiCityRole.Agriculture;
        return new(role, capital, hub, front, objective);
    }

    internal int Fit(OfficerData o) => Role switch
    {
        AiCityRole.Military => o.Leadership * 3 + o.Strength + o.Politics + (o.DefendRank + o.MilitaryRank) * 15,
        AiCityRole.Production => InternalAffairsPlanningRules.ScoreInternalAffairsOfficer(o, Job.Construction) + o.Intelligence,
        AiCityRole.Agriculture => InternalAffairsPlanningRules.ScoreInternalAffairsOfficer(o, Job.Farm),
        _ => InternalAffairsPlanningRules.ScoreInternalAffairsOfficer(o, Job.Commercial)
    };

    internal Job? Work(CityData c)
    {
        if (c.Food < 500 && c.Farm < 100) return Job.Farm;
        if (Front && c.Defense < 40 && c.Stone >= 2) return Job.Defend;
        if (c.Gold < 300 && c.Commercial < 100) return Job.Commercial;
        return Role switch
        {
            AiCityRole.Agriculture when c.Farm < 95 => Job.Farm,
            AiCityRole.Commerce when c.Commercial < 95 => Job.Commercial,
            AiCityRole.Military when c.Defense < 85 && c.Stone >= 2 => Job.Defend,
            AiCityRole.Production when CityDevelopmentDirectionRules.HasExtractionCapacity(c) => Job.Extraction,
            AiCityRole.Production when c.SiegeWorkshopLevel == 0 && c.BowWorkshopLevel == 0 &&
                ResourceRules.HasSurveyableResource(c) => Job.Survey,
            _ when (Capital || Hub) && c.DisasterPrevention < 65 => Job.WaterControl,
            _ => null
        };
    }

    internal int Reserve(FactionPolicy policy) => policy.Garrison + (Front ? 400 : Capital ? 200 : 0);

    internal int Demand(CityData c, FactionPolicy policy, int troops, int food, int gold, int stone)
    {
        int need = troops < Reserve(policy) ? 4 : 0;
        if (food < policy.FoodReserve) need += 5;
        if (gold < policy.GoldReserve) need += 3;
        if (Role == AiCityRole.Military && c.Defense < 85 && stone < 2) need += 2;
        return need == 0 ? 0 : need + (Objective ? 2 : 0) + (Capital || Hub ? 1 : 0);
    }
}
