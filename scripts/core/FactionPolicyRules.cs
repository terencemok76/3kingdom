using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal readonly record struct FactionPolicy(DomesticPolicy Domestic, ForeignPolicy Foreign,
    int GoldReserve, int FoodReserve, int Garrison)
{
    public int AllianceRelation => Foreign switch { ForeignPolicy.Assertive => 40, ForeignPolicy.Peaceful => 20, _ => 30 };
    public int TruceGap => Foreign switch { ForeignPolicy.Assertive => 800, ForeignPolicy.Peaceful => 250, _ => 500 };
    public int DemandAdvantage => Foreign switch { ForeignPolicy.Assertive => 800, ForeignPolicy.Peaceful => 1600, _ => 1000 };

    public int RecruitmentTarget(CityData city)
    {
        // A city that deploys half its troops must be able to reach twice its reserve.
        if (city.Gold < GoldReserve + RecruitRules.GetRecruitGoldCost(TroopType.Infantry, 200) ||
            city.Food < FoodReserve + RecruitRules.GetRecruitFoodCost(TroopType.Infantry, 200))
            return 2200;
        return Domestic == DomesticPolicy.Expansion ? 2800 : Math.Max(2200, Garrison * 2);
    }
}

internal static class FactionPolicyRules
{
    // Only the choices are saved. Succession, appointments and shortages affect the next decision.
    internal static FactionPolicy Resolve(WorldState world, int factionId,
        DomesticPolicy? domesticChoice = null, ForeignPolicy? foreignChoice = null)
    {
        var faction = world.GetFaction(factionId);
        var domestic = domesticChoice ?? faction?.DomesticPolicy ?? DomesticPolicy.Auto;
        var foreign = foreignChoice ?? faction?.ForeignPolicy ?? ForeignPolicy.Auto;
        if (domestic == DomesticPolicy.Auto || foreign == ForeignPolicy.Auto)
        {
            var ruler = world.GetOfficer(faction?.RulerOfficerId ?? 0);
            var chancellor = world.GetOfficer(faction?.ChancellorOfficerId ?? 0);
            var strategist = world.GetOfficer(faction?.ChiefStrategistOfficerId ?? 0);
            var cities = world.Cities.Where(c => c.OwnerFactionId == factionId).ToList();
            // A single shortfall in a two-city faction should not raise reserves at the donor.
            bool Crisis(Func<CityData, bool> condition) => cities.Count(condition) * 2 > cities.Count;
            var ambition = ruler?.Ambition ?? 50;
            var initiative = ambition + ((strategist?.Ambition ?? 50) - 50) / 4;
            var civil = (ruler?.Politics ?? 50) + ((chancellor?.Politics ?? 50) - 50) / 3;
            var hungry = Crisis(c => c.Food < 500);
            var vulnerable = Crisis(c => c.Defense < 25 && AiConstructionRules.IsFrontlineCity(world, c));
            if (domestic == DomesticPolicy.Auto)
            {
                domestic = initiative switch
                {
                    _ when hungry => DomesticPolicy.Recovery,
                    _ when vulnerable => DomesticPolicy.Defense,
                    _ when Crisis(c => c.Gold < 100) => DomesticPolicy.Prosperity,
                    >= 80 => DomesticPolicy.Expansion,
                    < 35 => DomesticPolicy.Defense,
                    _ when ruler?.Charm >= 90 && ruler.Charm > initiative + 10 => DomesticPolicy.Recovery,
                    _ when civil >= 75 => DomesticPolicy.Prosperity,
                    < 50 => DomesticPolicy.Recovery,
                    _ => DomesticPolicy.Balanced
                };
            }
            if (foreign == ForeignPolicy.Auto)
                foreign = hungry || vulnerable || initiative < 45 ? ForeignPolicy.Peaceful :
                    initiative >= 80 ? ForeignPolicy.Assertive : ForeignPolicy.Neutral;
        }
        return domestic switch
        {
            DomesticPolicy.Expansion => new(domestic, foreign, 100, 500, 1000),
            DomesticPolicy.Prosperity => new(domestic, foreign, 400, 800, 1500),
            DomesticPolicy.Recovery => new(domestic, foreign, 200, 1000, 1200),
            DomesticPolicy.Defense => new(domestic, foreign, 300, 1500, 2000),
            _ => new(DomesticPolicy.Balanced, foreign, 100, 500, 1000)
        };
    }
}
