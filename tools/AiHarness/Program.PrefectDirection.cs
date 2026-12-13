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
        var notice = first.FirstOrDefault(item => item.IsAuthorityBlockedNotice);
        Assert(notice != null && notice.AuthorityNoticeOfficerId == 101 && notice.MessageZhHant.Contains("測試城") && notice.MessageZhHant.Contains("金錢不足"),
            "Delegated plan reports city and insufficient gold", $"notice={notice?.MessageZhHant}");
        var repeated = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(!repeated.Any(item => item.IsAuthorityBlockedNotice), "Unchanged blockage is not repeated", $"notices={repeated.Count(item => item.IsAuthorityBlockedNotice)}");
        city.Gold = 1000;
        var recovered = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(!recovered.Any(item => item.IsAuthorityBlockedNotice), "Recovered delegated work clears blockage", $"notices={recovered.Count(item => item.IsAuthorityBlockedNotice)}");
        city.Gold = 0;
        var blockedAgain = services.Resolver.ResolveInternalAffairsSchedules();
        Assert(blockedAgain.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("金錢不足")),
            "A new interruption is reported after recovery", $"notices={blockedAgain.Count(item => item.IsAuthorityBlockedNotice)}");

        var materialWorld = TestHelpers.World(month: 2);
        var materialCity = TestHelpers.City(2, "Materials", 1, 1000, 3000, 1000, new[] { 201 }, Array.Empty<int>());
        materialCity.GranaryProgress = 99;
        materialCity.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        var materialPrefect = TestHelpers.Officer(201, "Prefect", 2);
        materialPrefect.Appointments.Add(OfficerAppointmentRules.Governor);
        materialWorld.Cities.Add(materialCity);
        materialWorld.Officers.Add(materialPrefect);
        materialWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 201, new[] { 201 }));
        materialWorld.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { Id = 1, CityId = 2, OfficerId = 201, IsAuthorizedPlan = true,
            JobType = InternalAffairsJobType.Construction, ConstructionProjectType = ConstructionProjectType.Granary,
            InvestedGold = 100, TotalMonths = 2, RemainingMonths = 2, State = InternalAffairsScheduleState.Active });
        var materialServices = CreateServices(materialWorld);
        var materialResults = materialServices.Resolver.ResolveInternalAffairsSchedules();
        Assert(materialResults.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("原料") && item.MessageZhHant.Contains("木材 40")),
            "Delegated construction reports missing material amounts", $"notices={materialResults.Count(item => item.IsAuthorityBlockedNotice)}");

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
        Assert(exhaustedResults.Any(item => item.IsAuthorityBlockedNotice && item.MessageZhHant.Contains("沒有可採集的資源點")),
            "Delegated resource plan reports exhausted deposits", $"notices={exhaustedResults.Count(item => item.IsAuthorityBlockedNotice)}");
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
