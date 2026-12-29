using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class AiSiegeAssessment
{
    // Caller has already checked intelligence. Model a generic garrison instead of enemy
    // officers, equipment, deployments or pending orders. The result is a scenario, not odds.
    internal static int DesiredForce(CityData target) =>
        (int)Math.Ceiling(target.Troops * 1.4 * (1 + target.Defense / 250.0));

    internal static bool Concentrate(WorldState w, int actor, CityData target, FactionPolicy policy) =>
        target.OwnerFactionId > 0 && policy.Foreign != ForeignPolicy.Peaceful &&
        policy.Domestic is not (DomesticPolicy.Recovery or DomesticPolicy.Defense) &&
        w.Cities.Count(c => c.OwnerFactionId == actor) >= 3 &&
        w.Cities.Count(c => c.OwnerFactionId > 0) * 4 >= w.Cities.Count * 3;

    internal static int Score(WorldState w, CityData source, CityData target, List<AttackOfficerDeploymentData> troops,
        IReadOnlyList<BattleSupportDeploymentData>? support = null, int grain = 0)
    {
        if (!w.CanFactionViewCity(source.OwnerFactionId, target.Id)) return 0;
        int sent = troops.Sum(t => t.TroopCount) + (support?.Sum(s => s.TotalEngineerCount) ?? 0);
        if (sent <= 0) return -300;
        var defense = new CityData { InfantryTroops = target.Troops, Defense = target.Defense };
        var projection = new CombatResolver().Resolve(w, source, defense, sent,
            troops.Select(t => t.OfficerId).ToList(), troops, support: support, grain: grain);
        return (projection.AttackerWon ? 240 : -100) - 200 * projection.AttackerLosses / sent;
    }
}
