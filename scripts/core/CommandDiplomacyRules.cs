using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CommandDiplomacyRules
{
    internal static DiplomacyRelationData GetOrCreateDiplomacyRelation(WorldState world, int factionAId, int factionBId)
    {
        var low = Math.Min(factionAId, factionBId);
        var high = Math.Max(factionAId, factionBId);
        var existing = world.DiplomacyRelations.FirstOrDefault(relation =>
            relation.FactionAId == low &&
            relation.FactionBId == high);
        if (existing != null)
        {
            return existing;
        }

        var relation = new DiplomacyRelationData
        {
            FactionAId = low,
            FactionBId = high
        };
        world.DiplomacyRelations.Add(relation);
        return relation;
    }

    internal static DiplomacyRelationData? FindDiplomacyRelation(WorldState world, int factionAId, int factionBId)
    {
        var low = Math.Min(factionAId, factionBId);
        var high = Math.Max(factionAId, factionBId);
        return world.DiplomacyRelations.FirstOrDefault(relation =>
            relation.FactionAId == low &&
            relation.FactionBId == high);
    }

    internal static bool HasActiveDiplomacyBlock(WorldState world, int factionAId, int factionBId)
    {
        var relation = FindDiplomacyRelation(world, factionAId, factionBId);
        return relation != null &&
               relation.Status is DiplomacyStatusType.Truce or DiplomacyStatusType.Alliance &&
               relation.RemainingMonths > 0;
    }

    internal static bool IsAttackBlockedByTreaty(WorldState world, PendingCommandData order) =>
        order.Type == CommandType.Attack && world.GetCity(order.TargetCityId) is { OwnerFactionId: > 0 } target &&
        HasActiveDiplomacyBlock(world, order.ActorFactionId, target.OwnerFactionId);

    internal static bool TargetsFaction(WorldState world, int cityId, int factionId) =>
        factionId > 0 && world.GetCity(cityId)?.OwnerFactionId == factionId;

    internal static bool TryBreakDiplomacyBlockForAttack(WorldState world, int attackerFactionId, int defenderFactionId)
    {
        var relation = FindDiplomacyRelation(world, attackerFactionId, defenderFactionId);
        if (relation == null ||
            relation.Status is not (DiplomacyStatusType.Truce or DiplomacyStatusType.Alliance) ||
            relation.RemainingMonths <= 0)
        {
            return false;
        }

        relation.Status = DiplomacyStatusType.Neutral;
        relation.RemainingMonths = 0;
        relation.RelationScore = Math.Clamp(relation.RelationScore - 18, -100, 100);
        DiplomacyScoreRules.AdjustTrust(relation, defenderFactionId, -35);
        if (attackerFactionId == relation.FactionAId)
            relation.DistrustAUntil = QuestRules.Date(world) + 12;
        else
            relation.DistrustBUntil = QuestRules.Date(world) + 12;
        if (world.GetFaction(attackerFactionId) is { } breaker)
            breaker.DiplomaticCredit = Math.Max(0, breaker.DiplomaticCredit - 20);
        relation.LastUpdatedYear = world.Year;
        relation.LastUpdatedMonth = world.Month;
        return true;
    }

}
