using System.Collections.Generic;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

// Compares facts collected by the scene without accessing nodes or battle state.
internal static class BattleAiSiegePlanner
{
    // A local fallback has no proof that stepping sideways leads anywhere.
    // Full routes may still detour around a wall, as may escapes from fire.
    internal static bool HoldBlockedApproach(bool fullRoute, bool safe, int current, int next) =>
        !fullRoute && safe && current <= 3 && next >= current;

    internal static bool CanYieldForRam(string troop, bool assigned, bool disabled) =>
        !assigned && !disabled && troop is not (TroopRam or TroopLadder);

    // Prefer a clear path when two routes cost the same. A short detour is
    // cheaper than making several friendly formations give up their actions.
    internal static int RamRouteCost(int energy, int blockers) => energy + 2 * blockers;

    internal static bool IsRamYieldSafe(bool onRoute, bool onBridge, bool safe, int threat, int currentThreat) =>
        !onRoute && !onBridge && safe && threat <= currentThreat;

    internal static bool ShouldRelocateLadder(int openings, bool friendlyOnLanding) =>
        openings == 0 && !friendlyOnLanding;

    internal static int ClimberScore(string troop, int steps, bool reachesWall) =>
        (reachesWall ? 100 : 0) + (troop is TroopInfantry or TroopSpearman ? 50 : 0) - steps;

    // A short diversion can bypass a friendly blocker. A trip along the
    // entire wall is too slow to answer an immediate threat at a nearby gate.
    internal static bool TimelyGateRoute(int steps, int distance, int moveRange) =>
        steps <= distance + moveRange;

    internal static bool AvoidStairReversal(int elapsed, bool vulnerable, bool supplied, bool inDanger) =>
        elapsed is >= 0 and <= 2 && !vulnerable && !supplied && !inDanger;

    internal static bool NeedsGateAid(int hp, int ramDamage, int ramDistance, int workerDistance) =>
        hp > 0 && ramDistance <= 3 && workerDistance <= (hp <= ramDamage ? 1 : 2);

    internal static bool NeedsEmergencyPatch(int hp, int ramDamage, int ramDistance) =>
        hp > 0 && hp <= ramDamage && ramDistance <= 2;

    internal static bool CanScreen(int distanceToGate, int distanceToAlly, int enemyDistance, bool inside) =>
        inside && distanceToGate <= 4 && distanceToAlly == 1 && enemyDistance <= 3;

    internal static bool PreferFlank(int sideDistance, int gateDistance, bool gateBlocked) =>
        gateBlocked || sideDistance < gateDistance;

    internal enum WallOrder { None, Ranged, Support, Return }

    internal static bool IsWallMelee(string troop) => troop is TroopSpearman or TroopInfantry;

    internal static WallOrder GetWallOrder(string troop, int level, bool inside, bool wallEnemy, bool cityThreat)
    {
        if (level == 0 && (!inside || cityThreat)) return WallOrder.None;
        if (troop is TroopArcher or TroopCrossbow)
            return cityThreat ? WallOrder.None : WallOrder.Ranged;
        if (!IsWallMelee(troop)) return WallOrder.None;
        if (wallEnemy) return WallOrder.Support;
        return level == 2 ? WallOrder.Return : WallOrder.None;
    }

    // A supplied archer can guard the stair without blocking friendly transit.
    internal static int WallPositionScore(bool canAttack, bool gate, int enemyDistance, int steps, bool supplied = false) =>
        (canAttack ? 1000 : 0) + (gate ? (supplied ? 40 : -35) : 0) - enemyDistance * 10 - steps * 4;

    internal static bool HoldBlockedInnerCityPursuit(bool isSiege, bool isDefender, bool isInside,
        bool hasFullRoute, bool hasInsideEnemy) =>
        isSiege && isDefender && isInside && !hasFullRoute && !hasInsideEnemy;

    internal static bool NeedsSealedGateBreach(bool anyOpenOrBrokenGate) =>
        !anyOpenOrBrokenGate;

    internal static bool CanAttackGate(bool isRam, bool isUnit, bool outsideWall, bool sealedGateNeedsBreach,
        int turnsToBreach, int damage, int defenderRepair)
    {
        var sealedGateBreach = sealedGateNeedsBreach && isUnit && outsideWall;
        var finishingAttack = isUnit && turnsToBreach <= 2;
        var repairStalemate = turnsToBreach > 1 && defenderRepair >= damage;
        return (isRam || finishingAttack || sealedGateBreach) && (!repairStalemate || sealedGateBreach);
    }

    internal static bool CanApproachGate(bool isRam, bool isUnit, bool outsideWall,
        bool sealedGateNeedsBreach, bool canAttack, int damage) =>
        isRam || (sealedGateNeedsBreach && isUnit && outsideWall && canAttack && damage > 0);

    internal static int AttackScore(int turns, int damage, bool isRam, int threat, int intelligence) =>
        12000 - turns * 1200 + damage * 3 + (isRam ? 4000 : 0) +
        (turns == 1 ? 6000 : 0) - threat * (50 + intelligence) / 300;

    internal static int MoveScore(bool isRam, int support, int defenders, int energy, int steps,
        int threat, int intelligence) =>
        (isRam ? 4000 : 0) + support * 700 - defenders * (140 - intelligence / 2) -
        energy * 300 - steps * 40 - threat * (50 + intelligence) / 200;

    internal static int SelectAttackIndex(IReadOnlyList<(int Score, int Damage, int GateY, int GateX)> candidates)
    {
        var best = -1;
        for (var i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            if (best < 0 || c.Score > candidates[best].Score ||
                (c.Score == candidates[best].Score && (c.Damage > candidates[best].Damage ||
                (c.Damage == candidates[best].Damage && (c.GateY < candidates[best].GateY ||
                (c.GateY == candidates[best].GateY && c.GateX < candidates[best].GateX))))))
                best = i;
        }
        return best;
    }

    internal static int SelectMoveIndex(IReadOnlyList<(int Score, int Energy, int Steps, int GateY, int GateX)> candidates)
    {
        var best = -1;
        for (var i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            if (best < 0 || c.Score > candidates[best].Score ||
                (c.Score == candidates[best].Score && (c.Energy < candidates[best].Energy ||
                (c.Energy == candidates[best].Energy && (c.Steps < candidates[best].Steps ||
                (c.Steps == candidates[best].Steps && (c.GateY < candidates[best].GateY ||
                (c.GateY == candidates[best].GateY && c.GateX < candidates[best].GateX))))))))
                best = i;
        }
        return best;
    }
}
