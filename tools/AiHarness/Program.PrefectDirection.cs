using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunPrefectBlockedNoticeTest()
    {
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "PlayerCity", 1, 10, 3000, 1000, new[] { 101 }, Array.Empty<int>());
        city.NameZhHant = "測試城";
        city.Defense = 60;
        var prefect = TestHelpers.Officer(101, "Prefect", 1);
        prefect.Appointments.Add(OfficerAppointmentRules.Governor);
        world.Cities.Add(city);
        world.Officers.Add(prefect);
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        var services = CreateServices(world);
        services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Half);
        services.Resolver.ExecuteSetCityDevelopmentDirection(1, 1, CityDevelopmentDirection.Commerce);
        var first = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(!first.Any(item => item.IsAuthorityBlockedNotice) && city.AuthorityBlockedMonths == 1,
            "First blocked month does not notify", $"months={city.AuthorityBlockedMonths}");
        var sameMonth = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(!sameMonth.Any(item => item.IsAuthorityBlockedNotice) && city.AuthorityBlockedMonths == 1,
            "Repeated resolution in the same month does not advance the counter", $"months={city.AuthorityBlockedMonths}");
        var persisted = System.Text.Json.JsonSerializer.Deserialize<CityData>(System.Text.Json.JsonSerializer.Serialize(city));
        Assert(persisted?.AuthorityBlockedMonths == 1 && persisted.AuthorityBlockedPlanKey == city.AuthorityBlockedPlanKey,
            "Blocked month survives serialization", $"months={persisted?.AuthorityBlockedMonths}");
        var savePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"3kingdom-authority-{Guid.NewGuid():N}.json");
        try
        {
            var repository = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
            var saved = repository.SaveGame(savePath, world, "Authority notice test", 1);
            var loadedWorld = repository.LoadSavedGame(savePath);
            if (loadedWorld != null) loadedWorld.Month = 3;
            var loadedNotices = loadedWorld == null ? new List<CommandResult>() : CreateServices(loadedWorld).Resolver.ResolveInternalAffairsSchedules();
            Assert(saved && loadedNotices.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("金錢不足")),
                "Full save/load preserves first blocked month", $"saved={saved}, notices={loadedNotices.Count(item => item.IsAuthorityBlockedNotice)}");
        }
        finally
        {
            if (System.IO.File.Exists(savePath)) System.IO.File.Delete(savePath);
        }
        world.Month = 3;
        var second = services.Resolver.ResolveInternalAffairsSchedules();
        var notice = second.FirstOrDefault(item => item.IsAuthorityBlockedNotice);
        Assert(notice != null && notice.AuthorityNoticeOfficerId == 101 && notice.MessageZhHant.Contains("測試城") && notice.MessageZhHant.Contains("金錢不足"),
            "Delegated plan reports city and insufficient gold", $"notice={notice?.MessageZhHant}");
        world.Month = 4;
        Assert(EndTurnReview.Collect(world, 1).Any(r => r.AuthorityBlocked && r.Idle.Count == 0),
            "Prefect blockage visible in turn review", "two consecutive months of insufficient gold");
        var repeated = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(!repeated.Any(item => item.IsAuthorityBlockedNotice), "Unchanged blockage is not repeated", $"notices={repeated.Count(item => item.IsAuthorityBlockedNotice)}");
        city.Gold = 1000;
        world.Month = 5;
        var recovered = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(!recovered.Any(item => item.IsAuthorityBlockedNotice), "Recovered delegated work clears blockage", $"notices={recovered.Count(item => item.IsAuthorityBlockedNotice)}");
        city.Gold = 0;
        world.Month = 6;
        Assert(!EndTurnReview.Collect(world, 1).Any(r => r.AuthorityBlocked),
            "Prefect recovery clears turn review warning", "normal work resumed");
        var blockedAgain = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(!blockedAgain.Any(item => item.IsAuthorityBlockedNotice), "A new interruption starts a new count", $"months={city.AuthorityBlockedMonths}");
        world.Month = 7;
        var blockedAgainSecond = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(blockedAgainSecond.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("金錢不足")),
            "A new two-month interruption is reported after recovery", $"notices={blockedAgainSecond.Count(item => item.IsAuthorityBlockedNotice)}");

        var materialWorld = TestHelpers.World(month: 2);
        var materialCity = TestHelpers.City(2, "Materials", 1, 1000, 3000, 1000, new[] { 201 }, Array.Empty<int>());
        materialCity.GranaryProgress = 100;
        materialCity.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        var materialPrefect = TestHelpers.Officer(201, "Prefect", 2);
        materialPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        materialWorld.Cities.Add(materialCity);
        materialWorld.Officers.Add(materialPrefect);
        materialWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 201, new[] { 201 }));
        materialWorld.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { Id = 1, CityId = 2, OfficerId = 201, IsAuthorizedPlan = true,
            JobType = InternalAffairsJobType.Construction, ConstructionProjectType = ConstructionProjectType.Granary,
            InvestedGold = 100, TotalMonths = 3, RemainingMonths = 3, State = InternalAffairsScheduleState.Active });
        var materialServices = CreateServices(materialWorld);
        var materialResults = materialServices.Resolver.ResolveInternalAffairsSchedules();
        Assert(!materialResults.Any(item => item.IsAuthorityBlockedNotice), "First material shortage does not notify", $"notices={materialResults.Count(item => item.IsAuthorityBlockedNotice)}");
        materialWorld.Month = 3;
        materialResults = materialServices.Resolver.ResolveInternalAffairsSchedules();
        Assert(materialResults.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("原料") && item.MessageZhHant.Contains("木材 40")),
            "Delegated construction reports missing material amounts", $"notices={materialResults.Count(item => item.IsAuthorityBlockedNotice)}");

        var partialWorld = TestHelpers.World(month: 2);
        var partialCity = TestHelpers.City(7, "Partial", 1, 1000, 3000, 1000, new[] { 701 }, Array.Empty<int>());
        partialCity.GranaryProgress = 99;
        partialCity.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        var partialPrefect = TestHelpers.Officer(701, "Prefect", 7);
        partialPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        partialWorld.Cities.Add(partialCity);
        partialWorld.Officers.Add(partialPrefect);
        partialWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 701, new[] { 701 }));
        partialWorld.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { Id = 1, CityId = 7, OfficerId = 701, IsAuthorizedPlan = true,
            JobType = InternalAffairsJobType.Construction, ConstructionProjectType = ConstructionProjectType.Granary,
            InvestedGold = 100, TotalMonths = 4, RemainingMonths = 4, State = InternalAffairsScheduleState.Active });
        var partialServices = CreateServices(partialWorld);
        partialServices.Resolver.ResolveInternalAffairsSchedules();
        Assert(partialCity.GranaryProgress == 100 && partialCity.AuthorityBlockedMonths == 0,
            "Construction progress before a material limit counts as progress", $"progress={partialCity.GranaryProgress} blocked={partialCity.AuthorityBlockedMonths}");
        partialWorld.Month = 3;
        partialServices.Resolver.ResolveInternalAffairsSchedules();
        partialWorld.Month = 4;
        var partialNotices = partialServices.Resolver.ResolveInternalAffairsSchedules();
        Assert(partialNotices.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("原料")),
            "Construction alerts only after two months without progress", $"notices={partialNotices.Count(item => item.IsAuthorityBlockedNotice)}");

        var exhaustedWorld = TestHelpers.World(month: 2);
        var exhaustedCity = TestHelpers.City(4, "Exhausted", 1, 1000, 3000, 1000, new[] { 401 }, Array.Empty<int>());
        exhaustedCity.Farm = exhaustedCity.Commercial = exhaustedCity.Defense = exhaustedCity.DisasterPrevention = 100;
        exhaustedCity.DevelopmentDirection = CityDevelopmentDirection.Resources;
        exhaustedCity.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        exhaustedCity.ResourceDeposits.Add(new CityResourceDepositData { Type = StrategicResourceType.Metal, MonthlyYield = 10, RemainingReserve = 0, MaxReserve = 100, SurveyAttempts = 3 });
        var exhaustedPrefect = TestHelpers.Officer(401, "Prefect", 4);
        exhaustedPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        exhaustedWorld.Cities.Add(exhaustedCity);
        exhaustedWorld.Officers.Add(exhaustedPrefect);
        exhaustedWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 401, new[] { 401 }));
        var exhaustedServices = CreateServices(exhaustedWorld);
        var exhaustedResults = exhaustedServices.Resolver.ResolveInternalAffairsSchedules();
        exhaustedWorld.Month = 3;
        exhaustedResults = exhaustedServices.Resolver.ResolveInternalAffairsSchedules();
        Assert(exhaustedResults.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("沒有可採集的資源點")),
            "Delegated resource plan reports exhausted deposits", $"notices={exhaustedResults.Count(item => item.IsAuthorityBlockedNotice)}");

        var multiWorld = TestHelpers.World(month: 2);
        multiWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101, 201 }));
        multiWorld.Factions.Add(TestHelpers.Faction(2, "AI", false, 301, new[] { 301 }));
        foreach (var (id, owner, officerId) in new[] { (1, 1, 101), (2, 1, 201), (3, 2, 301), (4, 1, 0) })
        {
            var officerIds = officerId == 0 ? Array.Empty<int>() : new[] { officerId };
            var testCity = TestHelpers.City(id, $"City{id}", owner, 0, 3000, 1000, officerIds, Array.Empty<int>());
            testCity.Defense = 60;
            testCity.PrefectAuthorizationType = PrefectAuthorizationType.Half;
            multiWorld.Cities.Add(testCity);
            if (officerId == 0) continue;
            var testPrefect = TestHelpers.Officer(officerId, $"Prefect{officerId}", id);
            testPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
            multiWorld.Officers.Add(testPrefect);
        }
        var multiServices = CreateServices(multiWorld);
        multiServices.Resolver.ResolveInternalAffairsSchedules();
        multiWorld.Month = 3;
        var notices = multiServices.Resolver.ResolveInternalAffairsSchedules().Where(item => item.IsAuthorityBlockedNotice).ToList();
        Assert(notices.Count == 3 && notices.Any(item => item.AuthorityNoticeOfficerId == 101) && notices.Any(item => item.AuthorityNoticeOfficerId == 201) &&
               notices.Any(item => item.AuthorityNoticeOfficerId == 0 && item.MessageEn.Contains("No prefect")) && notices.All(item => item.AuthorityNoticeOfficerId != 301),
            "Multiple cities identify their own prefect and exclude AI", $"notices={notices.Count}");

        var resumeWorld = TestHelpers.World(month: 2);
        var resumeCity = TestHelpers.City(5, "Resume", 1, 1000, 3000, 1000, new[] { 501 }, Array.Empty<int>());
        resumeCity.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        var busyPrefect = TestHelpers.Officer(501, "Busy", 5);
        busyPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        resumeWorld.Cities.Add(resumeCity);
        resumeWorld.Officers.Add(busyPrefect);
        resumeWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 501, new[] { 501 }));
        resumeWorld.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { Id = 1, CityId = 5, OfficerId = 501, JobType = InternalAffairsJobType.Farm,
            InvestedGold = 1, TotalMonths = 3, RemainingMonths = 3, State = InternalAffairsScheduleState.Active });
        resumeWorld.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { Id = 2, CityId = 5, IsAuthorizedPlan = true, JobType = InternalAffairsJobType.Commercial,
            InvestedGold = 70, TotalMonths = 3, RemainingMonths = 2, State = InternalAffairsScheduleState.Paused, InterruptedReason = "insufficient_gold" });
        var resumeServices = CreateServices(resumeWorld);
        resumeServices.Resolver.ResolveInternalAffairsSchedules();
        resumeWorld.Month = 3;
        var resumeNotices = resumeServices.Resolver.ResolveInternalAffairsSchedules().Where(item => item.IsAuthorityBlockedNotice).ToList();
        Assert(resumeNotices.Any(item => item.MessageEn.Contains("no officer") && !item.MessageEn.Contains("Insufficient gold")),
            "Paused plan reports unavailable officer after gold recovers", $"notice={resumeNotices.FirstOrDefault()?.MessageEn}");

        var changeWorld = TestHelpers.World(month: 2);
        var changeCity = TestHelpers.City(6, "Changed", 1, 0, 3000, 1000, new[] { 601 }, Array.Empty<int>());
        changeCity.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        var changePrefect = TestHelpers.Officer(601, "Prefect", 6);
        changePrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        changeWorld.Cities.Add(changeCity);
        changeWorld.Officers.Add(changePrefect);
        changeWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 601, new[] { 601 }));
        changeWorld.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { Id = 3, CityId = 6, IsAuthorizedPlan = true, JobType = InternalAffairsJobType.Commercial,
            InvestedGold = 70, TotalMonths = 3, RemainingMonths = 2, State = InternalAffairsScheduleState.Paused, InterruptedReason = "insufficient_gold" });
        var changeServices = CreateServices(changeWorld);
        var firstReason = changeServices.Resolver.ResolveInternalAffairsSchedules();
        changeWorld.Month = 3;
        changeCity.Gold = 1000;
        changePrefect.LastAssignedYear = changeWorld.Year;
        changePrefect.LastAssignedMonth = changeWorld.Month;
        var changedReason = changeServices.Resolver.ResolveInternalAffairsSchedules();
        Assert(!firstReason.Any(item => item.IsAuthorityBlockedNotice) && changedReason.Any(item => item.IsAuthorityBlockedNotice && item.MessageEn.Contains("no officer")),
            "Two blocked months with different reasons report the latest reason", $"notices={changedReason.Count(item => item.IsAuthorityBlockedNotice)}");

        var trackingType = typeof(TurnManager).Assembly.GetType("ThreeKingdom.Core.AuthorityBlockTrackingRules")!;
        var record = trackingType.GetMethod("Record", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var trackedCity = new CityData { OwnerFactionId = 1 };
        var december = (bool)record.Invoke(null, new object[] { trackedCity, 184, 12, "Commercial:None" })!;
        var reloaded = System.Text.Json.JsonSerializer.Deserialize<CityData>(System.Text.Json.JsonSerializer.Serialize(trackedCity))!;
        var january = (bool)record.Invoke(null, new object[] { reloaded, 185, 1, "Commercial:None" })!;
        var february = (bool)record.Invoke(null, new object[] { reloaded, 185, 2, "Commercial:None" })!;
        Assert(!december && january && !february && reloaded.AuthorityBlockedNotified,
            "Two consecutive months cross year and survive save/load without repeated notices", $"dec={december} jan={january} feb={february}");
        var differentPlan = (bool)record.Invoke(null, new object[] { reloaded, 185, 3, "Farm:None" })!;
        Assert(!differentPlan && reloaded.AuthorityBlockedMonths == 1, "Changing plan starts a new blocked-month count", $"months={reloaded.AuthorityBlockedMonths}");
    }

    private static void RunPrefectDirectionTest()
    {
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "City", 1, 3000, 3000, 1000, new[] { 101 }, Array.Empty<int>());
        city.Defense = 60;
        var prefect = TestHelpers.Officer(101, "Prefect", 1);
        prefect.Appointments.Add(OfficerAppointmentRules.Governor);
        world.Cities.Add(city);
        world.Officers.Add(prefect);
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        var services = CreateServices(world);
        var authorized = services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Half);
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        foreach (var direction in Enum.GetValues<CityDevelopmentDirection>())
        {
            var result = services.Resolver.ExecuteSetCityDevelopmentDirection(1, 1, direction);
            locale.SetLanguage(GameLanguage.TraditionalChinese);
            var zh = locale.GetDirectionName(direction);
            locale.SetLanguage(GameLanguage.English);
            var en = locale.GetDirectionName(direction);
            Assert(result.Success && zh != en && !string.IsNullOrWhiteSpace(zh) && !string.IsNullOrWhiteSpace(en) &&
                result.MessageZhHant.Contains(zh) && result.MessageEn.Contains(en),
                "Direction labels match localized command results", $"{direction}: {zh}/{en}");
        }
        var chosen = services.Resolver.ExecuteSetCityDevelopmentDirection(1, 1, CityDevelopmentDirection.Commerce);
        services.Turn.ResolvePendingCommands(services.Resolver);
        Assert(authorized.Success && chosen.Success, "Direction authorization", $"authorized={authorized.Success} chosen={chosen.Success}");
        Assert(city.DevelopmentDirection == CityDevelopmentDirection.Commerce && city.PrefectPlanJobType == InternalAffairsJobType.Commercial,
            "Direction chooses commercial work", $"direction={city.DevelopmentDirection} job={city.PrefectPlanJobType}");
        var activePlan = world.InternalAffairsSchedules.First(schedule => schedule.IsAuthorizedPlan && schedule.CityId == city.Id);
        var change = services.Resolver.ExecuteSetCityDevelopmentDirection(1, 1, CityDevelopmentDirection.Agriculture);
        Assert(change.Success && activePlan.State == InternalAffairsScheduleState.Active && city.PrefectPlanJobType == InternalAffairsJobType.Commercial,
            "Changing direction preserves active plan", $"state={activePlan.State}");
        services.Resolver.ExecuteSetCityDevelopmentDirection(1, 1, CityDevelopmentDirection.Commerce);
        var denied = services.Resolver.ExecuteSetCityDevelopmentDirection(2, 1, CityDevelopmentDirection.Fortress);
        Assert(!denied.Success && city.DevelopmentDirection == CityDevelopmentDirection.Commerce, "Direction rejects another faction", $"success={denied.Success}");
        var json = System.Text.Json.JsonSerializer.Serialize(city);
        var loaded = System.Text.Json.JsonSerializer.Deserialize<CityData>(json);
        Assert(loaded?.DevelopmentDirection == city.DevelopmentDirection && loaded.PrefectAuthorizationType == PrefectAuthorizationType.Half,
            "Direction serialization", $"direction={loaded?.DevelopmentDirection}");
        var legacy = System.Text.Json.JsonSerializer.Deserialize<CityData>("{\"PrefectAuthorizationType\":3,\"DevelopmentDirection\":2}");
        Assert(legacy?.PrefectAuthorizationType == PrefectAuthorizationType.Half && legacy.DevelopmentDirection == CityDevelopmentDirection.Commerce,
            "Legacy direction authorization maps to half", $"mode={legacy?.PrefectAuthorizationType}");
        var planning = typeof(TurnManager).Assembly.GetType("ThreeKingdom.Core.InternalAffairsPlanningRules")!;
        var chooseJob = planning.GetMethod("ChooseAuthorizedPlanJob", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var directionRules = typeof(TurnManager).Assembly.GetType("ThreeKingdom.Core.CityDevelopmentDirectionRules")!;
        var chooseDirection = directionRules.GetMethod("Choose", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var otherWorld = TestHelpers.World(month: 2);
        var other = TestHelpers.City(2, "Other", 2, 3000, 3900, 1000, Array.Empty<int>(), Array.Empty<int>());
        other.Defense = 60;
        other.Wood = 100;
        other.Stone = 100;
        other.DevelopmentDirection = CityDevelopmentDirection.Agriculture;
        var job = (InternalAffairsJobType?)chooseJob.Invoke(null, new object?[] { otherWorld, other, null });
        Assert(job == InternalAffairsJobType.Construction, "Agriculture builds granary when nearly full", $"job={job}");
        other.Wood = 0;
        job = (InternalAffairsJobType?)chooseJob.Invoke(null, new object?[] { otherWorld, other, null });
        Assert(job == InternalAffairsJobType.Farm, "Granary needs materials", $"job={job}");
        other.Food = 200;
        job = (InternalAffairsJobType?)chooseJob.Invoke(null, new object?[] { otherWorld, other, null });
        Assert(job == InternalAffairsJobType.Farm, "Food emergency overrides direction", $"job={job}");
        var selected = (CityDevelopmentDirection)chooseDirection.Invoke(null, new object[] { otherWorld, other })!;
        Assert(selected == CityDevelopmentDirection.Agriculture, "Automatic direction handles food shortage", $"direction={selected}");

        other.Food = 3000;
        other.Farm = 100;
        other.Commercial = 100;
        other.Defense = 100;
        other.DisasterPrevention = 100;
        other.DevelopmentDirection = CityDevelopmentDirection.Workshop;
        other.Metal = 0;
        other.Stone = 0;
        other.ResourceDeposits.Add(new CityResourceDepositData { Type = StrategicResourceType.Wood, MonthlyYield = 10, RemainingReserve = 100, MaxReserve = 100 });
        job = (InternalAffairsJobType?)chooseJob.Invoke(null, new object?[] { otherWorld, other, null });
        Assert(job == InternalAffairsJobType.Extraction, "Workshop gathers available missing material", $"job={job}");
        other.Wood = 500;
        job = (InternalAffairsJobType?)chooseJob.Invoke(null, new object?[] { otherWorld, other, null });
        Assert(job == null, "Prefect avoids capped or unaffordable work", $"job={job}");
        other.ResourceDeposits.Clear();
        other.DevelopmentDirection = CityDevelopmentDirection.Resources;
        other.ResourceDeposits.Add(new CityResourceDepositData { Type = StrategicResourceType.Metal, MonthlyYield = 10, RemainingReserve = 0, MaxReserve = 100 });
        job = (InternalAffairsJobType?)chooseJob.Invoke(null, new object?[] { otherWorld, other, null });
        Assert(job == InternalAffairsJobType.Survey, "Resource direction surveys depleted deposit", $"job={job}");

        var gatheringWorld = TestHelpers.World(month: 2);
        var gatheringCity = TestHelpers.City(3, "Workshop", 1, 3000, 3000, 1000, new[] { 301 }, Array.Empty<int>());
        gatheringCity.Defense = 60;
        gatheringCity.ResourceDeposits.Add(new CityResourceDepositData { Type = StrategicResourceType.Wood, MonthlyYield = 10, RemainingReserve = 100, MaxReserve = 100 });
        var gatheringPrefect = TestHelpers.Officer(301, "Prefect", 3);
        gatheringPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        gatheringWorld.Cities.Add(gatheringCity);
        gatheringWorld.Officers.Add(gatheringPrefect);
        gatheringWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 301, new[] { 301 }));
        var gatheringServices = CreateServices(gatheringWorld);
        gatheringServices.Resolver.ExecuteAuthorizePrefect(1, 3, PrefectAuthorizationType.Half);
        gatheringServices.Resolver.ExecuteSetCityDevelopmentDirection(1, 3, CityDevelopmentDirection.Workshop);
        gatheringServices.Turn.ResolvePendingCommands(gatheringServices.Resolver);
        Assert(gatheringCity.Wood > 0 && gatheringCity.ResourceDeposits[0].RemainingReserve < 100,
            "Delegated workshop actually gathers and consumes deposit", $"wood={gatheringCity.Wood}, reserve={gatheringCity.ResourceDeposits[0].RemainingReserve}");

        var aiCity = TestHelpers.City(2, "AI", 2, 3000, 1000, 1000, new[] { 201 }, Array.Empty<int>());
        aiCity.Defense = 60;
        var aiPrefect = TestHelpers.Officer(201, "AI prefect", 2);
        aiPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        world.Cities.Add(aiCity);
        world.Officers.Add(aiPrefect);
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 201, new[] { 201 }));
        services.Turn.ResolvePendingCommands(services.Resolver);
        Assert(aiCity.DevelopmentDirection == CityDevelopmentDirection.Agriculture && aiCity.PrefectPlanJobType == InternalAffairsJobType.Farm,
            "AI prefect uses automatic direction", $"direction={aiCity.DevelopmentDirection} job={aiCity.PrefectPlanJobType}");
    }
}
