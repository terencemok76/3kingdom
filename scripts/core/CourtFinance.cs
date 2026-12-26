using System;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CourtFinance
{
    internal static void Deposit(ImperialCourtData court, CourtOffering offer)
    {
        court.Treasury += offer.Gold;
        court.Granary += offer.Food;
        court.GoldReceived += offer.Gold;
        court.FoodReceived += offer.Food;
    }

    // Only the scheduled subsidy can draw on the seat. The court covers its own shortfall.
    internal static void Settle(WorldState world)
    {
        if (world.ImperialCourt is not { Emperor: not null } court ||
            court.LastStatement is { } last && (last.Year, last.Month).CompareTo((world.Year, world.Month)) >= 0) return;
        var palace = CourtSecurity.Assess(world, projectMonth: true);
        var subsidy = CourtProtection.Collect(world, court);
        int gold = Math.Clamp(court.MonthlyGoldCost, 0, Math.Max(0, court.Treasury));
        int food = Math.Clamp(court.MonthlyFoodCost, 0, Math.Max(0, court.Granary));
        court.Treasury = Math.Max(0, court.Treasury - gold);
        court.Granary = Math.Max(0, court.Granary - food);
        int missingGold = Math.Max(0, court.MonthlyGoldCost - gold);
        int missingFood = Math.Max(0, court.MonthlyFoodCost - food);
        int loss = Math.Min(court.Authority, (missingGold > 0 ? 1 : 0) + (missingFood > 0 ? 1 : 0));
        if (palace != null)
        {
            court.ImperialGuards = palace.Guards;
            court.PalaceDefense = palace.Defense;
            loss += palace.AuthorityLost;
        }
        court.Authority -= loss;
        int beforeAwards = court.Granary;
        CourtOfficeRules.Settle(world);
        court.LastStatement = new(world.Year, world.Month, court.GoldReceived, court.FoodReceived, gold, food,
            missingGold, missingFood, beforeAwards - court.Granary, loss, court.Treasury, court.Granary, subsidy, palace);
        court.GoldReceived = court.FoodReceived = 0;
    }
}
