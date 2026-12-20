using System;
using System.Collections.Generic;
using Godot;
using static ThreeKingdom.Battle.BattleAiSettings;
using static ThreeKingdom.Battle.BattleBalanceSettings;

namespace ThreeKingdom.Battle;

// Pure decisions over facts supplied by the battle scene; no pathfinding or actions.
internal static class BattleAiSupplyPlanner
{
    internal const int Urgent = 5000;
    internal static int RecoveryPriority(int recoverable, bool vulnerable, int morale) =>
        (recoverable > 0 && vulnerable ? 5 * Urgent :
            recoverable >= SupplyCartWoundedRecoveryAmount || morale <= LowMoraleMovePenaltyThreshold ? Urgent : 0);

    internal static int RepairPriority(bool self, bool critical, bool assaultEngine) =>
        self && critical ? 6 * Urgent : critical ? 2 * Urgent : assaultEngine ? 500 : 0;

    internal static int AmmoPriority(int remaining, bool catapult) =>
        remaining == 0 ? (catapult ? 4 * Urgent : 3 * Urgent) : 0;

    internal const int WallReliefTurns = 4;

    // Allow immediate triage, then reload before further noncritical treatment.
    internal static int WallAmmoPriority(int ammo, int turnsWaiting) =>
        ammo == 0 && turnsWaiting > 0 ? 6 * Urgent : Urgent + 2000;

    internal static bool ReadyToReturn(int ammo, int oldAmmo, int wounded, int oldWounded) =>
        ammo > 0 && (ammo > oldAmmo || wounded < oldWounded);

    internal static bool NeedsWallRelief(int recoverable, bool vulnerable, int? ammo, bool engaged,
        bool lowAmmo = false, bool covered = false, bool guardedExit = false) =>
        (!engaged || covered || (lowAmmo && guardedExit)) &&
        (lowAmmo || ammo == 0 || recoverable > 0 && (vulnerable || recoverable >= SupplyCartWoundedRecoveryAmount));

    internal static bool NeedsSupport(bool sameCart, bool siegeEngine, int hitPoints, int maxHitPoints,
        int wounded, int? morale, int? ammo, int? maxAmmo)
    {
        if (sameCart)
            return siegeEngine && hitPoints < maxHitPoints;

        return wounded > 0 || morale.HasValue && morale.Value < DefaultUnitMorale ||
               siegeEngine && hitPoints < maxHitPoints ||
               ammo.HasValue && maxAmmo.HasValue && ammo.Value < maxAmmo.Value;
    }

    internal static int MoraleScore(int morale, float multiplier) =>
        Mathf.RoundToInt(Mathf.Max(0, DefaultUnitMorale - morale) * 10 * multiplier);

    internal static int RecoveryScore(int wounded, float multiplier) =>
        Mathf.RoundToInt(Mathf.Min(SupplyCartWoundedRecoveryAmount, wounded) * 2 * multiplier);

    internal static int RepairScore(int missingHitPoints, float multiplier) =>
        Mathf.RoundToInt(Mathf.Min(SupplyCartRepairAmount, missingHitPoints) * 2 * multiplier);

    internal static int WeaponScore(int currentAmmo, int maxAmmo, int attackDamage, bool catapult, int intelligence)
    {
        if (maxAmmo <= 0 || currentAmmo >= maxAmmo)
            return 0;

        var score = attackDamage * (maxAmmo - currentAmmo) / maxAmmo;
        if (currentAmmo == 0)
            score += AiAmmoDepletedResupplyBonus;
        if (catapult)
            score += AiCatapultAmmoResupplyBonus + intelligence * 4;
        return score;
    }

    // Index zero is the current position. Remaining positions have already
    // passed the scene's reachability and safety checks.
    internal static List<(int Index, bool Weapon, int Score)> BuildPlans(
        IReadOnlyList<(int Recovery, int Weapon, int Distance)> positions)
    {
        var plans = new List<(int Index, bool Weapon, int Score)>();
        for (var i = 0; i < positions.Count; i++)
        {
            var candidate = positions[i];
            var cost = i == 0 ? 0 : candidate.Distance * 100;
            if (candidate.Recovery > 0)
                plans.Add((i, false, candidate.Recovery - cost));
            if (candidate.Weapon > 0)
                plans.Add((i, true, candidate.Weapon - cost));
        }
        return plans;
    }

    // Scene supplies only paths that A* found. Preserve original stable ties.
    internal static int SelectApproachIndex(IReadOnlyList<(int Score, int Energy, int Steps)> candidates)
    {
        var best = -1;
        for (var i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            if (best < 0 || c.Score > candidates[best].Score ||
                c.Score == candidates[best].Score && (c.Energy < candidates[best].Energy ||
                c.Energy == candidates[best].Energy && c.Steps < candidates[best].Steps))
                best = i;
        }
        return best;
    }
}
