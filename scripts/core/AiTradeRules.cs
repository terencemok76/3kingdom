using System;
using System.Linq;
using ThreeKingdom.Data;
using Product = ThreeKingdom.Core.MarketProductType;
using Project = ThreeKingdom.Data.ConstructionProjectType;

namespace ThreeKingdom.Core;

// Reserve one completion per active project. Apply the discount only once
// across all orders drawing on the same stock of parts.
internal readonly record struct ProductionDemand(int Wood, int Metal, int Stone, int PartSlots)
{
    internal static ProductionDemand For(WorldState world, CityData city, Project planned = Project.None)
    {
        var projects = world.InternalAffairsSchedules
            .Where(s => s.CityId == city.Id && s.State == InternalAffairsScheduleState.Active)
            .Select(s => s.ConstructionProjectType).Where(p => p != Project.None).ToList();
        if (planned != Project.None && !projects.Contains(planned)) projects.Add(planned);
        if (!projects.Contains(Project.Market) && (projects.Count == 0 || city.MarketProgress > 0) &&
            AiConstructionRules.WantsMarket(world, city))
            projects.Add(Project.Market);

        var total = ConstructionRules.StrategicResourceCost.None;
        var slots = 0;
        foreach (var project in projects)
        {
            if (ConstructionRules.IsSiegeEngineProject(project))
            {
                if (city.SiegeWorkshopLevel == 0) continue;
                var cost = ConstructionRules.GetResourceCost(project);
                slots += Math.Min(cost.Wood / 2, cost.Metal);
                total = total.Add(cost);
            }
            else if (!ConstructionRules.IsAtMaximumLevel(city, project))
                total = total.Add(StorageConditionRules.Cost(city, project));
        }
        return new(total.Wood, total.Metal, total.Stone, slots);
    }

    internal int Required(Product product, int parts) => product switch
    {
        Product.Wood => Wood - Math.Min(parts, PartSlots) * 2,
        Product.Metal => Metal - Math.Min(parts, PartSlots),
        Product.Stone => Stone,
        Product.Parts => PartSlots,
        _ => 0
    };

    internal int UsefulParts(int wood, int metal) =>
        Math.Clamp(Math.Max((Wood - wood + 1) / 2, Metal - metal), 0, PartSlots);
}

internal static class AiTradeRules
{
    internal static CommandRequest? Choose(WorldState world, CityData city, int factionId, FactionPolicy policy,
        Project planned = Project.None)
    {
        if (!city.HasMerchant || factionId <= 0 || city.OwnerFactionId != factionId) return null;
        MarketRules.EnsureMarketInitialized(city);
        var budget = CityBudget.Calculate(world, city, policy);
        var moves = world.PendingCommands.Where(c => c.ActorFactionId == factionId && c.Type == CommandType.Move).ToList();
        var incoming = moves.Where(c => c.TargetCityId == city.Id).ToList();
        var outgoing = moves.Where(c => c.SourceCityId == city.Id && !c.IsTraveling).ToList();
        static int Cargo(PendingCommandData c, Product p) => p switch
        {
            Product.Food => c.FoodToSend, Product.Horse => c.HorsesToSend, Product.Parts => c.PartsToSend,
            Product.Wood => c.WoodToSend, Product.Metal => c.MetalToSend, Product.Stone => c.StoneToSend,
            _ => 0
        };
        int Available(Product p) => Math.Max(0, MarketRules.GetAmount(city, p) - outgoing.Sum(c => Cargo(c, p)));
        int Expected(Product p) => Available(p) + incoming.Sum(c => Cargo(c, p));
        int Price(Product p) => MarketRules.GetBuyUnitPrice(city, p);
        CommandRequest Order(Product p, int amount, bool sell = false) => new()
        {
            Type = CommandType.Merchant, ActorFactionId = factionId, SourceCityId = city.Id,
            MerchantTradeMode = MarketRules.TradeMode(p, sell), FoodToSend = amount
        };
        int Buyable(Product p, int funds) => Math.Min(funds / Price(p),
            Math.Min(MarketRules.GetMerchantStock(city, p), MarketRules.GetAvailableCapacity(city, p) - incoming.Sum(c => Cargo(c, p))));

        var foodLot = MarketRules.GetTradeLotSize(Product.Food);
        var hungry = budget.FreeFood < Math.Max(1250, policy.FoodReserve);
        if (hungry && Buyable(Product.Food, budget.FreeFood < 500 ? budget.FreeGold : budget.DiscretionaryGold) >= foodLot)
            return Order(Product.Food, foodLot);

        var demand = ProductionDemand.For(world, city, planned);
        if (!hungry && budget.DiscretionaryGold > 0)
        {
            var parts = Expected(Product.Parts);
            var wood = Expected(Product.Wood);
            var metal = Expected(Product.Metal);
            var woodGap = Math.Max(0, demand.Required(Product.Wood, parts) - wood);
            var metalGap = Math.Max(0, demand.Required(Product.Metal, parts) - metal);
            var partGap = demand.UsefulParts(wood, metal) - parts;
            // Prefer local processing if the workshop can already cover a wood-only gap.
            var canProcess = ConstructionRules.IsSiegeEngineProject(planned) &&
                !world.InternalAffairsSchedules.Any(s => s.CityId == city.Id && s.State == InternalAffairsScheduleState.Active &&
                    s.JobType == InternalAffairsJobType.Manufacturing) &&
                ConstructionRules.PartsNeededForAssembly(city, planned) > 0;
            if (partGap > 0 && !canProcess && Buyable(Product.Parts, budget.DiscretionaryGold) >= partGap)
            {
                var saving = Math.Min(woodGap, partGap * 2) * Price(Product.Wood) + Math.Min(metalGap, partGap) * Price(Product.Metal);
                if (partGap * Price(Product.Parts) <= saving || woodGap > MarketRules.GetMerchantStock(city, Product.Wood) ||
                    metalGap > MarketRules.GetMerchantStock(city, Product.Metal))
                    return Order(Product.Parts, partGap);
            }
            foreach (var p in new[] { Product.Stone, Product.Metal, Product.Wood, Product.Horse })
            {
                if (p == Product.Wood && canProcess) continue;
                var lot = MarketRules.GetTradeLotSize(p);
                var need = p == Product.Horse ? (city.HorsePastureLevel > 0 ? lot : 0) : demand.Required(p, parts);
                var quantity = Math.Min(need - Expected(p), Math.Min(lot, Buyable(p, budget.DiscretionaryGold)));
                if (quantity > 0) return Order(p, quantity);
            }
        }

        CommandRequest? sale = null;
        var bestRevenue = 0;
        foreach (var p in Enum.GetValues<Product>())
        {
            var surplus = Available(p) - Math.Max(MarketRules.GetCapacity(city, p) * 3 / 4,
                demand.Required(p, Available(Product.Parts)));
            if (p == Product.Food) surplus = Math.Min(surplus, budget.RecruitmentFood);
            var quantity = Math.Min(surplus, Math.Min(MarketRules.GetTradeLotSize(p), MarketRules.GetMaxSale(city, p)));
            if (quantity <= 0) continue;
            var revenue = quantity * MarketRules.GetSellUnitPrice(city, p);
            if (revenue <= bestRevenue) continue;
            bestRevenue = revenue;
            sale = Order(p, quantity, true);
        }
        return sale;
    }
}
