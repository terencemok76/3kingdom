using Godot;
using System;
using System.Linq;
using static ThreeKingdom.Battle.BattleUnitTypes;
using static ThreeKingdom.Battle.BattleBalanceSettings;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private bool InsidePalacePatrol(BattleGridKey grid, BattleOccupantInfo guard)
    {
        if (grid.Level != 0 || !IsWithinMap(grid.Grid)) return false;
        if (ScenarioType != BattleScenarioType.PalaceDefense) return IsInsideCityGroundGrid(grid.Grid);
        int radius = guard.TroopType switch
        {
            TroopCavalry => 10,
            TroopSpearman => 7,
            TroopWorker => 5,
            _ => 4
        };
        return grid.Y <= 15 && GetManhattanDistance(grid.Grid, BattleMapData.PalaceSteps) <= radius;
    }

    // Use live positions and ammunition, including when a new month starts from a snapshot.
    private bool CanAdvancePalaceLine(BattleOccupantInfo unit, BattleGridKey destination, BattleGridKey target)
    {
        if (ScenarioType != BattleScenarioType.PalaceDefense) return true;
        int front = BattleMapData.PalaceSteps.Y + 2;
        // Never delay an interception inside the formation or a counterattack at the steps.
        if (target.Y <= front + 1 && destination.Y <= front + 1) return true;
        var comrades = GetAllBattlePieces().Where(p => IsPalaceGuard(p.Occupant) &&
            p.Occupant.Marker != unit.Marker && p.Occupant.HitPoints > 0 && !IsMessed(p.Occupant)).ToArray();
        bool covered = comrades.Any(p => p.Occupant.TroopType is TroopArcher or TroopCrossbow &&
            p.Occupant.WeaponAmmo > 0 && p.Grid.Level == target.Level &&
            GetManhattanDistance(p.Grid.Grid, target.Grid) <= GetEffectiveAttackRange(p.Occupant, p.Grid));
        bool flank = comrades.Any(p => p.Occupant.TroopType is TroopInfantry or TroopSpearman or TroopCavalry &&
            GetManhattanDistance(p.Grid.Grid, destination.Grid) <= 2);
        if (unit.TroopType == TroopCavalry)
            return destination.Y <= front + 2 && (covered || target.Y <= front + 1);
        // A depleted or isolated line defends the avenue instead of pursuing through the ponds.
        return destination.Y <= front + 1 && (covered || (flank && target.Y <= front + 2));
    }

    private void ExecutePalaceTactics(BattleGridKey grid, BattleOccupantInfo guard)
    {
        _selectedUnit = guard;
        _selectedUnitGrid = grid;
        if (guard.TroopType == TroopSupplyCart)
        {
            var danger = GetSupplyDanger(guard);
            if (!IsMessed(guard) && TryEvadeCartThreat(grid, guard, danger)) return;
            // Continuous small heals on a vulnerable unit otherwise outrank even an
            // empty quiver every turn, including during the siege before the palace transition.
            var plans = GetAiSupplyPlans(grid, guard, danger)
                .OrderByDescending(p => p.Kind == AiSupplyActionKind.WeaponResupply &&
                    PlanAmmoTransfers(p.ActionGrid, guard, true).Any(t => t.Occupant.WeaponAmmo == 0))
                .ThenByDescending(p => p.Score);
            foreach (var plan in plans)
                if (TryExecuteAiSupplyPlan(grid, guard, plan, 0)) return;
            if (!IsMessed(guard) && TryGetAiSupplyApproach(grid, guard, out var stop, out _, out _, out _, out _) &&
                TryExecuteBattleActionIntent(new(BattleActionKind.Move, grid, stop, MarkActedAfterMove: true), guard)) return;
            MarkUnitActed(guard);
            return;
        }
        var fire = GetAiExtinguishPlans(grid, guard)
            .Where(plan => plan.TargetGrid != grid && plan.ProtectedUnits > 0)
            .OrderByDescending(plan => plan.Score).FirstOrDefault();
        if (fire.ProtectedUnits > 0 && TryExecuteAiExtinguishStrategy(grid, guard, fire, 0)) return;
        if (guard.TroopType == TroopWorker && !IsMessed(guard) && TryPalaceEngineering(grid, guard)) return;
        if (guard.TroopType == TroopCavalry)
        {
            foreach (var target in CalculateChargeTargetGrids(grid, guard))
                if (TryGetAiOrdinaryAttackTarget(target, guard.TeamName, out var enemy) &&
                    enemy.TroopType != TroopSpearman && TryGetChargeDestinationGrid(grid, target, out var landing) &&
                    IsAiSafeMovementDestination(landing) && CanAdvancePalaceLine(guard, landing, target) &&
                    TryExecuteBattleActionIntent(new(BattleActionKind.Charge, grid, target), guard)) return;
        }
        if (guard.TroopType == TroopSpearman && CanUseAttackCommand(guard))
        {
            foreach (var target in CalculateAttackableGrids(grid, guard))
                if (TryGetAiOrdinaryAttackTarget(target, guard.TeamName, out var enemy) &&
                    enemy.TroopType == TroopCavalry &&
                    TryExecuteBattleActionIntent(new(BattleActionKind.Attack, grid, target), guard)) return;
        }
        // If the enemy closed the gap, try to shoot from behind the line before
        // committing to a stationary attack. Preserve immediate empty-quiver melee.
        bool ranged = guard.TroopType is TroopArcher or TroopCrossbow;
        bool pressed = ranged && guard.WeaponAmmo > 0 && ScenarioType == BattleScenarioType.PalaceDefense &&
            GetOrthogonalNeighborGridKeys(grid).Any(g => TryGetAiOrdinaryAttackTarget(g, guard.TeamName, out _));
        if (pressed && TryPalaceFiringPosition(grid, guard, shotOnly: true)) return;
        // Joint attacks must not spend player-controlled units' energy.
        if (TryGetBestUnionAttackCandidate(out var joint) &&
            joint.Participants.All(p => p.Occupant.ControllerType == guard.ControllerType))
        {
            ExecuteUnionAttack(joint);
            if (HasUnitActed(guard)) return;
        }
        if (CanUseAttackCommand(guard) && TryExecuteAiAttack(grid, guard)) return;
        if (ranged)
        {
            if (!pressed && TryPalaceFiringPosition(grid, guard)) return;
        }
        else if (guard.TroopType != TroopWorker && TryExecuteAiMoveAndAttack(grid, guard)) return;
        if (ScenarioType == BattleScenarioType.PalaceDefense && !IsMessed(guard))
        {
            var post = PalacePosts[PalaceGuardId - guard.CampaignTeamId];
            int distance = GetManhattanDistance(grid.Grid, post);
            if (distance > 0)
            {
                foreach (var step in CalculateReachableGrids(grid, guard.Energy, GetAvailableMoveRange(guard))
                    .Where(g => GetManhattanDistance(g.Grid, post) < distance && IsAiSafeMovementDestination(g))
                    .OrderBy(g => GetManhattanDistance(g.Grid, post)))
                    if (TryExecuteBattleActionIntent(new(BattleActionKind.Move, grid, step, MarkActedAfterMove: true), guard)) return;
            }
        }
        if (CanUseGuard(guard) && TryExecuteBattleActionIntent(new(BattleActionKind.Guard, grid, grid), guard)) return;
        MarkUnitActed(guard);
    }

    // Keep the front rank available for spears and cavalry.
    private bool TryPalaceFiringPosition(BattleGridKey source, BattleOccupantInfo unit, bool shotOnly = false)
    {
        if (IsMessed(unit) || unit.HasAttackedThisTurn) return false;
        var enemies = GetAllBattlePieces().Where(p => IsAttackerPiece(p.Occupant) &&
            p.Occupant.HitPoints > 0 && !IsHiddenFromSide(p.Occupant, unit.TeamName)).ToArray();
        // Fences on the shoulders of the avenue can trap shooters on the far side.
        // Leave the road in front of the infantry to mobile melee formations.
        bool BehindLine(BattleGridKey pos) =>
            (ScenarioType != BattleScenarioType.PalaceDefense || pos.Y <= BattleMapData.PalaceSteps.Y + 2) &&
            IsAiSafeMovementDestination(pos) &&
            !enemies.Any(e => e.Grid.Level == pos.Level && GetManhattanDistance(e.Grid.Grid, pos.Grid) <= 1);
        var cart = GetAllBattlePieces().FirstOrDefault(p => IsPalaceGuard(p.Occupant) &&
            p.Occupant.TroopType == TroopSupplyCart && p.Occupant.HitPoints > 0 && p.Occupant.Stock.Arrows > 0);
        bool InReach(BattleGridKey pos) => cart.Occupant != null &&
            Math.Max(Math.Abs(pos.X - cart.Grid.X), Math.Abs(pos.Y - cart.Grid.Y)) == 1;
        if (unit.WeaponAmmo > 0 && unit.Energy >= NormalAttackEnergyCost && CanUseAttackCommand(unit))
        {
            var shots = CalculateReachableGrids(source, unit.Energy - NormalAttackEnergyCost, GetAvailableMoveRange(unit))
                .Where(BehindLine)
                .SelectMany(pos => CalculateAttackableGrids(pos, unit)
                    .Where(target => TryGetAiOrdinaryAttackTarget(target, unit.TeamName, out _))
                    .Select(target => (Pos: pos, Target: target)))
                .OrderByDescending(p => InReach(p.Pos))
                .ThenByDescending(p => GetManhattanDistance(p.Pos.Grid, p.Target.Grid))
                .ThenBy(p => GetManhattanDistance(source.Grid, p.Pos.Grid));
            foreach (var (pos, target) in shots)
            {
                if (!TryGetAiOrdinaryAttackTarget(target, unit.TeamName, out var enemy)) continue;
                int score = GetAiOffensiveActionScore(target, unit.TeamName, enemy, GetAttackDamageAgainst(unit, enemy), 0);
                if (TryExecuteAiMoveAndAttack(source, unit, pos, target, score, 0)) return true;
            }
        }
        if (shotOnly || cart.Occupant == null || !cart.Occupant.Stock.NeedsAiAmmo(unit.TroopType, unit.WeaponAmmo)) return false;
        if (InReach(source)) return CanUseGuard(unit) &&
            TryExecuteBattleActionIntent(new(BattleActionKind.Guard, source, source), unit);
        // After a withdrawal the cart may be more than one move away. An empty
        // company can close the gap in stages without crossing the infantry line.
        int Gap(BattleGridKey pos) => Math.Max(Math.Abs(pos.X - cart.Grid.X), Math.Abs(pos.Y - cart.Grid.Y));
        bool regroup = ScenarioType == BattleScenarioType.PalaceDefense && unit.WeaponAmmo == 0;
        foreach (var pos in CalculateReachableGrids(source, unit.Energy, GetAvailableMoveRange(unit))
                     .Where(p => (InReach(p) || (regroup && Gap(p) < Gap(source))) && BehindLine(p))
                     .OrderBy(Gap).ThenBy(p => GetManhattanDistance(source.Grid, p.Grid)))
            if (TryExecuteBattleActionIntent(new(BattleActionKind.Move, source, pos, MarkActedAfterMove: true), unit)) return true;
        // Do not alternate between the rally point and the original post when the
        // cart has to evade for one turn. The cart can supply from a diagonal.
        return regroup && Gap(source) <= 2 && BehindLine(source) && CanUseGuard(unit) &&
            TryExecuteBattleActionIntent(new(BattleActionKind.Guard, source, source), unit);
    }

    private bool TryPalaceEngineering(BattleGridKey grid, BattleOccupantInfo guard)
    {
        if (_mapData == null) return false;
        if (ScenarioType != BattleScenarioType.PalaceDefense)
        {
            foreach (var repair in GetAiGateRepairPlans(grid, guard).OrderByDescending(p => p.Score))
                if (TryExecuteAiGateRepair(grid, guard, repair, 0)) return true;
            return TryExecuteSiegeEngineering(new[] { (grid, guard) });
        }

        // Barricade one shoulder of the approach. Keep the central avenue open for sorties.
        foreach (var enemy in GetAllBattlePieces().Where(p => IsAttackerPiece(p.Occupant) &&
                     !p.Occupant.IsHidden && p.Grid.Y >= 8 && p.Grid.Y <= 14)
                     .OrderBy(p => p.Grid.Y))
        {
            var fence = new Vector2I(enemy.Grid.X < BattleMapData.PalaceSteps.X ? 11 : 13, 8);
            if (GetManhattanDistance(enemy.Grid.Grid, fence) > 6 ||
                !CanInstallWoodFence(fence, _mapData.GetCell(fence.X, fence.Y))) continue;
            if (GetManhattanDistance(grid.Grid, fence) == 1)
                return TryExecuteBattleActionIntent(new(BattleActionKind.Work, grid, ToGroundGridKey(fence),
                    UseWoodFenceWork: true), guard);
            if (TryGetSiegeWorkApproach(grid, guard, fence, out var step) && IsAiSafeMovementDestination(step))
                return TryExecuteBattleActionIntent(new(BattleActionKind.Move, grid, step, MarkActedAfterMove: true), guard);
        }
        return false;
    }
}
