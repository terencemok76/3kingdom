using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunCityCommerceTests()
    {
        const MarketProductType food = MarketProductType.Food;
        var world = TestHelpers.World(month: 4);
        var city = TestHelpers.City(1, "Hub", 1, 4000, 3000, 1000, [101], [2, 3, 4, 5]);
        var next = TestHelpers.City(2, "Relay", 1, 500, 900, 800, [], [1, 3]);
        world.Cities.AddRange([city, next, TestHelpers.City(3, "East", 2, 0, 0, 10, [], [1, 2]),
            TestHelpers.City(4, "West", 2, 0, 0, 20000, [], [1]), TestHelpers.City(5, "Depot", 1, 0, 0, 100, [], [1])]);
        city.Defense = next.Defense = 70;
        city.RoadTerrains[2] = next.RoadTerrains[1] = RoadTerrain.Mountain;
        var risk = CaravanRoadRiskRules.Assess(world, city, next);
        Assert(risk.Score == 22 && risk.BorderThreats == 1 && risk.EncounterChancePercent == 30 &&
            CaravanRoadRiskRules.Resolve(world, next, city, new(), 500).Risk.Score == risk.Score,
            "Mountain and one hostile faction counted in both directions", $"score={risk.Score}");
        var ambush = CaravanRoadRiskRules.Resolve(world, city, next, new(), 200, true);
        Assert(ambush.EncounteredBandits && ambush.CargoLossPercent == 35 && ambush.Risk.Score == risk.Score,
            "Hostile mountain preview matches an actual ambush", $"loss={ambush.CargoLossPercent}%");
        var pact = new DiplomacyRelationData { FactionAId = 1, FactionBId = 2, Status = DiplomacyStatusType.Alliance, RemainingMonths = 3 };
        world.DiplomacyRelations.Add(pact);
        Assert(CaravanRoadRiskRules.Assess(world, city, next).Score == 12,
            "Alliance removes frontier risk only", "mountain remains");
        var prefect = TestHelpers.Officer(101, "Governor", 1);
        prefect.Politics = 90;
        prefect.CommercialRank = 3;
        prefect.Appointments.Add(OfficerAppointmentRules.Governor);
        world.Officers.Add(prefect);
        world.Factions.Add(TestHelpers.Faction(1, "Home", true, 101, [101]));
        world.Factions.Add(TestHelpers.Faction(2, "Neighbor", false, 0, []));
        var bonus = CommerceBonus.Calculate(world, city);
        Assert(bonus == new CommerceBonus(6, 3, 4), "Governor, trade skill and distinct alliance", bonus.ToString());
        pact.Status = DiplomacyStatusType.Truce;
        Assert(CommerceBonus.Calculate(world, city).Treaties == 2 &&
            CaravanRoadRiskRules.Assess(world, city, next).BorderThreats == 0, "Truce protects trade", "2%");
        pact.RemainingMonths = 0;
        prefect.CaptiveFactionId = 2;
        Assert(CommerceBonus.Calculate(world, city).Total == 0 && CaravanRoadRiskRules.Assess(world, city, next).Score == 22,
            "Expired treaty and captive officer grant no benefits", "border exposed");
        prefect.CaptiveFactionId = 0;
        pact.RemainingMonths = 2;
        pact.Status = DiplomacyStatusType.Alliance;
        var services = CreateServices(world);
        city.Wood = city.Stone = city.Metal = 100;
        var auto = CityDevelopmentDirectionRules.Choose(world, city);
        var authorize = services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Half);
        var choose = services.Resolver.ExecuteSetCityDevelopmentDirection(1, 1, CityDevelopmentDirection.Logistics);
        Assert(auto == CityDevelopmentDirection.Logistics && authorize.Success && choose.Success &&
            InternalAffairsPlanningRules.ChooseAuthorizedPlanJob(world, city, prefect) == InternalAffairsJobType.Construction &&
            CityDevelopmentDirectionRules.ChooseConstruction(world, city) == ConstructionProjectType.Granary,
            "Supply hub and manual logistics select a granary", $"automatic={auto}");
        city.Metal = 450;
        Assert(CityDevelopmentDirectionRules.StorageTarget(city) == ConstructionProjectType.ResourceDepot,
            "Congested material store takes priority", "90% metal");
        city.Horses = 200;
        Assert(CityDevelopmentDirectionRules.StorageTarget(city) == ConstructionProjectType.HorseStable,
            "Full stable outranks a nearly full depot", "100% horses");
        city.Food = 300;
        Assert(InternalAffairsPlanningRules.ChooseAuthorizedPlanJob(world, city, prefect) == InternalAffairsJobType.Farm,
            "Emergency food overrides logistics", "300 food");
        city.Food = 3000;
        var unmodified = (int)((30 + city.Commercial * 2.0f) * (0.8f + city.Loyalty / 200.0f)) * 12;
        var month = services.Turn.ApplyMonthlyEconomy();
        Assert(month.PlayerCityGoldIncome.Single(x => x.CityId == city.Id).Amount == unmodified * 113 / 100 &&
            month.PlayerCityEconomyReports.Single(x => x.CityId == city.Id).Commerce == bonus,
            "Actual April tax agrees with reported bonus", $"base={unmodified}");

        var market = TestHelpers.City(9, "Market", 1, 5000, 3000, 0, [], []);
        market.HasMerchant = true;
        var preview = MarketRules.GetDisplayBuyUnitPrice(market, food);
        MarketRules.EnsureMarketInitialized(market);
        Assert(preview == MarketRules.GetBuyUnitPrice(market, food), "Lazy preview matches the posted quote", $"price={preview}");
        market.InfantryTroops = 6000;
        market.Food = 0;
        market.MerchantFoodStock = 0;
        Assert(MarketRules.GetBuyUnitPrice(market, food) == preview && MarketRules.GetSellUnitPrice(market, food) < preview,
            "In-month stock changes cannot move the quote or reverse the spread", $"price={preview}");
        MarketRules.RefreshMonthlyMarket(market);
        var after = MarketRules.GetBuyUnitPrice(market, food);
        Assert(after == preview + Math.Max(1, preview / 4) && MarketRules.GetDisplayPriceReasonKey(market, food).EndsWith(".limit"),
            "High demand respects monthly cap", $"{preview}->{after}");
        market.HorsePastureLevel = 5;
        market.SiegeWorkshopLevel = 3;
        for (var i = 0; i < 5; i++) MarketRules.RefreshMonthlyMarket(market);
        Assert(MarketRules.GetBuyUnitPrice(market, food) > after &&
            MarketRules.GetDisplayPriceReasonKey(market, MarketProductType.Horse).EndsWith(".pasture") &&
            MarketRules.GetDisplayPriceReasonKey(market, MarketProductType.Wood).EndsWith(".workshop"),
            "Garrison, pasture and workshop affect posted prices", "demand and production");
        var normal = MarketRules.GetBuyUnitPrice(market, food);
        market.InfantryTroops = 0;
        market.Food = 4900;
        MarketRules.RefreshMonthlyMarket(market);
        Assert(MarketRules.GetBuyUnitPrice(market, food) == normal - Math.Max(1, normal / 4),
            "Falling demand respects the same cap", $"previous={normal}");
    }
}
