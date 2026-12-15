using System;
using System.Linq;
using ThreeKingdom.Data;
using Project = ThreeKingdom.Data.ConstructionProjectType;

namespace ThreeKingdom.Core;

internal static class StorageConditionRules
{
    internal static readonly Project[] Facilities = [Project.Granary, Project.HorseStable, Project.ResourceDepot];

    internal static InternalAffairsScheduleState? RepairState(WorldState world, CityData city, Project project) =>
        world.InternalAffairsSchedules.FirstOrDefault(item =>
            item.CityId == city.Id && item.JobType == InternalAffairsJobType.Construction &&
            item.ConstructionProjectType == project &&
            item.State is InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused)?.State;

    internal static Project LossAdviceTarget(WorldState world, CityData city, MarketStorageLoss loss) =>
        Facilities.Where(project => Health(city, project) < 100 && (project switch
        {
            Project.Granary => loss.Food > 0,
            Project.HorseStable => loss.Horse > 0,
            Project.ResourceDepot => loss.Wood > 0 || loss.Metal > 0 || loss.Stone > 0,
            _ => false
        }))
        .OrderBy(project => RepairState(world, city, project) == InternalAffairsScheduleState.Active)
        .ThenBy(project => Health(city, project))
        .FirstOrDefault(Project.None);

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

    internal static bool CanFundGatherAndRepair(CityData city) =>
        city.Gold >= InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(InternalAffairsJobType.Extraction, 1)
                   + InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(InternalAffairsJobType.Construction, 1);

    internal static (Project Project, bool Gather) PlanRepair(WorldState world, CityData city)
    {
        var gather = Project.None;
        var buy = Project.None;
        foreach (var project in Facilities.OrderBy(p => Health(city, p)))
        {
            if (Health(city, project) == 100 || RepairState(world, city, project) != null) continue;
            if (ConstructionRules.CanAffordResourceCost(city, Cost(city, project))) return (project, false);
            if (CityDevelopmentDirectionRules.CanGatherMissingMaterials(city, project))
            {
                if (gather == Project.None) gather = project;
                if (CanFundGatherAndRepair(city)) continue;
            }
            if (buy == Project.None && PurchaseBlock(city, project,
                InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(InternalAffairsJobType.Construction, 1)) == null)
                buy = project;
        }
        // A small purchase may leave enough for work even when a month of gathering would not.
        if (buy != Project.None && !CanFundGatherAndRepair(city)) return (buy, false);
        return gather != Project.None ? (gather, true) : (buy, false);
    }

    internal static (MarketProductType Product, int Amount, MerchantTradeMode Mode)[] Shortfall(CityData city, Project project)
    {
        var cost = Cost(city, project);
        return [
            (MarketProductType.Wood, Math.Max(0, cost.Wood - city.Wood), MerchantTradeMode.BuyWood),
            (MarketProductType.Metal, Math.Max(0, cost.Metal - city.Metal), MerchantTradeMode.BuyMetal),
            (MarketProductType.Stone, Math.Max(0, cost.Stone - city.Stone), MerchantTradeMode.BuyStone)
        ];
    }

    internal static (string Code, string Zh, string En)? PurchaseBlock(CityData city, Project project, int workGold, int reserve = 0)
    {
        if (!city.HasMerchant) return ("merchant", "城內沒有商人。", "No merchant is present.");
        long total = workGold;
        foreach (var (product, amount, _) in Shortfall(city, project))
        {
            if (amount == 0) continue;
            if (MarketRules.GetDisplayMerchantStock(city, product) < amount)
                return ("stock", "商人存貨不足。", "The merchant has insufficient stock.");
            if (MarketRules.GetAvailableCapacity(city, product) < amount)
                return ("capacity", "倉庫空間不足。", "Storage space is insufficient.");
            total += (long)amount * MarketRules.GetDisplayBuyUnitPrice(city, product);
        }
        if (total > city.Gold)
            return ("gold", $"購料連工費需 {total} 金，現有 {city.Gold} 金。", $"Materials and work cost {total} gold, but only {city.Gold} is available.");
        if (total + reserve > city.Gold)
            return ("reserve", $"購料連工費需 {total} 金，另須保留 {reserve} 金，現有 {city.Gold} 金。", $"Materials and work cost {total} gold plus a reserve of {reserve}. Available: {city.Gold}.");
        return null;
    }

    internal static void Restore(CityData city, Project project) => SetHealth(city, project, 100);
}
