using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// A read-only estimate for the next check, before monthly income.
internal sealed record StabilityForecast(QuestProgress Quest, CityData City, int Remaining,
    int RecruitLoss, int QueuedGain, bool Used, bool HasOfficer)
{
    internal const int LoyaltyGoal = 70, FoodGoal = 500;
    internal static bool MeetsGoal(int loyalty, int food) => loyalty >= LoyaltyGoal && food >= FoodGoal;
    internal int Loyalty => Math.Min(100, Math.Max(0, City.Loyalty - RecruitLoss) + QueuedGain);
    internal int LoyaltyGap => Math.Max(0, LoyaltyGoal - Loyalty);
    internal int FoodGap => Math.Max(0, FoodGoal - City.Food);
    internal bool AtRisk => !MeetsGoal(Loyalty, City.Food);
    internal bool TooLate => Remaining + Quest.Current < Quest.Goal;
    internal bool MustMaintain => Remaining <= Quest.Goal;

    internal (int Gold, int Food) Relief()
    {
        if (Used || !HasOfficer || TooLate) return default;
        int units = (LoyaltyGap + 9) / 10;
        int gold = Math.Min(units, Math.Max(0, City.Gold) / CommandResolver.CivilReliefGoldPerTenLoyalty);
        int food = Math.Min(units - gold, Math.Max(0, City.Food - FoodGoal) / CommandResolver.CivilReliefFoodPerTenLoyalty);
        return (gold * CommandResolver.CivilReliefGoldPerTenLoyalty, food * CommandResolver.CivilReliefFoodPerTenLoyalty);
    }

    internal static StabilityForecast? For(WorldState world, int player)
    {
        var q = world.Quests.FirstOrDefault(x => x.FactionId == player && x.Status == QuestStatus.Active &&
            FactionMissions.For(x.Id)?.Successor == true);
        if (q == null || world.GetPendingSuccession(player) != null ||
            world.GetCity(q.CityId) is not { } city || city.OwnerFactionId != player) return null;
        int loss = 0, gain = 0;
        foreach (var order in world.PendingCommands.Where(o => !o.Withdrawn && o.ActorFactionId == player && o.SourceCityId == city.Id))
        {
            // Recruitment precedes relief. Use the requested strength as an upper bound, without rolling RNG.
            if (order.Type == CommandType.Recruit) loss += RecruitRules.GetRecruitLoyaltyPenalty(order.TroopsToSend);
            // The treasury and granary already reflect these reservations.
            if (order.Type == CommandType.CivilRelief) gain += CommandResolver.ReliefGain(order.GoldToSend, order.FoodToSend);
        }
        return new(q, city, q.Deadline - QuestRules.Date(world), Math.Min(city.Loyalty, loss), gain,
            gain > 0 || (city.LastCivilReliefYear == world.Year && city.LastCivilReliefMonth == world.Month),
            city.OfficerIds.Any(id => world.GetOfficer(id) is { } officer && CommandOfficerAssignmentRules.CanReceiveOrder(world, officer)));
    }
}
