using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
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
