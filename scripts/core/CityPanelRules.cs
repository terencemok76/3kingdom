using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal readonly record struct CityPanelBudget(int Gold, int Food, int WorkCost, int Upkeep)
{
    internal int MissingGold => Math.Max(0, WorkCost - Gold);
    internal int MissingFood => Math.Max(0, Upkeep - Food);
    internal bool LowFood => Upkeep > 0 && Food >= Upkeep && Food < 3L * Upkeep;
}

internal static class CityPanelRules
{
    internal static CityPanelBudget? Budget(WorldState world, CityData city, int playerId)
    {
        if (playerId <= 0 || city.OwnerFactionId != playerId) return null;
        var (gold, food) = CityBudget.AfterPendingOrders(world, city);
        var work = world.InternalAffairsSchedules.Where(s => s.CityId == city.Id &&
            s.State == InternalAffairsScheduleState.Active &&
            !(s.SkipExecutionYear == world.Year && s.SkipExecutionMonth == world.Month))
            .Sum(InternalAffairsPlanningRules.GetInternalAffairsMonthlyGoldCost);
        return new CityPanelBudget(gold, food, work, TurnManager.MonthlyTroopUpkeep(city.Troops));
    }

    internal static bool NearCapacity(CityData city, MarketProductType product)
    {
        var amount = MarketRules.GetAmount(city, product);
        return amount > 0 && amount * 4L >= MarketRules.GetCapacity(city, product) * 3L;
    }

    internal static CityData? AdjacentOwnedCity(WorldState world, int playerId, CityData? selected, bool forward)
    {
        if (playerId <= 0) return null;
        var cities = world.Cities.Where(c => c.OwnerFactionId == playerId).OrderBy(c => c.Id).ToList();
        if (cities.Count == 0) return null;
        var index = cities.FindIndex(c => c.Id == selected?.Id);
        if (index < 0) return forward ? cities[0] : cities[^1];
        if (cities.Count == 1) return null;
        return cities[(index + cities.Count + (forward ? 1 : -1)) % cities.Count];
    }
}
