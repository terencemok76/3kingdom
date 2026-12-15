using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunStorageConditionTest()
    {
        RunRepairSupplyTest();
        RunRepairAidTest();
        RunRepairDeliveryReportTest();
        RunFacilitySupplyTest();
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "Depot", 1, 3000, 30000, 1000, [101], []);
        city.GranaryLevel = 5;
        city.ResourceDepotLevel = 2;
        city.Defense = 60;
        city.ResourceDepotProgress = 62;
        var prefect = TestHelpers.Officer(101, "Prefect", 1);
        prefect.Appointments.Add(OfficerAppointmentRules.Governor);
        world.Cities.Add(city);
        world.Officers.Add(prefect);
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, [101]));
        var services = CreateServices(world);
        StorageConditionRules.OnCapture(city);
        StorageConditionRules.OnEvent(city, MonthlyCityEventType.Flooding, 0.5);
        StorageConditionRules.OnEvent(city, MonthlyCityEventType.BumperHarvest, 1);
        Assert(city.GranaryHealth == 60 && city.HorseStableHealth == 100 && city.ResourceDepotHealth == 60 &&
            MarketRules.GetCapacity(city, MarketProductType.Wood) == 1100 && city.Food == 30000,
            "Capture and mitigated flood affect built storage only", $"health={city.GranaryHealth}");
        var loss = MarketRules.ApplyMonthlyStorageLoss(city);
        Assert(loss.Food == 10000 && city.Food == 20000 && !MarketRules.ApplyMonthlyStorageLoss(city).HasLoss,
            "Only surplus is lost once", $"food={city.Food}");
        city.Wood = 16;
        city.Stone = 12;
        city.Gold = 100;
        services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Half);
        services.Resolver.ExecuteSetCityDevelopmentDirection(1, 1, CityDevelopmentDirection.Commerce);
        services.Turn.ResolvePendingCommands(services.Resolver);
        Assert(city.GranaryHealth == 100 && city.GranaryLevel == 5 && city.Wood == 0 && city.Stone == 0 && city.Gold == 0,
            "Prefect repairs maximum level storage for one month before commerce", $"health={city.GranaryHealth}, gold={city.Gold}");
        StorageConditionRules.OnEvent(city, MonthlyCityEventType.Fire, 1);
        StorageConditionRules.OnEvent(city, MonthlyCityEventType.Earthquake, 1);
        var copy = System.Text.Json.JsonSerializer.Deserialize<CityData>(System.Text.Json.JsonSerializer.Serialize(city))!;
        Assert(copy.ResourceDepotHealth == 0 && MarketRules.GetCapacity(copy, MarketProductType.Metal) == 500,
            "Ruined depot retains base capacity across serialization", $"health={copy.ResourceDepotHealth}");
        RunStorageAdviceTest(copy);
        copy.Wood = 50;
        copy.Metal = 25;
        copy.Stone = 34;
        var project = ConstructionProjectType.ResourceDepot;
        var blocked = ConstructionRules.ApplyProgress(copy, project, 120);
        Assert(blocked.WaitingForMaterials && copy.Wood == 50 && copy.ResourceDepotHealth == 0,
            "Missing stone prevents rebuild without partial material spend", $"wood={copy.Wood}");
        copy.Stone++;
        var restored = ConstructionRules.ApplyProgress(copy, project, 120);
        Assert(restored.Restored && copy.ResourceDepotHealth == 100 && copy.ResourceDepotLevel == 2 &&
            copy.ResourceDepotProgress == 62 && copy.Wood + copy.Stone + copy.Metal == 0,
            "Rebuilding preserves previous upgrade work and spends one level of materials", $"health={copy.ResourceDepotHealth}");
    }

    private static void RunFacilitySupplyTest()
    {
        foreach (var mode in new[] { "player", "ai", "upgrade", "reserve", "stock", "manual", "early", "inbound", "neighbor" })
        {
            var world = TestHelpers.World(month: 2);
            var city = TestHelpers.City(1, "Target", 1, 3000, 4200, 1000, [101], [2]);
            var donor = TestHelpers.City(2, "Donor", 1, 0, 3000, 1000, [102], [1]);
            world.Cities.AddRange([city, donor]);
            foreach (var c in world.Cities)
            {
                c.Defense = 60;
                var governor = TestHelpers.Officer(c.Id + 100, "Governor", c.Id);
                governor.Appointments.Add(OfficerAppointmentRules.Governor);
                world.Officers.Add(governor);
            }
            world.Factions.Add(TestHelpers.Faction(1, "Owner", mode != "ai", 101, [101, 102]));
            var services = CreateServices(world);
            city.GranaryLevel = mode == "upgrade" ? 1 : 0;
            if (mode == "upgrade") city.Food = 8000;
            city.GranaryProgress = mode == "early" ? 0 : (city.GranaryLevel + 1) * 100 - 1;
            city.Wood = 37;
            city.Stone = 28;
            city.HasMerchant = mode != "neighbor";
            city.MarketInitialized = true;
            city.MerchantWoodStock = city.MerchantStoneStock = 80;
            donor.Wood = donor.Stone = 100;
            var price = MarketRules.GetBuyUnitPrice(city, MarketProductType.Wood) * 3 +
                MarketRules.GetBuyUnitPrice(city, MarketProductType.Stone) * 2;
            city.Gold = 800 + price;
            if (mode == "neighbor") donor.PrefectAuthorizationType = PrefectAuthorizationType.Full;
            if (mode == "manual")
                services.Resolver.ScheduleInternalAffairs(1, 1, 101, InternalAffairsJobType.Construction, 1, ConstructionProjectType.Granary);
            else if (mode != "ai")
                services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Full);
            if (mode == "reserve") city.Gold--;
            if (mode == "stock") city.MerchantStoneStock = 1;
            if (mode == "inbound")
                services.Resolver.Execute(new CommandRequest { Type = CommandType.Move, SourceCityId = 2,
                    TargetCityId = 1, ActorFactionId = 1, WoodToSend = 3, StoneToSend = 2 });
            var initialGold = city.Gold;
            services.Turn.ResolvePendingCommands(services.Resolver);
            var detail = $"{mode} gold={city.Gold}, level={city.GranaryLevel}, progress={city.GranaryProgress}, stock={city.MerchantWoodStock}";
            if (mode is "ai" or "player" or "upgrade")
                Assert(city.GranaryLevel == (mode == "upgrade" ? 2 : 1) && city.Gold == 700 &&
                    city.Wood == 0 && city.Stone == 0 && city.MerchantWoodStock == 77 && city.MerchantStoneStock == 78 &&
                    city.PrefectPlanRemainingMonths == 0, "Exact shortfall bought once at completion", detail);
            else if (mode is "inbound" or "neighbor")
            {
                Assert(city.Wood == 40 && city.Stone == 30 && city.MerchantWoodStock == 80 && donor.Wood == 97 &&
                    world.PendingRepairAidDeliveries.Count(d => d.Construction) == (mode == "neighbor" ? 1 : 0),
                    "Existing or automatic shipment avoids duplicate purchase", detail);
                world.Month++;
                services.Turn.ResolvePendingCommands(services.Resolver);
                Assert(city.GranaryLevel == 1 && city.MerchantWoodStock == 80, "Shipment supplies construction", mode);
            }
            else
            {
                Assert(city.GranaryLevel == 0 && city.MerchantWoodStock == 80 && city.Wood == 37 &&
                    city.Gold == initialGold - 100 && city.GranaryProgress > 0, "No advance, partial or manual purchase", detail);
                if (mode is "stock" or "reserve")
                {
                    world.Month++;
                    services.Turn.ResolvePendingCommands(services.Resolver);
                    Assert(city.Gold == initialGold - 100 && city.GranaryProgress == 100 && city.MerchantWoodStock == 80,
                        "No charge while construction is blocked at completion", mode);
                }
            }
        }
    }

    private static void RunRepairAidTest()
    {
        foreach (var mode in new[] { "full", "half", "ai", "manual", "unsafe", "reserve", "foreign", "inbound", "outbound", "partial", "merchant", "competing" })
        {
            var world = TestHelpers.World(month: 2);
            var target = TestHelpers.City(1, "Target", 1, 100, 3000, 1000, [101], [2]);
            var donor = TestHelpers.City(2, "Source", 1, 0, 3000, 1000, [102], [1, 3]);
            var other = TestHelpers.City(3, "Other", 1, 100, 3000, 1000, [103], [2]);
            world.Cities.AddRange([target, donor, other]);
            foreach (var c in world.Cities)
            {
                c.Defense = 60;
                var officer = TestHelpers.Officer(100 + c.Id, "Prefect", c.Id);
                officer.Appointments.Add(OfficerAppointmentRules.Governor);
                world.Officers.Add(officer);
            }
            world.Factions.Add(TestHelpers.Faction(1, "Owner", mode != "ai", 101, [101, 102, 103]));
            var services = CreateServices(world);
            target.HasMerchant = mode == "merchant";
            target.GranaryLevel = 1;
            target.GranaryHealth = 70;
            target.Wood = 2;
            target.Stone = 0;
            donor.Wood = 60;
            donor.Stone = 44;
            if (mode == "manual") donor.PrefectAuthorizationType = PrefectAuthorizationType.Half;
            else if (mode != "ai") donor.PrefectAuthorizationType = PrefectAuthorizationType.Full;
            if (mode == "unsafe") donor.Loyalty = 20;
            if (mode == "reserve") donor.Stone--;
            if (mode == "foreign") donor.OwnerFactionId = 2;
            if (mode == "merchant") target.Gold = 1000;
            if (mode == "competing")
            {
                other.GranaryLevel = 1;
                other.GranaryHealth = 70;
                other.PrefectAuthorizationType = PrefectAuthorizationType.Half;
                other.Wood = 2;
                other.Stone = 0;
                other.HasMerchant = false;
            }
            if (mode is "partial" or "inbound" or "outbound")
                services.Resolver.Execute(new CommandRequest
                {
                    Type = CommandType.Move, ActorFactionId = 1, SourceCityId = 2,
                    TargetCityId = mode == "outbound" ? 3 : 1, WoodToSend = mode == "inbound" ? 10 : 3,
                    StoneToSend = mode == "inbound" ? 9 : 0
                });
            if (mode != "ai")
                services.Resolver.ExecuteAuthorizePrefect(1, 1, mode == "half" ? PrefectAuthorizationType.Half : PrefectAuthorizationType.Full);

            var logs = services.Turn.ResolvePendingCommands(services.Resolver);
            var orders = logs.Where(r => r.MessageEn.Contains("Supplies for")).ToList();
            if (mode is "full" or "partial" or "inbound" or "ai")
            {
                var delivery = world.PendingRepairAidDeliveries.SingleOrDefault();
                Assert(mode is "inbound" or "ai" ? delivery == null :
                    delivery is { SourceCityId: 2, TargetCityId: 1, Project: ConstructionProjectType.Granary, Rebuild: false, Stone: 9 } &&
                    delivery.Wood == (mode == "partial" ? 7 : 10),
                    "Only player prefect cargo is counted, excluding manual shipments", $"mode={mode}, delivery={delivery}");
            }
            var detail = $"mode={mode}, orders={orders.Count}, target={target.Wood}/{target.Stone}, donor={donor.Wood}/{donor.Stone}";
            if (mode is "manual" or "unsafe" or "reserve" or "foreign" or "outbound" or "merchant")
            {
                Assert(orders.Count == 0 && donor.Stone == (mode == "reserve" ? 43 : 44) &&
                    (mode != "merchant" || target.GranaryHealth == 100), "Repair aid respects permission, safety, stock and local supply", detail);
                continue;
            }
            Assert(orders.Count == (mode == "inbound" ? 0 : 1) && orders.All(o => o.IsPlayerRelated == (mode != "ai")) &&
                target.Wood == 12 && target.Stone == 9 && donor.Wood == 50 && donor.Stone == 35 &&
                target.Gold == 100 && target.GranaryHealth == 70 && donor.Troops == 1000 && donor.OfficerIds.Contains(102),
                "Repair aid arrives after work and only covers uncommitted shortage", detail);
            world.Month++;
            services.Turn.ResolvePendingCommands(services.Resolver);
            Assert(target.GranaryHealth == 100 && target.Wood == 0 && target.Stone == 0 && target.Gold == 0 &&
                donor.Wood == 50 && donor.Stone == 35, "Supplied repair finishes next month without double shipment", detail);
        }
    }

    private static void RunRepairDeliveryReportTest()
    {
        var world = TestHelpers.World(month: 2);
        var target = TestHelpers.City(1, "Target", 1, 500, 3000, 1000, [101], [2]);
        var source = TestHelpers.City(2, "Source", 1, 500, 3000, 1000, [], [1]);
        world.Cities.AddRange([target, source]);
        world.Officers.Add(TestHelpers.Officer(101, "Owner", 1));
        world.Factions.Add(TestHelpers.Faction(1, "Owner", true, 101, [101]));
        target.ResourceDepotLevel = 1;
        target.ResourceDepotHealth = 0;
        source.Wood = 50;
        source.Metal = 25;
        target.Wood = target.Metal = 0;
        var services = CreateServices(world);
        var order = new CommandRequest
        {
            Type = CommandType.Move, SourceCityId = 2, TargetCityId = 1, ActorFactionId = 1,
            RepairAidProject = ConstructionProjectType.ResourceDepot, WoodToSend = 50, MetalToSend = 25,
            ForceCaravanAmbushForDebug = true
        };
        services.Resolver.Execute(order);
        Assert(world.PendingRepairAidDeliveries.Count == 0, "Scheduling alone creates no receipt", "scheduled");
        target.OwnerFactionId = 2;
        services.Turn.ResolvePendingCommands(services.Resolver);
        Assert(world.PendingRepairAidDeliveries.Count == 0 && source.Wood == 50,
            "Cancelled aid has no receipt or charge", $"wood={source.Wood}");
        target.OwnerFactionId = 1;
        services.Resolver.Execute(order);
        services.Turn.ResolvePendingCommands(services.Resolver);
        var copy = System.Text.Json.JsonSerializer.Deserialize<WorldState>(System.Text.Json.JsonSerializer.Serialize(world))!;
        var turn = CreateServices(copy).Turn;
        var report = turn.ApplyMonthlyEconomy();
        var delivery = report.PlayerRepairAidDeliveries.SingleOrDefault();
        Assert(delivery != null && delivery.Rebuild && delivery.Wood == target.Wood && delivery.Metal == target.Metal &&
            delivery.Wood is > 0 and < 50 && delivery.Metal is > 0 and < 25,
            "Serialized receipt records actual cargo after losses", $"delivery={delivery}");
        if (delivery != null)
        {
            var locale = new LocalizationService();
            locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
            var zh = locale.FormatRepairAidDelivery(copy, delivery);
            locale.SetLanguage(GameLanguage.English);
            var en = locale.FormatRepairAidDelivery(copy, delivery);
            Assert(zh.Contains("資源倉庫重建") && zh.Contains($"木材 {target.Wood}、金屬 {target.Metal}") && !zh.Contains("石材") &&
                en.Contains("Source → Target") && en.Contains($"Wood {target.Wood}, Metal {target.Metal}") && !en.Contains("Stone"),
                "Bilingual receipt shows purpose, route and delivered goods", $"{zh} / {en}");
        }
        copy.Month++;
        Assert(turn.ApplyMonthlyEconomy().PlayerRepairAidDeliveries.Count == 0 && report.PlayerRepairAidDeliveries.Count == 1,
            "Delivery appears in exactly one monthly report", "next month");
    }

    private static void RunRepairSupplyTest()
    {
        foreach (var player in new[] { true, false })
        {
            var world = TestHelpers.World(month: 2);
            var city = TestHelpers.City(1, "Repair", 1, 3000, 3000, 1000, [101], []);
            var prefect = TestHelpers.Officer(101, "Prefect", 1);
            prefect.Appointments.Add(OfficerAppointmentRules.Governor);
            world.Cities.Add(city);
            world.Officers.Add(prefect);
            world.Factions.Add(TestHelpers.Faction(1, "Owner", player, 101, [101]));
            var services = CreateServices(world);
            city.Defense = 60;
            city.GranaryLevel = 5;
            city.GranaryHealth = 70;
            city.Wood = 10;
            city.Stone = 6;
            city.HasMerchant = true;
            city.MarketInitialized = true;
            city.MerchantWoodStock = 50;
            city.MerchantStoneStock = 50;
            var project = ConstructionProjectType.Granary;
            var total = 100 + 2 * MarketRules.GetBuyUnitPrice(city, MarketProductType.Wood)
                            + 3 * MarketRules.GetBuyUnitPrice(city, MarketProductType.Stone);
            city.Gold = total - 1;
            Assert(StorageConditionRules.PurchaseBlock(city, project, 100)?.Code == "gold", "Repair must retain work gold", $"gold={city.Gold}");
            city.Gold++;
            city.ResourceDeposits.Add(new CityResourceDepositData { Type = StrategicResourceType.Wood, MonthlyYield = 10, RemainingReserve = 100, MaxReserve = 100 });
            city.DevelopmentDirection = CityDevelopmentDirection.Commerce;
            Assert(InternalAffairsPlanningRules.ChooseAuthorizedPlanJob(world, city, prefect) == InternalAffairsJobType.Extraction,
                "Gather repair supplies before buying or pursuing commerce", $"player={player}");
            if (player)
            {
                services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Half);
                services.Resolver.ResolveInternalAffairsSchedules();
                Assert(city.Wood >= 12 && city.MerchantWoodStock == 50 && city.Gold == total - 75 &&
                    city.GranaryHealth == 70, "Gathering uses one month and leaves market untouched", $"wood={city.Wood}, gold={city.Gold}");
                world.Month++;
                city.Wood = 10;
                city.Gold = total;
            }
            city.ResourceDeposits.Clear();
            if (player) services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Full);
            if (player)
            {
                city.MerchantStoneStock = 2;
                services.Resolver.ResolveInternalAffairsSchedules();
                Assert(city.Gold == total && city.Wood == 10 && city.MerchantWoodStock == 50 && city.GranaryHealth == 70 &&
                    city.PrefectPlanRemainingMonths == 1, "Stock change prevents partial purchase or false completion", $"gold={city.Gold}");
                world.Month++;
                var notice = services.Resolver.ResolveInternalAffairsSchedules().SingleOrDefault(r => r.IsAuthorityBlockedNotice);
                Assert(notice != null && notice.MessageZhHant.Contains("糧倉") && notice.MessageZhHant.Contains("商人存貨不足") &&
                    city.Gold == total, "Second blocked month identifies facility and merchant shortage", notice?.MessageZhHant ?? "No notice");
                city.MerchantStoneStock = 50;
                world.Month++;
            }
            var results = services.Resolver.ResolveInternalAffairsSchedules();
            Assert(city.GranaryHealth == 100 && city.Gold == 0 && city.Wood == 0 && city.Stone == 0 &&
                city.MerchantWoodStock == 48 && city.MerchantStoneStock == 47 && results.All(r => r.IsPlayerRelated == player),
                "Delegated repair pays exact market shortfall and work once", $"player={player}, gold={city.Gold}, health={city.GranaryHealth}, logs={string.Join("/", results.Select(r => r.MessageEn))}");
        }
    }

    private static void RunStorageAdviceTest(CityData city)
    {
        var world = TestHelpers.World(month: 2);
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var depot = ConstructionProjectType.ResourceDepot;
        var wood = new MarketStorageLoss(0, 0, 0, 10, 0);
        string Advice() => locale.FormatStorageLossAdvice(world, city, wood, "10");
        var advice = Advice();
        Assert(advice.Contains("資源倉庫") && advice.Contains("安排重建"), "Ruined storage suggests rebuilding", advice);
        var job = new InternalAffairsScheduleData
        {
            CityId = city.Id, JobType = InternalAffairsJobType.Construction, ConstructionProjectType = depot
        };
        world.InternalAffairsSchedules.Add(job);
        advice = Advice();
        Assert(advice.Contains("已安排重建") &&
            StorageConditionRules.LossAdviceTarget(world, city, wood with { Food = 1 }) == ConstructionProjectType.Granary,
            "Pending rebuild is acknowledged while unassigned damage takes priority", advice);
        job.State = InternalAffairsScheduleState.Paused;
        advice = Advice();
        Assert(advice.Contains("重建已暫停") && advice.Contains("復工"), "Paused rebuild suggests resuming", advice);
        locale.SetLanguage(GameLanguage.English);
        Assert(Advice().Contains("Rebuild paused"), "English rebuild status", Advice());
        var granaryHealth = city.GranaryHealth;
        city.GranaryHealth = 100;
        var food = new MarketStorageLoss(1, 0, 0, 0, 0);
        advice = locale.FormatStorageLossAdvice(world, city, food, "1");
        Assert(advice == locale.Format("fmt.monthly_advisor_storage_loss", locale.GetCityName(city), "1"),
            "Depot damage does not trigger repair advice for food loss", advice);
        city.GranaryHealth = granaryHealth;
    }
}
