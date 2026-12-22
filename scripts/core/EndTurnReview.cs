using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record EndTurnCityReview(CityData City, List<OfficerData> Idle,
    List<InternalAffairsScheduleData> Paused, List<PendingCommandData> Orders, bool AuthorityBlocked)
{
    internal static bool LacksFood(PendingCommandData order) =>
        order.Type == CommandType.Attack && order.TroopsToSend > 0 && order.FoodToSend <= 0;

    internal bool NeedsAttention => AuthorityBlocked || Paused.Count > 0 || Orders.Any(LacksFood);
}

internal static class EndTurnReview
{
    internal static List<EndTurnCityReview> Collect(WorldState world, int factionId)
    {
        if (world.IsBattleResolutionPhase || factionId <= 0) return new();
        var orders = world.PendingCommands.Where(c => c.ActorFactionId == factionId && !c.Withdrawn && c.Type != CommandType.Pass)
            .ToLookup(c => c.SourceCityId);
        var reserved = orders.SelectMany(g => g).SelectMany(c => c.OfficerIds).ToHashSet();
        var paused = world.InternalAffairsSchedules.Where(s => s.State == InternalAffairsScheduleState.Paused)
            .ToLookup(s => s.CityId);
        var rows = new List<EndTurnCityReview>();
        foreach (var city in world.Cities.Where(c => c.OwnerFactionId == factionId))
        {
            var delegated = city.PrefectAuthorizationType is PrefectAuthorizationType.Half or PrefectAuthorizationType.Full;
            List<OfficerData> idle = delegated ? new() : city.OfficerIds.Distinct()
                .Where(id => !reserved.Contains(id)).Select(world.GetOfficer)
                .OfType<OfficerData>().Where(o => o.CityId == city.Id && o.CaptiveFactionId <= 0 &&
                    o.JailedCityId <= 0 && CommandOfficerAssignmentRules.CanReceiveOrder(world, o)).ToList();
            // Delegation affects idle reminders only. Player orders and stalled work still matter.
            var row = new EndTurnCityReview(city, idle, paused[city.Id].ToList(), orders[city.Id].ToList(),
                delegated && AuthorityBlockTrackingRules.WasBlockedLastSettlement(city, world.Year, world.Month));
            if (idle.Count > 0 || row.NeedsAttention || row.Orders.Count > 0) rows.Add(row);
        }
        return rows.OrderByDescending(r => r.NeedsAttention).ThenByDescending(r => r.Idle.Count).ToList();
    }

    internal static bool ShouldShow(List<EndTurnCityReview> rows, bool hasForms, bool skipRoutine) =>
        hasForms || rows.Any(r => r.NeedsAttention || (!skipRoutine &&
            (r.Idle.Count > 0 || r.Orders.Any(c => !c.IsTraveling))));
}
