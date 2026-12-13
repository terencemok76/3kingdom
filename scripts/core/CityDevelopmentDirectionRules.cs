using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Used for both player-authorized and AI prefects. A direction guides work,
// while normal scheduling, officer availability and costs still apply.
internal static class CityDevelopmentDirectionRules
{
    internal static CityDevelopmentDirection Choose(WorldState world, CityData city)
    {
        if (city.Food < 1800) return CityDevelopmentDirection.Agriculture;
        if (city.Gold < 700) return CityDevelopmentDirection.Commerce;
        if (city.Defense < 55) return CityDevelopmentDirection.Fortress;
        if (ResourceRules.HasExtractableResource(city) && city.Wood + city.Metal + city.Stone < 300)
            return CityDevelopmentDirection.Resources;
        if (city.SiegeWorkshopLevel == 0) return CityDevelopmentDirection.Workshop;
        if (city.Horses > 0 && city.HorsePastureLevel < 2) return CityDevelopmentDirection.Horses;
        return city.Farm <= city.Commercial ? CityDevelopmentDirection.Agriculture : CityDevelopmentDirection.Commerce;
    }

    internal static ConstructionProjectType ChooseConstruction(WorldState world, CityData city)
    {
        var repair = StorageConditionRules.Priority(city);
        if (repair != ConstructionProjectType.None) return repair;
        var target = city.DevelopmentDirection switch
        {
            CityDevelopmentDirection.Agriculture => ConstructionProjectType.Granary,
            CityDevelopmentDirection.Resources => ConstructionProjectType.ResourceDepot,
            CityDevelopmentDirection.Horses => WantsStorage(city, MarketProductType.Horse, ConstructionProjectType.HorseStable) || city.HorseStableLevel < city.HorsePastureLevel
                ? ConstructionProjectType.HorseStable : ConstructionProjectType.HorsePasture,
            CityDevelopmentDirection.Workshop => ConstructionProjectType.SiegeWorkshop,
            _ => ConstructionProjectType.None
        };
        return target != ConstructionProjectType.None && !ConstructionRules.IsAtMaximumLevel(city, target)
            ? target : AiConstructionRules.ChooseConstructionProjectType(world, city);
    }

    internal static bool WantsStorage(CityData city, MarketProductType product, ConstructionProjectType facility) =>
        !ConstructionRules.IsAtMaximumLevel(city, facility) &&
        (long)MarketRules.GetAmount(city, product) * 4 >= (long)MarketRules.GetCapacity(city, product) * 3;

    internal static bool CanBuild(CityData city, ConstructionProjectType project) =>
        project != ConstructionProjectType.None && !ConstructionRules.IsAtMaximumLevel(city, project) &&
        ConstructionRules.CanAffordResourceCost(city, StorageConditionRules.Cost(city, project));

    internal static bool HasExtractionCapacity(CityData city)
    {
        var deposit = ResourceRules.GetPreferredDeposit(city);
        if (deposit == null) return false;
        var product = deposit.Type switch
        {
            StrategicResourceType.Wood => MarketProductType.Wood,
            StrategicResourceType.Metal => MarketProductType.Metal,
            _ => MarketProductType.Stone
        };
        return MarketRules.GetAvailableCapacity(city, product) > 0;
    }

    internal static bool CanGatherMissingMaterials(CityData city, ConstructionProjectType project)
    {
        if (!HasExtractionCapacity(city) || project == ConstructionProjectType.None) return false;
        var deposit = ResourceRules.GetPreferredDeposit(city);
        var cost = StorageConditionRules.Cost(city, project);
        return deposit?.Type switch
        {
            StrategicResourceType.Wood => city.Wood < cost.Wood,
            StrategicResourceType.Metal => city.Metal < cost.Metal,
            StrategicResourceType.Stone => city.Stone < cost.Stone,
            _ => false
        };
    }
}
