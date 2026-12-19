using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunCityCommerceTests()
    {
        RunAiTradeTests();
        RunAiPartsShipmentTest();
        RunAiWorkshopSupplyTest();
        RunAiMarketConstructionTest();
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
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        locale.SetLanguage(GameLanguage.English);
        city.RoadTerrains[5] = RoadTerrain.River;
        var route = CaravanRouteRules.FindFriendlyRoute(world, 2, 5, 1);
        var routePreview = locale.FormatRoadPreview(world, route, 1);
        Assert(routePreview.Split('\n').Length == 3 && routePreview.Contains("Mountain") && routePreview.Contains("River") &&
            locale.FormatRoadPreview(world, [1, 3], 1) == string.Empty && locale.FormatRoadPreview(world, route, 2) == string.Empty,
            "Friendly route reports each leg without revealing foreign road conditions", routePreview);
        var remaining = locale.FormatRoadPreview(world, route.Skip(1).ToArray(), 1);
        Assert(remaining.Contains("River") && !remaining.Contains("Mountain"),
            "Shipment preview omits completed legs", remaining);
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

        const ConstructionProjectType project = ConstructionProjectType.Market;
        market.Commercial = 60;
        market.Wood = 40;
        market.Stone = 19;
        market.DevelopmentDirection = CityDevelopmentDirection.Commerce;
        MarketRules.RefreshMonthlyMarket(market);
        var posted = market.MarketPriceFactors[food];
        var stock = market.MerchantFoodStock;
        var waiting = ConstructionRules.ApplyProgress(market, project, 100);
        Assert(waiting.WaitingForMaterials && market.MarketLevel == 0 && market.Wood == 40,
            "Marketplace waits for the full material cost", "short one stone");
        market.Stone++;
        Assert(CityDevelopmentDirectionRules.ChooseConstruction(world, market) == project &&
            InternalAffairsPlanningRules.ChooseAuthorizedPlanJob(world, market, prefect) == InternalAffairsJobType.Construction,
            "Commercial delegation selects an affordable marketplace", "commerce");
        ConstructionRules.ApplyProgress(market, project, 1);
        market.Food = 0;
        Assert(ConstructionRules.IsAtMaximumLevel(market, project) && market.Wood == 0 && market.Stone == 0 &&
            MarketRules.GetPurchaseLimit(market, food) == 2500 && market.MerchantFoodStock == stock &&
            market.MarketPriceFactors[food] == posted, "Construction preserves this month's terms", "market");
        var saved = System.Text.Json.JsonSerializer.Deserialize<CityData>(System.Text.Json.JsonSerializer.Serialize(market))!;
        Assert(saved.MarketLevel == 1 && saved.MarketPriceFactors[food] == posted &&
            locale.FormatFacilityTooltip(saved, project).Contains("20%"), "Market and posted factors survive reload", "market");
        MarketRules.RefreshMonthlyMarket(saved);
        Assert(saved.MerchantFoodStock == stock * 120 / 100 && MarketRules.GetPurchaseLimit(saved, food) == 3000 &&
            saved.MarketPriceFactors[food].Reserves == 15, "Restock applies the new facility and requotes reserves", "market");
        MarketRules.RefreshMonthlyMarket(saved, 50);
        Assert(MarketRules.GetPurchaseLimit(saved, food) == 1500 && saved.MarketPriceFactors[food].Disruption == 25,
            "Siege still halves marketplace purchases", "market");
    }

    private static void RunAiTradeTests()
    {
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "Trading", 1, 10000, 2400, 3000, [], []);
        world.Cities.Add(city);
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 0, []));
        var (_, resolver, _) = CreateServices(world);
        city.HasMerchant = true;
        city.SiegeWorkshopLevel = 1;
        var policy = FactionPolicyRules.Resolve(world, 1);
        CommandRequest? Decide(ConstructionProjectType project = ConstructionProjectType.None) =>
            AiTradeRules.Choose(world, city, 1, policy, project);
        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            city.PendingMarketTrades.Clear();
            var capacity = MarketRules.GetCapacity(city, product);
            MarketRules.SetAmount(city, product, capacity);
            var sell = Decide();
            Assert(sell != null && resolver.Execute(sell).Success &&
                city.PendingMarketTrades.Single() is { Sold: true } sale && sale.Product == product &&
                MarketRules.GetAmount(city, product) == capacity - sale.Quantity,
                $"AI sells surplus {product} through the merchant", "trade");
            MarketRules.SetAmount(city, product, product == MarketProductType.Food ? 2400 : 0);
        }
        city.PendingMarketTrades.Clear();
        city.Food = 300;
        Assert(Decide(ConstructionProjectType.Market)?.MerchantTradeMode == MerchantTradeMode.BuyFood,
            "Garrison supply precedes construction", "food");
        city.Food = 2400;
        city.Gold = policy.GoldReserve;
        Assert(Decide(ConstructionProjectType.Market) == null, "Optional purchases preserve gold reserves", "budget");
        city.Gold = 10000;
        city.HasMerchant = false;
        Assert(Decide(ConstructionProjectType.Market) == null, "No purchases without visiting merchant", "absent");
        city.HasMerchant = true;
        city.Stone = 17;
        city.Wood = 40;
        var stone = Decide(ConstructionProjectType.Market);
        Assert(stone is { MerchantTradeMode: MerchantTradeMode.BuyStone, FoodToSend: 3 } &&
            resolver.Execute(stone).Success && city.Stone == 20, "Market buys only missing stone", "3 stone");
        city.Wood = 38;
        var wood = Decide(ConstructionProjectType.Market);
        Assert(wood is { MerchantTradeMode: MerchantTradeMode.BuyWood, FoodToSend: 2 } &&
            resolver.Execute(wood).Success, "AI buys missing lumber", "2 wood");
        var metal = Decide(ConstructionProjectType.BowWorkshop);
        Assert(metal is { MerchantTradeMode: MerchantTradeMode.BuyMetal, FoodToSend: 10 } &&
            resolver.Execute(metal).Success, "AI limits raw purchases to a lot", "10 metal");
        city.Wood = 46;
        city.Metal = 28;
        city.LastPartsBuyPrice = 100;
        Assert(Decide(ConstructionProjectType.Ram)?.MerchantTradeMode == MerchantTradeMode.BuyMetal,
            "Costly components lose to affordable materials", "price comparison");
        city.LastPartsBuyPrice = 20;
        var parts = Decide(ConstructionProjectType.Ram);
        Assert(parts is { MerchantTradeMode: MerchantTradeMode.BuyParts, FoodToSend: 2 } &&
            resolver.Execute(parts).Success && AiConstructionRules.CanStartManufacturing(city, ConstructionProjectType.Ram),
            "Affordable parts replace a wood and metal shortfall", "2 parts");
        city.HorsePastureLevel = 1;
        var horses = Decide();
        Assert(horses is { MerchantTradeMode: MerchantTradeMode.BuyHorse } && resolver.Execute(horses).Success &&
            Decide() == null, "AI seeds a pasture without buying repeatedly", "horses");
        city.Wood = 400;
        world.PendingCommands.Add(new() { Type = CommandType.Move, ActorFactionId = 1, SourceCityId = 1, WoodToSend = 100 });
        Assert(Decide() == null, "AI does not sell goods promised to a caravan", "reserved wood");
        city.Wood = 0;
        world.PendingCommands.Add(new() { Type = CommandType.Move, ActorFactionId = 1, TargetCityId = 1, WoodToSend = 40 });
        Assert(Decide(ConstructionProjectType.Market) == null, "AI counts inbound goods before buying", "incoming");
        world.PendingCommands.Clear();
        city.MerchantWoodStock = 3;
        Assert(Decide(ConstructionProjectType.Market) is { MerchantTradeMode: MerchantTradeMode.BuyWood, FoodToSend: 3 },
            "Partial orders respect limited merchant stock", "wood");
        city.Wood = 500;
        city.MerchantPurchaseLimits[MarketProductType.Wood] = 2;
        var capped = Decide();
        Assert(capped is { MerchantTradeMode: MerchantTradeMode.SellWood, FoodToSend: 2 } &&
            resolver.Execute(capped).Success && Decide() == null, "Sales stop at the remaining purchase limit", "wood");
        world.UpsertCityIntel(2, 1, 3);
        Assert(AiTradeRules.Choose(world, city, 2, policy) == null,
            "Scouting a market never authorizes trading there", "foreign city");
    }

    private static void RunAiPartsShipmentTest()
    {
        var world = TestHelpers.World(month: 2);
        var donor = TestHelpers.City(1, "Depot", 1, 2000, 2400, 3000, [], [2]);
        var works = TestHelpers.City(2, "Assembly", 1, 2000, 2400, 3000, [], [1]);
        donor.Defense = works.Defense = 80;
        donor.SiegeWorkshopLevel = works.SiegeWorkshopLevel = 1;
        donor.Parts = 9;
        works.Wood = 40;
        works.Metal = 25;
        works.Parts = 1;
        world.Cities.AddRange([donor, works]);
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 0, []));
        var (turn, resolver, ai) = CreateServices(world);
        works.HasMerchant = true;
        works.Gold = 10000;
        donor.Gold = 10000;
        world.InternalAffairsSchedules.Add(new() { CityId = 1, JobType = InternalAffairsJobType.Manufacturing,
            ConstructionProjectType = ConstructionProjectType.SupplyCart, RemainingMonths = 1 });
        world.InternalAffairsSchedules.Add(new() { CityId = 2, JobType = InternalAffairsJobType.Manufacturing,
            ConstructionProjectType = ConstructionProjectType.Ram, RemainingMonths = 1 });
        ai.RunSingleCityDecision(1, 1);
        var shipment = world.PendingCommands.SingleOrDefault(c => c.Type == CommandType.Move);
        Assert(shipment is { PartsToSend: 4, TargetCityId: 2 } && donor.Parts == 9,
            "AI dispatches parts alone, reserving five for a local cart", $"parts={shipment?.PartsToSend}");
        Assert(AiTradeRules.Choose(world, works, 1, FactionPolicyRules.Resolve(world, 1)) == null,
            "Inbound parts prevent redundant orders", "assembly");
        var second = TestHelpers.City(3, "Second", 1, 10000, 2400, 3000, [], [2]);
        second.Parts = 10;
        works.ConnectedCityIds.Add(3);
        world.Cities.Add(second);
        ai.RunSingleCityDecision(1, 3);
        Assert(world.PendingCommands.Where(c => c.Type == CommandType.Move && c.TargetCityId == 2).Sum(c => c.PartsToSend) == 4,
            "A second donor does not duplicate a pending shipment", "caravan");
        world.InternalAffairsSchedules.Clear();
        turn.ResolvePendingCommands(resolver);
        Assert(donor.Parts == 5 && works.Parts == 5 &&
            ConstructionRules.ApplyProgress(works, ConstructionProjectType.Ram, 100).ValuesGained == 1,
            "Delivered components complete the target ram", "real move resolution");
    }

    private static void RunAiWorkshopSupplyTest()
    {
        // The strategist selects the workshop and equipment. No manufacturing
        // schedules, moves or trade requests are injected by this test.
        var world = TestHelpers.World(month: 2);
        var depot = TestHelpers.City(1, "Depot", 1, 5000, 2400, 4000, [], [2]);
        var works = TestHelpers.City(2, "Works", 1, 5000, 2400, 4000, [101, 102], [1, 3]);
        var frontier = TestHelpers.City(3, "Front", 1, 5000, 2400, 4000, [], [2, 4]);
        var enemy = TestHelpers.City(4, "Fort", 2, 1000, 2400, 4000, [], [3]);
        world.Cities.AddRange([depot, works, frontier, enemy]);
        world.Officers.Add(TestHelpers.Officer(101, "Strategist", 2, intelligence: 95));
        world.Officers.Add(TestHelpers.Officer(102, "Engineer", 2, intelligence: 90));
        var faction = TestHelpers.Faction(1, "AI", false, 101, [101, 102]);
        faction.ChiefStrategistOfficerId = 101;
        world.Factions.AddRange([faction, TestHelpers.Faction(2, "Opponent", false, 0, [])]);
        world.UpsertCityIntel(1, enemy.Id, 6);
        depot.Defense = works.Defense = enemy.Defense = 85;
        depot.Parts = 3;
        works.SiegeWorkshopLevel = 1;
        works.Wood = 40;
        works.Metal = 25;
        var (turn, resolver, ai) = CreateServices(world);
        ai.RunSingleCityDecision(1, depot.Id);
        turn.ResolvePendingCommands(resolver);
        Assert(works.Parts == 3 && depot.Parts == 0, "Explicit siege demand attracts a component convoy", "strategist");
        turn.AdvanceMonth();
        works.HasMerchant = true;
        MarketRules.EnsureMarketInitialized(works);
        works.LastPartsBuyPrice = 20;
        ai.RunSingleCityDecision(1, works.Id);
        Assert(works.PendingMarketTrades.Any(t => t is { Sold: false, Product: MarketProductType.Parts, Quantity: 2 }) &&
            world.InternalAffairsSchedules.Any(s => s.CityId == works.Id && s.ConstructionProjectType == ConstructionProjectType.Ram),
            "AI buys the remaining components and schedules assembly", $"parts={works.Parts}");
    }

    private static void RunAiMarketConstructionTest()
    {
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "Commerce", 1, 12000, 3200, 4000, [101, 102], []);
        city.Commercial = 70;
        city.Defense = city.DisasterPrevention = 80;
        city.Wood = 40;
        city.Stone = 20;
        world.Cities.Add(city);
        world.Officers.Add(TestHelpers.Officer(101, "Planner", 1, intelligence: 85));
        world.Officers.Add(TestHelpers.Officer(102, "Builder", 1, intelligence: 85));
        foreach (var officer in world.Officers) officer.Politics = 90;
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101, 102]));
        var (turn, resolver, ai) = CreateServices(world);
        var months = 0;
        while (city.MarketLevel == 0 && months < 18)
        {
            ai.RunSingleCityDecision(1, 1);
            turn.ResolvePendingCommands(resolver);
            turn.AdvanceMonth();
            turn.ApplyMonthlyEconomy();
            months++;
        }
        Assert(city.MarketLevel == 1 && city.Wood == 0 && city.Stone == 0,
            "AI schedules and completes a marketplace from zero progress", $"months={months}, progress={city.MarketProgress}");
        (int stock, int sold, int income) Measure(int level)
        {
            var sample = TestHelpers.World(month: 2);
            var hub = TestHelpers.City(1, "Hub", 1, 1000, 5000, 0, [], []);
            hub.Commercial = 70;
            hub.MarketLevel = level;
            hub.HasMerchant = true;
            sample.Cities.Add(hub);
            sample.Factions.Add(TestHelpers.Faction(1, "AI", false, 0, []));
            var services = CreateServices(sample);
            MarketRules.EnsureMarketInitialized(hub);
            var supply = hub.MerchantFoodStock;
            var amount = MarketRules.GetMaxSale(hub, MarketProductType.Food);
            var sale = services.Resolver.Execute(new CommandRequest { Type = CommandType.Merchant,
                ActorFactionId = 1, SourceCityId = 1, MerchantTradeMode = MerchantTradeMode.SellFood, FoodToSend = amount });
            return (supply, sale.Success ? amount : 0, hub.Gold - 1000);
        }
        var before = Measure(0);
        var after = Measure(city.MarketLevel);
        Console.WriteLine($"AI MARKET months={months} supply/sold/revenue {before} -> {after}");
        Assert(after.stock == before.stock * 120 / 100 && before.sold == 2500 && after.sold == 3000 &&
            after.income > before.income, "Paired market test converts higher quota into actual gross proceeds", "market");
    }
}
