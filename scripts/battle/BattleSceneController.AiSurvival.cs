using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattleAiSettings;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    // A small surviving detachment can stay behind a stronger nearby ally
    // without automatically leaving the battle or giving up a decisive hit.
    // Siege movement must not consume a vulnerable team's action when it can
    // immediately land a valuable hit against a nearby weakened enemy.
    private bool TryExecuteAiWorthwhileWeakAttack(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        foreach (var (source, unit) in candidates.Where(c => c.Occupant.Category == CategoryUnit &&
                     c.Occupant.TroopCount > 0 && !string.IsNullOrWhiteSpace(c.Occupant.OfficerName) &&
                     string.IsNullOrEmpty(GetCampaignTeam(c.Occupant)?.CooperationObjective)))
        {
            if (unit.Energy < NormalAttackEnergyCost || !CanUseAttackCommand(unit) ||
                !GetAllBattlePieces().Any(e => e.Occupant.TeamName == unit.TeamName &&
                    e.Occupant.Marker != unit.Marker && e.Occupant.Category == CategoryUnit &&
                    (long)e.Occupant.TroopCount >= (long)unit.TroopCount * 2 &&
                    GetManhattanDistance(source.Grid, e.Grid.Grid) <= 4)) continue;
            var threat = GetAiThreatScore(source, unit);
            var combat = GetOfficerBattleAttribute(unit.OfficerName);
            var intelligence = GetOfficerTacticalIntelligence(unit.OfficerName);
            foreach (var targetGrid in CalculateAttackableGrids(source, unit))
            {
                if (!TryGetAiOrdinaryAttackTarget(targetGrid, unit.TeamName, out var target) || target.Category != CategoryUnit) continue;
                var damage = CapUnitCasualties(target, GetAttackDamageAgainst(unit, target));
                if (!BattleAiScoring.IsWorthwhileWeakTeamAttack(damage, target.TroopCount, threat, combat, intelligence)) continue;
                var score = GetAiOffensiveActionScore(targetGrid, unit.TeamName, target, damage, supportCount: 0);
                return TryExecuteAiAttack(source, unit, targetGrid, score, GetAiDecisionNoise(source, targetGrid, 1));
            }
        }
        return false;
    }

    private bool TryExecuteAiWeakUnitReposition(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        foreach (var (source, unit) in candidates.Where(c => c.Occupant.Category == CategoryUnit &&
                     !string.IsNullOrWhiteSpace(c.Occupant.OfficerName) && c.Occupant.TroopCount > 0 &&
                     string.IsNullOrEmpty(GetCampaignTeam(c.Occupant)?.CooperationObjective)))
        {
            var allies = GetAllBattlePieces().Where(e => e.Occupant.TeamName == unit.TeamName &&
                e.Occupant.Marker != unit.Marker && e.Occupant.Category == CategoryUnit &&
                e.Occupant.TroopCount >= unit.TroopCount * 2 &&
                GetManhattanDistance(source.Grid, e.Grid.Grid) <= 4).ToList();
            if (allies.Count == 0 || GetAiBestOffensiveActionScore(source, unit) >= BattleAiScoring.DecisiveActionScore) continue;
            var threat = GetAiThreatScore(source, unit);
            if (threat <= 0 || HasWorthwhileWeakTeamAttack(source, unit, threat)) continue;
            _selectedUnit = unit;
            _selectedUnitGrid = source;
            var destinations = CalculateReachableGrids(source, GetAvailableMoveEnergy(unit), GetAvailableMoveRange(unit))
                .Where(g => g != source && IsAiSafeMovementDestination(g) &&
                            !IsAiSiegeApproachReservedGrid(g, unit.TeamName) &&
                            allies.Any(a => GetManhattanDistance(g.Grid, a.Grid.Grid) <= 4))
                .Select(g => (Grid: g, Threat: GetAiThreatScore(g, unit)))
                .Where(candidate => candidate.Threat < threat)
                .OrderBy(candidate => candidate.Threat)
                .ThenBy(candidate => GetManhattanDistance(source.Grid, candidate.Grid.Grid)).ToList();
            if (destinations.Count == 0) continue;
            var destination = destinations[0].Grid;
            FocusCameraOnBattleGrid(source);
            AppendBattleLog(unit, "AI", BattleFormat("log.ai.weak_reposition", "Decision: preserve weak team; move from {0} to {1} near stronger allies.", source, destination));
            return TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, source, destination), unit);
        }
        return false;
    }

    private bool HasWorthwhileWeakTeamAttack(BattleGridKey source, BattleOccupantInfo unit, int threat)
    {
        if (unit.Energy < NormalAttackEnergyCost || !CanUseAttackCommand(unit)) return false;
        var positions = CalculateReachableGrids(source, unit.Energy - NormalAttackEnergyCost, GetAvailableMoveRange(unit))
            .Where(grid => grid == source || IsAiSafeMovementDestination(grid)).ToList();
        if (!positions.Contains(source)) positions.Add(source);
        var combat = GetOfficerBattleAttribute(unit.OfficerName);
        var intelligence = GetOfficerTacticalIntelligence(unit.OfficerName);
        return positions.SelectMany(grid => CalculateAttackableGrids(grid, unit))
            .Distinct()
            .Any(grid => TryGetAiOrdinaryAttackTarget(grid, unit.TeamName, out var target) &&
                target.Category == CategoryUnit &&
                BattleAiScoring.IsWorthwhileWeakTeamAttack(CapUnitCasualties(target, GetAttackDamageAgainst(unit, target)), target.TroopCount, threat, combat, intelligence));
    }

    private bool TryExecuteBestAiSurvivalAction(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        var actions = new List<AiSurvivalAction>();
        foreach (var (sourceGrid, unit) in candidates)
        {
            if (unit.TroopType == TroopSupplyCart || !IsAiVulnerable(unit))
            {
                continue;
            }

            var intelligence = GetOfficerTacticalIntelligence(unit.OfficerName);
            var threat = GetAiThreatScore(sourceGrid, unit);
            // Equal cover on opposite sides of the palace ponds caused isolated attackers
            // to shuttle indefinitely. With no threat or relief cart, resume the assault.
            if (ScenarioType == BattleScenarioType.PalaceDefense && IsAttackerPiece(unit) &&
                threat == 0 && IsAiDefensivePosition(sourceGrid, unit.TeamName) &&
                !GetAllBattlePieces().Any(p => p.Occupant.TeamName == unit.TeamName &&
                    p.Occupant.TroopType == TroopSupplyCart)) continue;
            var immediateAttackScore = GetAiBestOffensiveActionScore(sourceGrid, unit);
            var enemyFoodPressure = GetAiEnemyFoodPressureScore(unit.TeamName);
            var safetyAction = GetAiBestSafetyMove(sourceGrid, unit, intelligence, enemyFoodPressure);
            if (safetyAction.HasValue && safetyAction.Value.Score > immediateAttackScore)
            {
                actions.Add(safetyAction.Value);
            }

            if (!IsAiAttackerHiddenEnemyFortressMission(unit.TeamName) &&
                CanUseGuard(unit) &&
                IsAiDefensivePosition(sourceGrid, unit.TeamName))
            {
                var guardAction = new AiSurvivalAction(
                    sourceGrid,
                    unit,
                    null,
                    AiSurvivalActionKind.Guard,
                    AiGuardSurvivalScore + threat + intelligence * 8 + enemyFoodPressure,
                    "guard favorable Building/Fortress position");
                if (guardAction.Score > immediateAttackScore)
                {
                    actions.Add(guardAction);
                }
            }

            if (unit.HitPoints <= unit.MaxHitPoints * AiCriticalHealthRatio && threat > immediateAttackScore)
            {
                var retreatDestination = GetAiRetreatExitAdvanceGrid(sourceGrid, unit);
                var retreatAction = new AiSurvivalAction(
                    sourceGrid,
                    unit,
                    retreatDestination,
                    CanRetreatFromGrid(sourceGrid, unit)
                        ? AiSurvivalActionKind.Retreat
                        : AiSurvivalActionKind.AdvanceToRetreatExit,
                    AiRetreatSurvivalScore + threat + intelligence * 12,
                    CanRetreatFromGrid(sourceGrid, unit)
                        ? "critical strength and projected enemy threat; reached exit"
                        : "critical strength and projected enemy threat; advancing to exit");
                if (retreatAction.Score > immediateAttackScore)
                {
                    if (retreatAction.Kind == AiSurvivalActionKind.Retreat || retreatDestination.HasValue)
                    {
                        actions.Add(retreatAction);
                    }
                }
            }

            if (!IsAiAttackerHiddenEnemyFortressMission(unit.TeamName) &&
                IsAiDefensivePosition(sourceGrid, unit.TeamName) &&
                threat > immediateAttackScore &&
                unit.Energy < NormalAttackEnergyCost)
            {
                var stayAction = new AiSurvivalAction(
                    sourceGrid,
                    unit,
                    null,
                    AiSurvivalActionKind.Stay,
                    AiBuildingCoverSurvivalScore + threat + intelligence * 6 + enemyFoodPressure,
                    "remain in favorable defensive position");
                if (stayAction.Score > immediateAttackScore)
                {
                    actions.Add(stayAction);
                }
            }
        }

        if (actions.Count == 0)
        {
            return false;
        }

        var chosenAction = actions
            .OrderByDescending(action => action.Score)
            .ThenByDescending(action => GetAiOfficerDecisionTieBreakScore(action.Unit))
            .First();
        return ExecuteAiSurvivalAction(chosenAction);
    }

    private AiSurvivalAction? GetAiBestSafetyMove(BattleGridKey sourceGrid, BattleOccupantInfo unit, int intelligence, int enemyFoodPressure)
    {
        var supplyGrids = GetAllBattlePieces()
            .Where(entry => entry.Occupant.TeamName == unit.TeamName && entry.Occupant.TroopType == TroopSupplyCart &&
                            IsPalaceGuard(entry.Occupant) == IsPalaceGuard(unit))
            .Select(entry => entry.Grid)
            .ToList();
        var candidates = CalculateReachableGrids(sourceGrid, GetAvailableMoveEnergy(unit), GetAvailableMoveRange(unit))
            .Where(IsAiSafeMovementDestination)
            .Select(destinationGrid => new BattleAiPlanner.SafetyMoveCandidate<BattleGridKey>(
                destinationGrid,
                GetAiThreatScore(destinationGrid, unit),
                IsAiDefensivePosition(destinationGrid, unit.TeamName),
                supplyGrids.Count == 0
                    ? int.MaxValue
                    : supplyGrids.Min(supplyGrid => GetManhattanDistance(destinationGrid.Grid, supplyGrid.Grid)),
                GetManhattanDistance(sourceGrid.Grid, destinationGrid.Grid)));
        var plan = BattleAiPlanner.GetBestSafetyMove(
            candidates,
            intelligence,
            enemyFoodPressure,
            AiBuildingCoverSurvivalScore,
            AiSupplyApproachSurvivalScore);
        return plan.HasValue
            ? new AiSurvivalAction(sourceGrid, unit, plan.Value.Destination, AiSurvivalActionKind.MoveToSafety, plan.Value.Score, plan.Value.Reason)
            : null;
    }

    private BattleGridKey? GetAiRetreatExitAdvanceGrid(BattleGridKey sourceGrid, BattleOccupantInfo unit)
    {
        var exitGrids = GetRetreatExitGrids(unit)
            .Where(IsWithinMap)
            .Select(GetDefaultGridKey)
            .ToList();
        if (exitGrids.Count == 0)
        {
            return null;
        }

        if (FieldAtlas.IsWest(SceneFilePath))
        {
            // A corner may be behind a river or ridge. Allow an initial detour.
            if (exitGrids.Contains(sourceGrid)) return null;
            // CanEnterCell reads the active mover. AI evaluation may be inspecting a
            // different unit than the currently selected marker.
            var previous = (_selectedUnit, _selectedUnitGrid);
            try
            {
                (_selectedUnit, _selectedUnitGrid) = (unit, sourceGrid);
                BattleGridKey? best = null;
                var score = (int.MaxValue, int.MaxValue, int.MaxValue);
                foreach (var exit in exitGrids)
                {
                    if (!TryGetAiPathEndpointToward(sourceGrid, unit, exit, out var step, out int cost, out int length))
                        continue;
                    var candidate = (cost, length, GetAiThreatScore(step, unit));
                    if (candidate.CompareTo(score) >= 0) continue;
                    best = step;
                    score = candidate;
                }
                return best;
            }
            finally { (_selectedUnit, _selectedUnitGrid) = previous; }
        }

        var currentDistance = exitGrids.Min(exitGrid => GetManhattanDistance(sourceGrid.Grid, exitGrid.Grid));
        var candidates = CalculateReachableGrids(sourceGrid, GetAvailableMoveEnergy(unit), GetAvailableMoveRange(unit))
            .Select(grid => new
            {
                Grid = grid,
                Distance = exitGrids.Min(exitGrid => GetManhattanDistance(grid.Grid, exitGrid.Grid)),
                Threat = GetAiThreatScore(grid, unit)
            })
            .Where(candidate => candidate.Distance < currentDistance)
            .OrderBy(candidate => candidate.Distance)
            .ThenBy(candidate => candidate.Threat)
            .ThenBy(candidate => candidate.Grid.Y)
            .ThenBy(candidate => candidate.Grid.X)
            .ToList();
        return candidates.Count == 0 ? null : candidates[0].Grid;
    }

    private bool ExecuteAiSurvivalAction(AiSurvivalAction action)
    {
        var intelligence = GetOfficerTacticalIntelligence(action.Unit.OfficerName);
        var combat = GetOfficerBattleAttribute(action.Unit.OfficerName);
        _selectedUnit = action.Unit;
        _selectedUnitGrid = action.SourceGrid;
        FocusCameraOnBattleGrid(action.SourceGrid);
        AppendBattleLog(action.Unit, "AI", BattleFormat(
            "log.ai.survival_decision",
            "Survival decision: {0}; {1} (score {2}, intelligence {3}, combat {4}).",
            FormatAiSurvivalActionKind(action.Kind),
            FormatAiSurvivalReason(action.Reason),
            action.Score,
            intelligence,
            combat));
        switch (action.Kind)
        {
            case AiSurvivalActionKind.MoveToSafety when action.DestinationGrid.HasValue:
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Move, action.SourceGrid, action.DestinationGrid.Value),
                    action.Unit);
            case AiSurvivalActionKind.Guard:
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Guard, action.SourceGrid, action.SourceGrid),
                    action.Unit);
            case AiSurvivalActionKind.Stay:
                MarkUnitActed(action.Unit);
                return true;
            case AiSurvivalActionKind.Retreat:
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Retreat, action.SourceGrid, action.SourceGrid),
                    action.Unit);
            case AiSurvivalActionKind.AdvanceToRetreatExit when action.DestinationGrid.HasValue:
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Move, action.SourceGrid, action.DestinationGrid.Value),
                    action.Unit);
            default:
                return false;
        }
    }

    private string FormatAiSurvivalActionKind(AiSurvivalActionKind kind)
    {
        return kind switch
        {
            AiSurvivalActionKind.MoveToSafety => BattleText("log.ai.survival_move_safety", "Move to safety"),
            AiSurvivalActionKind.Guard => BattleText("log.ai.survival_guard", "Guard"),
            AiSurvivalActionKind.Stay => BattleText("log.ai.survival_stay", "Hold position"),
            AiSurvivalActionKind.Retreat => BattleText("log.ai.survival_retreat", "Retreat"),
            AiSurvivalActionKind.AdvanceToRetreatExit => BattleText("log.ai.survival_advance_exit", "Advance to retreat exit"),
            _ => kind.ToString()
        };
    }

    private string FormatAiSurvivalReason(string reason)
    {
        return reason switch
        {
            "critical strength and projected enemy threat; reached exit" => BattleText("log.ai.survival_reason_critical_exit", "critical strength and projected enemy threat; reached exit"),
            "critical strength and projected enemy threat; advancing to exit" => BattleText("log.ai.survival_reason_critical_advance", "critical strength and projected enemy threat; advancing to exit"),
            "guard favorable Building/Fortress position" => BattleText("log.ai.survival_reason_guard_cover", "guard favorable Building/Fortress position"),
            "remain in favorable defensive position" => BattleText("log.ai.survival_reason_hold_cover", "remain in favorable defensive position"),
            "move to Building/Fortress cover" => BattleText("log.ai.survival_reason_move_cover", "move to Building/Fortress cover"),
            "move next to supply cart" => BattleText("log.ai.survival_reason_move_supply", "move next to supply cart"),
            "move to Building/Fortress cover and supply cart" => BattleText("log.ai.survival_reason_move_cover_supply", "move to Building/Fortress cover and supply cart"),
            _ => reason
        };
    }
}
