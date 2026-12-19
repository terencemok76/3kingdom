using System;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class ConstructionRules
{
    internal readonly record struct StrategicResourceCost(int Wood, int Metal, int Stone, int Parts = 0)
    {
        internal static readonly StrategicResourceCost None = new(0, 0, 0);
        internal bool IsEmpty => Wood <= 0 && Metal <= 0 && Stone <= 0 && Parts <= 0;

        internal StrategicResourceCost Add(StrategicResourceCost other) =>
            new(Wood + other.Wood, Metal + other.Metal, Stone + other.Stone, Parts + other.Parts);
    }

    internal readonly record struct ConstructionProgressResult(
        int ValuesGained,
        int CurrentValue,
        int CurrentProgress,
        int RequiredForNextValue,
        StrategicResourceCost MaterialsSpent,
        bool WaitingForMaterials,
        bool Restored = false);

    private const int SiegeEnginePointsPerUnit = 100;
    private const int DefenseStoneCostPerPoint = 2;
    private const int DisasterPreventionWoodCostPerPoint = 1;
    private const int DisasterPreventionStoneCostPerPoint = 2;
    private const int SiegeWorkshopManufacturingBonusPercentPerLevel = 15;
    private const int SiegeWorkshopDefenseRepairBonusPerLevel = 1;
    private const int SiegeWorkshopDisasterPreventionBonusPerLevel = 1;
    internal const int MaximumSiegeWorkshopLevel = 3;
    internal const int MaximumStorageFacilityLevel = 5;
    internal const int MaximumBowWorkshopLevel = 1;
    internal const int MaximumHorsePastureLevel = 5;

    internal static int GetRequiredPointsForNextLevel(int currentLevel)
    {
        return 100 * Math.Max(1, currentLevel + 1);
    }

    internal static int GetRequiredPointsForNextValue(ConstructionProjectType projectType, int currentValue)
    {
        if (projectType == ConstructionProjectType.Parts) return 5;
        return IsFacilityProject(projectType)
            ? GetRequiredPointsForNextLevel(currentValue)
            : SiegeEnginePointsPerUnit;
    }

    internal static int GetMaximumLevel(ConstructionProjectType projectType) =>
        projectType switch
        {
            ConstructionProjectType.BowWorkshop => MaximumBowWorkshopLevel,
            ConstructionProjectType.Market => 1,
            ConstructionProjectType.SiegeWorkshop => MaximumSiegeWorkshopLevel,
            ConstructionProjectType.HorsePasture => MaximumHorsePastureLevel,
            ConstructionProjectType.Granary or ConstructionProjectType.HorseStable or ConstructionProjectType.ResourceDepot => MaximumStorageFacilityLevel,
            ConstructionProjectType.Parts => 100,
            _ => int.MaxValue
        };

    internal static bool IsAtMaximumLevel(CityData city, ConstructionProjectType projectType) =>
        StorageConditionRules.Health(city, projectType) == 100 &&
        IsAtMaximumLevel(projectType, GetProjectValue(city, projectType));

    private static bool IsAtMaximumLevel(ConstructionProjectType projectType, int level) =>
        level >= GetMaximumLevel(projectType);

    internal static StrategicResourceCost GetResourceCost(ConstructionProjectType projectType)
    {
        return projectType switch
        {
            ConstructionProjectType.BowWorkshop => new StrategicResourceCost(35, 15, 0),
            ConstructionProjectType.Market => new StrategicResourceCost(40, 0, 20),
            ConstructionProjectType.SiegeWorkshop => new StrategicResourceCost(60, 45, 35),
            ConstructionProjectType.HorsePasture => new StrategicResourceCost(45, 0, 25),
            ConstructionProjectType.ResourceDepot => new StrategicResourceCost(50, 25, 35),
            ConstructionProjectType.Granary => new StrategicResourceCost(40, 0, 30),
            ConstructionProjectType.HorseStable => new StrategicResourceCost(30, 0, 20),
            ConstructionProjectType.SupplyCart => new StrategicResourceCost(15, 5, 0),
            ConstructionProjectType.Ladder => new StrategicResourceCost(25, 10, 0),
            ConstructionProjectType.Parts => new StrategicResourceCost(1, 1, 0),
            ConstructionProjectType.Ram => new StrategicResourceCost(50, 30, 0),
            ConstructionProjectType.Catapult => new StrategicResourceCost(40, 35, 25),
            _ => StrategicResourceCost.None
        };
    }

    // Recalculate per unit so a batch can use up the parts and continue with raw materials.
    internal static StrategicResourceCost GetProductionCost(CityData city, ConstructionProjectType project)
    {
        var cost = GetResourceCost(project);
        if (!IsSiegeEngineProject(project)) return cost;
        var parts = Math.Clamp(city.Parts, 0, Math.Min(cost.Wood / 2, cost.Metal));
        return new(cost.Wood - 2 * parts, cost.Metal - parts, cost.Stone, parts);
    }

    // A part costs one wood to make and replaces two in the final assembly.
    // Work from the discounted recipe so existing parts are counted only once.
    internal static int PartsNeededForAssembly(CityData city, ConstructionProjectType equipment)
    {
        if (!IsSiegeEngineProject(equipment) || city.SiegeWorkshopLevel <= 0) return 0;
        var cost = GetProductionCost(city, equipment);
        var gap = cost.Wood - city.Wood;
        return gap > 0 && gap <= Math.Min(cost.Wood / 2, cost.Metal) &&
            city.Metal >= cost.Metal && city.Stone >= cost.Stone ? gap : 0;
    }

    internal static bool CanAffordResourceCost(CityData city, StrategicResourceCost cost) =>
        city.Wood >= cost.Wood && city.Metal >= cost.Metal && city.Stone >= cost.Stone && city.Parts >= cost.Parts;

    internal static bool TrySpendResourceCost(CityData city, StrategicResourceCost cost)
    {
        if (!CanAffordResourceCost(city, cost))
        {
            return false;
        }

        var month = city.CurrentEconomyMonth;
        month.WoodUsed += cost.Wood;
        month.MetalUsed += cost.Metal;
        month.StoneUsed += cost.Stone;
        city.Wood -= cost.Wood;
        city.Metal -= cost.Metal;
        city.Stone -= cost.Stone;
        city.Parts -= cost.Parts;
        return true;
    }

    internal static int ApplyDefenseRepair(CityData city, int requestedDefenseGain)
    {
        var requestedWithWorkshopBonus = Math.Max(0, requestedDefenseGain) + GetSiegeWorkshopDefenseRepairBonus(city);
        var affordableDefenseGain = Math.Min(requestedWithWorkshopBonus, city.Stone / DefenseStoneCostPerPoint);
        TrySpendResourceCost(city, new(0, 0, GetDefenseStoneCost(affordableDefenseGain)));
        return affordableDefenseGain;
    }

    internal static int GetDefenseStoneCost(int defenseGain) => Math.Max(0, defenseGain) * DefenseStoneCostPerPoint;

    internal static int ApplyDisasterPrevention(CityData city, int requestedGain)
    {
        var requestedWithWorkshopBonus = Math.Max(0, requestedGain) + GetSiegeWorkshopDisasterPreventionBonus(city);
        var affordableGain = Math.Min(
            requestedWithWorkshopBonus,
            Math.Min(city.Wood / DisasterPreventionWoodCostPerPoint, city.Stone / DisasterPreventionStoneCostPerPoint));
        TrySpendResourceCost(city, GetDisasterPreventionResourceCost(affordableGain));
        return affordableGain;
    }

    internal static StrategicResourceCost GetDisasterPreventionResourceCost(int preventionGain) =>
        new(Math.Max(0, preventionGain) * DisasterPreventionWoodCostPerPoint, 0, Math.Max(0, preventionGain) * DisasterPreventionStoneCostPerPoint);

    internal static int GetConstructionPoints(
        int politics,
        int intelligence,
        int leadership,
        int monthlyGold,
        int progressionBonus)
    {
        var goldPoints = Math.Max(1, monthlyGold / 20);
        var officerPoints = Math.Max(0, (politics * 2 + intelligence + leadership) / 60);
        return Math.Max(5, goldPoints + officerPoints + progressionBonus + 2);
    }

    internal static int GetSiegeWorkshopManufacturingBonusPercent(int workshopLevel) =>
        Math.Min(MaximumSiegeWorkshopLevel, Math.Max(0, workshopLevel)) * SiegeWorkshopManufacturingBonusPercentPerLevel;

    internal static int ApplySiegeWorkshopManufacturingBonus(CityData city, int basePoints)
    {
        var points = Math.Max(0, basePoints);
        var multiplierPercent = 100 + GetSiegeWorkshopManufacturingBonusPercent(city.SiegeWorkshopLevel);
        return (points * multiplierPercent + 99) / 100;
    }

    internal static int GetSiegeWorkshopDefenseRepairBonus(CityData city) =>
        GetSiegeWorkshopDefenseRepairBonus(city.SiegeWorkshopLevel);

    internal static int GetSiegeWorkshopDefenseRepairBonus(int workshopLevel) =>
        Math.Min(MaximumSiegeWorkshopLevel, Math.Max(0, workshopLevel)) * SiegeWorkshopDefenseRepairBonusPerLevel;

    internal static int GetSiegeWorkshopDisasterPreventionBonus(CityData city) =>
        GetSiegeWorkshopDisasterPreventionBonus(city.SiegeWorkshopLevel);

    internal static int GetSiegeWorkshopDisasterPreventionBonus(int workshopLevel) =>
        Math.Min(MaximumSiegeWorkshopLevel, Math.Max(0, workshopLevel)) * SiegeWorkshopDisasterPreventionBonusPerLevel;

    internal static bool IsFacilityProject(ConstructionProjectType projectType)
    {
        return projectType is ConstructionProjectType.BowWorkshop or ConstructionProjectType.SiegeWorkshop
            or ConstructionProjectType.HorsePasture or ConstructionProjectType.ResourceDepot
            or ConstructionProjectType.Granary or ConstructionProjectType.HorseStable or ConstructionProjectType.Market;
    }

    internal static bool IsSiegeEngineProject(ConstructionProjectType projectType)
    {
        return projectType is ConstructionProjectType.Ram or ConstructionProjectType.Catapult or ConstructionProjectType.Ladder or ConstructionProjectType.SupplyCart;
    }

    internal static SiegeEngineType GetSiegeEngineType(ConstructionProjectType projectType)
    {
        return projectType switch
        {
            ConstructionProjectType.Ram => SiegeEngineType.Ram,
            ConstructionProjectType.Catapult => SiegeEngineType.Catapult,
            ConstructionProjectType.Ladder => SiegeEngineType.Ladder,
            _ => SiegeEngineType.None
        };
    }

    internal static ConstructionProgressResult ApplyProgress(CityData city, ConstructionProjectType projectType, int progressPoints)
    {
        var currentValue = GetProjectValue(city, projectType);
        var currentProgress = GetProjectProgress(city, projectType);
        if (progressPoints > 0 && StorageConditionRules.Health(city, projectType) < 100)
        {
            var cost = StorageConditionRules.Cost(city, projectType);
            var restored = TrySpendResourceCost(city, cost);
            if (restored) StorageConditionRules.Restore(city, projectType);
            return new(0, currentValue, currentProgress, GetRequiredPointsForNextLevel(currentValue),
                restored ? cost : StrategicResourceCost.None, !restored, restored);
        }
        // A fully progressed part waiting for materials needs no additional points.
        var readyPart = projectType == ConstructionProjectType.Parts && progressPoints == 0 &&
            currentProgress >= GetRequiredPointsForNextValue(projectType, currentValue);
        if ((projectType == ConstructionProjectType.Parts && city.SiegeWorkshopLevel <= 0) ||
            (progressPoints <= 0 && !readyPart) || projectType == ConstructionProjectType.None || IsAtMaximumLevel(projectType, currentValue))
        {
            return new ConstructionProgressResult(0, currentValue, currentProgress, GetRequiredPointsForNextValue(projectType, currentValue), StrategicResourceCost.None, false);
        }

        var value = currentValue;
        var progress = currentProgress + progressPoints;
        var valuesGained = 0;
        var materialsSpent = StrategicResourceCost.None;
        var waitingForMaterials = false;

        while (!IsAtMaximumLevel(projectType, value) && progress >= GetRequiredPointsForNextValue(projectType, value))
        {
            var resourceCost = GetProductionCost(city, projectType);
            if (!TrySpendResourceCost(city, resourceCost))
            {
                progress = GetRequiredPointsForNextValue(projectType, value);
                waitingForMaterials = true;
                break;
            }

            progress -= GetRequiredPointsForNextValue(projectType, value);
            value += 1;
            valuesGained += 1;
            materialsSpent = materialsSpent.Add(resourceCost);
        }

        if (IsAtMaximumLevel(projectType, value))
        {
            progress = 0;
        }

        if ((projectType == ConstructionProjectType.Parts && valuesGained > 0) || materialsSpent.Parts > 0)
        {
            if (city.PartsActivityFactionId != city.OwnerFactionId)
            {
                city.PartsActivityFactionId = city.OwnerFactionId;
                city.PartsProducedThisMonth = city.PartsUsedThisMonth = 0;
            }
            if (projectType == ConstructionProjectType.Parts) city.PartsProducedThisMonth += valuesGained;
            city.PartsUsedThisMonth += materialsSpent.Parts;
        }

        SetProjectValue(city, projectType, value);
        SetProjectProgress(city, projectType, progress);
        return new ConstructionProgressResult(valuesGained, value, progress, GetRequiredPointsForNextValue(projectType, value), materialsSpent, waitingForMaterials);
    }

    internal static int GetLevel(CityData city, ConstructionProjectType projectType)
    {
        return projectType switch
        {
            ConstructionProjectType.BowWorkshop => city.BowWorkshopLevel,
            ConstructionProjectType.Market => city.MarketLevel,
            ConstructionProjectType.SiegeWorkshop => city.SiegeWorkshopLevel,
            ConstructionProjectType.HorsePasture => city.HorsePastureLevel,
            ConstructionProjectType.ResourceDepot => city.ResourceDepotLevel,
            ConstructionProjectType.Granary => city.GranaryLevel,
            ConstructionProjectType.HorseStable => city.HorseStableLevel,
            _ => 0
        };
    }

    internal static int GetProgress(CityData city, ConstructionProjectType projectType)
    {
        return projectType switch
        {
            ConstructionProjectType.BowWorkshop => city.BowWorkshopProgress,
            ConstructionProjectType.Market => city.MarketProgress,
            ConstructionProjectType.SiegeWorkshop => city.SiegeWorkshopProgress,
            ConstructionProjectType.HorsePasture => city.HorsePastureProgress,
            ConstructionProjectType.ResourceDepot => city.ResourceDepotProgress,
            ConstructionProjectType.Granary => city.GranaryProgress,
            ConstructionProjectType.HorseStable => city.HorseStableProgress,
            _ => 0
        };
    }

    internal static int GetSiegeEngineCount(CityData city, SiegeEngineType siegeEngineType) => city.GetSiegeEngineCount(siegeEngineType);

    internal static int GetSiegeEngineProgress(CityData city, SiegeEngineType siegeEngineType) => city.GetSiegeEngineProgress(siegeEngineType);

    internal static int GetProjectValue(CityData city, ConstructionProjectType projectType)
    {
        if (IsFacilityProject(projectType))
        {
            return GetLevel(city, projectType);
        }

        if (projectType == ConstructionProjectType.Parts) return city.Parts;
        return projectType == ConstructionProjectType.SupplyCart
            ? city.SupplyCartCount
            : city.GetSiegeEngineCount(GetSiegeEngineType(projectType));
    }

    internal static int GetProjectProgress(CityData city, ConstructionProjectType projectType)
    {
        if (IsFacilityProject(projectType))
        {
            return GetProgress(city, projectType);
        }

        if (projectType == ConstructionProjectType.Parts) return city.PartsProgress;
        return projectType == ConstructionProjectType.SupplyCart
            ? city.SupplyCartProgress
            : city.GetSiegeEngineProgress(GetSiegeEngineType(projectType));
    }

    private static void SetProjectValue(CityData city, ConstructionProjectType projectType, int value)
    {
        switch (projectType)
        {
            case ConstructionProjectType.BowWorkshop:
                city.BowWorkshopLevel = value;
                break;
            case ConstructionProjectType.Market:
                city.MarketLevel = value;
                break;
            case ConstructionProjectType.SiegeWorkshop:
                city.SiegeWorkshopLevel = value;
                break;
            case ConstructionProjectType.HorsePasture:
                city.HorsePastureLevel = value;
                break;
            case ConstructionProjectType.ResourceDepot:
                city.ResourceDepotLevel = value;
                break;
            case ConstructionProjectType.Granary:
                city.GranaryLevel = value;
                break;
            case ConstructionProjectType.HorseStable:
                city.HorseStableLevel = value;
                break;
            case ConstructionProjectType.Parts:
                city.Parts = value;
                break;
            case ConstructionProjectType.Ram:
                city.RamCount = value;
                break;
            case ConstructionProjectType.Catapult:
                city.CatapultCount = value;
                break;
            case ConstructionProjectType.Ladder:
                city.LadderCount = value;
                break;
            case ConstructionProjectType.SupplyCart:
                city.SupplyCartCount = value;
                break;
        }
    }

    private static void SetProjectProgress(CityData city, ConstructionProjectType projectType, int value)
    {
        switch (projectType)
        {
            case ConstructionProjectType.BowWorkshop:
                city.BowWorkshopProgress = value;
                break;
            case ConstructionProjectType.Market:
                city.MarketProgress = value;
                break;
            case ConstructionProjectType.SiegeWorkshop:
                city.SiegeWorkshopProgress = value;
                break;
            case ConstructionProjectType.HorsePasture:
                city.HorsePastureProgress = value;
                break;
            case ConstructionProjectType.ResourceDepot:
                city.ResourceDepotProgress = value;
                break;
            case ConstructionProjectType.Granary:
                city.GranaryProgress = value;
                break;
            case ConstructionProjectType.HorseStable:
                city.HorseStableProgress = value;
                break;
            case ConstructionProjectType.Parts:
                city.PartsProgress = value;
                break;
            case ConstructionProjectType.Ram:
                city.RamProgress = value;
                break;
            case ConstructionProjectType.Catapult:
                city.CatapultProgress = value;
                break;
            case ConstructionProjectType.Ladder:
                city.LadderProgress = value;
                break;
            case ConstructionProjectType.SupplyCart:
                city.SupplyCartProgress = value;
                break;
        }
    }
}
