using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunStorageConditionTest()
    {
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
}
