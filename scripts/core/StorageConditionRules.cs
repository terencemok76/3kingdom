using System;
using ThreeKingdom.Data;
using Project = ThreeKingdom.Data.ConstructionProjectType;

namespace ThreeKingdom.Core;

internal static class StorageConditionRules
{
    internal static readonly Project[] Facilities = [Project.Granary, Project.HorseStable, Project.ResourceDepot];

    internal static int Health(CityData city, Project project) => project switch
    {
        Project.Granary when city.GranaryLevel > 0 => Math.Clamp(city.GranaryHealth, 0, 100),
        Project.HorseStable when city.HorseStableLevel > 0 => Math.Clamp(city.HorseStableHealth, 0, 100),
        Project.ResourceDepot when city.ResourceDepotLevel > 0 => Math.Clamp(city.ResourceDepotHealth, 0, 100),
        _ => 100
    };

    private static void SetHealth(CityData city, Project project, int health)
    {
        switch (project)
        {
            case Project.Granary: city.GranaryHealth = health; break;
            case Project.HorseStable: city.HorseStableHealth = health; break;
            case Project.ResourceDepot: city.ResourceDepotHealth = health; break;
        }
    }

    internal static int Bonus(CityData city, Project project, int perLevel) =>
        ConstructionRules.GetLevel(city, project) * perLevel * Health(city, project) / 100;

    internal static void OnCapture(CityData city) => Damage(city, 30);

    internal static void OnEvent(CityData city, MonthlyCityEventType kind, double severity)
    {
        var damage = kind switch
        {
            MonthlyCityEventType.Earthquake or MonthlyCityEventType.Fire => 30,
            MonthlyCityEventType.Flooding or MonthlyCityEventType.Typhoon => 20,
            _ => 0
        };
        if (damage > 0) Damage(city, (int)Math.Ceiling(damage * severity));
    }

    private static void Damage(CityData city, int amount)
    {
        foreach (var project in Facilities)
            if (ConstructionRules.GetLevel(city, project) > 0)
                SetHealth(city, project, Math.Max(0, Health(city, project) - amount));
    }

    internal static ConstructionRules.StrategicResourceCost Cost(CityData city, Project project)
    {
        var cost = ConstructionRules.GetResourceCost(project);
        var health = Health(city, project);
        if (health == 100) return cost;
        int Scale(int units) => (units * (100 - health) + 99) / 100;
        return new(Scale(cost.Wood), Scale(cost.Metal), Scale(cost.Stone));
    }

    internal static Project Priority(CityData city)
    {
        var best = Project.None;
        foreach (var project in Facilities)
            if (Health(city, project) < Health(city, best) && ConstructionRules.CanAffordResourceCost(city, Cost(city, project)))
                best = project;
        return best;
    }

    internal static void Restore(CityData city, Project project) => SetHealth(city, project, 100);
}
