using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Recompute after each order so the next city sees the troops already dispatched.
internal static class AiFronts
{
    internal static int[] CityOrder(WorldState w, int actor)
    {
        var cities = w.Cities.Where(c => c.OwnerFactionId == actor);
        if (w.GetFaction(actor) is { } f && AiNationalPlanning.Current(w, f) is { } plan)
        {
            int main = plan.Objective == AiObjective.Capture ? plan.CityId : 0;
            cities = cities.OrderByDescending(c => c.Id == main).ThenByDescending(c => c.Id == f.Preparation?.SourceCityId);
        }
        return cities.Select(c => c.Id).ToArray();
    }

    internal static int RestMonths(WorldState w, CityData c)
    {
        int remaining = 0;
        foreach (var loss in AiStrategicMemory.Losses(w, c.OwnerFactionId))
        {
            if (loss.Source != c.Id && loss.OtherSources?.Contains(c.Id) != true) continue;
            int elapsed = QuestRules.Date(w) - loss.Date;
            if (elapsed is < 0 or > 2) continue;
            int rest = loss.Heavy ? 2 : 1;
            remaining = Math.Max(remaining, rest + 1 - elapsed);
        }
        return remaining;
    }

    internal static int FoodNeeded(FactionPolicy policy, int troops) =>
        policy.FoodReserve + 2 * TurnManager.MonthlyTroopUpkeep(troops);

    internal static int FlankReserve(WorldState w, CityData c, int target, int floor)
    {
        var threats = c.ConnectedCityIds.Distinct().Where(id => id != target)
            .Select(w.GetCity).OfType<CityData>().Where(t => t.OwnerFactionId > 0 &&
                t.OwnerFactionId != c.OwnerFactionId &&
                !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, c.OwnerFactionId, t.OwnerFactionId))
            .Select(t => DiplomacyScoreRules.EstimateTroops(w, c.OwnerFactionId, t))
            .OrderByDescending(n => n).Take(2).ToArray();
        if (threats.Length == 0) return floor;
        return Math.Max(floor, threats[0] / 2 + (threats.Length > 1 ? threats[1] / 3 : 0));
    }

    internal static int Strength(ActiveBattleCampaignData battle, CampaignBattleSide side) =>
        battle.Teams.Where(t => t.Side == side && t.Location is CampaignTeamLocation.Field or
                CampaignTeamLocation.InnerCity or CampaignTeamLocation.Reserve)
            .Sum(t => Math.Max(0, t.ActiveTroops));

    // Count orders only until the campaign places their teams on the field.
    internal static int Incoming(ActiveBattleCampaignData battle, CampaignBattleSide side) =>
        battle.Reinforcements.Where(r => r.Side == side && r.Status is ReinforcementStatus.Traveling or
            ReinforcementStatus.Arrived or ReinforcementStatus.Reserve)
            .SelectMany(r => r.Teams).Where(t => t.Location is CampaignTeamLocation.Traveling or CampaignTeamLocation.Reserve &&
                !battle.Teams.Any(active => active.ReinforcementOrderId == t.ReinforcementOrderId &&
                    active.OfficerId == t.OfficerId && active.Side == side))
            .Sum(t => Math.Max(0, t.ActiveTroops));

    internal static bool UnderPressure(WorldState w, int actor) =>
        w.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved && !b.IsCaravanEscortBattle &&
            b.DefenderFactionId == actor && Strength(b, CampaignBattleSide.Attacker) >
            Strength(b, CampaignBattleSide.Defender) + Incoming(b, CampaignBattleSide.Defender));

    internal static bool CanExtend(WorldState w, int actor, FactionPolicy policy)
    {
        if (UnderPressure(w, actor)) return false;
        foreach (var c in w.Cities.Where(c => c.OwnerFactionId == actor && AiCityDivision.For(w, c) is { Front: true }))
        {
            var incoming = w.PendingCommands.Where(p => p.ActorFactionId == actor && p.Type == CommandType.Move &&
                p.TargetCityId == c.Id).ToArray();
            if (c.Troops + incoming.Sum(p => p.TroopsToSend) < policy.Garrison ||
                c.Food + incoming.Sum(p => p.FoodToSend) < policy.FoodReserve) return false;
        }
        return true;
    }

    internal static bool Opening(WorldState w, CityData source, CityData target) =>
        target.OwnerFactionId > 0 && w.CanFactionViewCity(source.OwnerFactionId, target.Id) &&
        target.Defense < 40 && target.Troops * 4L <= source.Troops;
}
