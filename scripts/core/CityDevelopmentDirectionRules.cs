using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Used for both player-authorized and AI prefects. A direction guides work,
// while normal scheduling, officer availability and costs still apply.
internal static class CityDevelopmentDirectionRules
{
    internal const int DevelopmentReserve = 700;

    internal static CityDevelopmentDirection Choose(WorldState world, CityData city)
    {
        if (city.Food < 1800) return CityDevelopmentDirection.Agriculture;
        if (city.Gold < DevelopmentReserve) return CityDevelopmentDirection.Commerce;
        if (city.Defense < 25) return CityDevelopmentDirection.Fortress;
        // Finish the first facility across short plans. Excess points carried
        // into the next level do not justify another expansion by themselves.
        if (city.GranaryLevel == 0 && city.GranaryProgress > 0)
            return CityDevelopmentDirection.Agriculture;
        if (city.SiegeWorkshopLevel == 0 && (city.SiegeWorkshopProgress > 0 ||
            ResourceRules.GetPreferredDeposit(city)?.Type == StrategicResourceType.Metal))
            return CityDevelopmentDirection.Workshop;
        if (WantsStorage(city, MarketProductType.Food, ConstructionProjectType.Granary))
            return CityDevelopmentDirection.Agriculture;
        switch (FactionPolicyRules.Resolve(world, city.OwnerFactionId).Domestic)
        {
            case DomesticPolicy.Prosperity when city.Commercial < 85:
                return CityDevelopmentDirection.Commerce;
            case DomesticPolicy.Recovery when city.Farm < 85:
                return CityDevelopmentDirection.Agriculture;
            case DomesticPolicy.Defense when city.Defense < 85 && city.Stone >= 2:
                return CityDevelopmentDirection.Fortress;
            case DomesticPolicy.Expansion when city.Horses > 0 && city.HorsePastureLevel == 0 &&
                CanBuild(city, ConstructionProjectType.HorsePasture):
                return CityDevelopmentDirection.Horses;
            case DomesticPolicy.Expansion when city.SiegeWorkshopLevel == 0:
                return CityDevelopmentDirection.Workshop;
        }
        if (city.SiegeWorkshopLevel == 0 && CanBuild(city, ConstructionProjectType.SiegeWorkshop))
            return CityDevelopmentDirection.Workshop;
        if (city.Defense < 55) return CityDevelopmentDirection.Fortress;
        if (ResourceRules.HasExtractableResource(city) && city.Wood + city.Metal + city.Stone < 300)
            return CityDevelopmentDirection.Resources;
        if (city.SiegeWorkshopLevel == 0) return CityDevelopmentDirection.Workshop;
        if (city.Horses > 0 && city.HorsePastureLevel < 2) return CityDevelopmentDirection.Horses;
        return city.Farm <= city.Commercial ? CityDevelopmentDirection.Agriculture : CityDevelopmentDirection.Commerce;
    }

    internal static ConstructionProjectType ChooseConstruction(WorldState world, CityData city)
    {
        var repair = StorageConditionRules.PlanRepair(world, city);
        if (!repair.Gather && repair.Project != ConstructionProjectType.None) return repair.Project;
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
        (ConstructionRules.CanAffordResourceCost(city, StorageConditionRules.Cost(city, project)) ||
         (ConstructionRules.IsFacilityProject(project) && StorageConditionRules.Health(city, project) == 100 &&
          !CanGatherMissingMaterials(city, project) &&
          StorageConditionRules.PurchaseBlock(city, project,
              InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(InternalAffairsJobType.Construction, 1), DevelopmentReserve) == null));

    internal static ConstructionProjectType StorageTarget(CityData city) => city.DevelopmentDirection switch
    {
        CityDevelopmentDirection.Agriculture when (city.GranaryLevel == 0 && city.GranaryProgress > 0) ||
            WantsStorage(city, MarketProductType.Food, ConstructionProjectType.Granary) => ConstructionProjectType.Granary,
        CityDevelopmentDirection.Resources when (city.ResourceDepotLevel == 0 && city.ResourceDepotProgress > 0) ||
            WantsStorage(city, MarketProductType.Wood, ConstructionProjectType.ResourceDepot) ||
            WantsStorage(city, MarketProductType.Metal, ConstructionProjectType.ResourceDepot) ||
            WantsStorage(city, MarketProductType.Stone, ConstructionProjectType.ResourceDepot) => ConstructionProjectType.ResourceDepot,
        CityDevelopmentDirection.Horses when WantsStorage(city, MarketProductType.Horse, ConstructionProjectType.HorseStable) =>
            ConstructionProjectType.HorseStable,
        _ => ConstructionProjectType.None
    };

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
