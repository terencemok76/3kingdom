using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattleAiSettings;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;
using WallOrder = ThreeKingdom.Battle.BattleAiSiegePlanner.WallOrder;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private bool IsAiPostGateBreachSiegeEngine(BattleOccupantInfo unit)
    {
        return IsAttackerPiece(unit) &&
               unit.Category == CategorySiegeEngine &&
               unit.TroopType is TroopRam or TroopLadder &&
               HasBreachedCityGate();
    }

    private bool HasBreachedCityGate()
    {
        if (_mapData == null)
        {
            return false;
        }

        for (var y = 0; y < BattleMapData.Height; y++)
        {
            for (var x = 0; x < BattleMapData.Width; x++)
            {
                var cell = _mapData.GetCell(x, y);
                if (cell.Structure == BattleStructureType.Gate && (cell.IsGateOpen || cell.IsBroken))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryExecuteAiLadderDeployment(BattleGridKey sourceGrid, BattleOccupantInfo ladder)
    {
        if (_mapData == null ||
            ladder.TroopType != TroopLadder ||
            !IsAttackerPiece(ladder) ||
            _mapData.ScenarioDefinition.ScenarioType == BattleScenarioType.FieldBattle ||
            HasBreachedCityGate())
        {
            return false;
        }

        _selectedUnit = ladder;
        _selectedUnitGrid = sourceGrid;
        FocusCameraOnBattleGrid(sourceGrid);

        var deployed = IsAiLadderDeploymentGrid(sourceGrid);
        if (deployed)
        {
            var entries = GetCarLadderWallTopEndpoints(sourceGrid.Grid).Select(ToWallWalkGridKey).ToList();
            var openings = entries.Count(g => !HasBlockingOccupant(g));
            var friendly = entries.Any(g => _occupantsByGrid.TryGetValue(g, out var units) &&
                units.Any(u => IsBattlePiece(u) && u.TeamName == ladder.TeamName));
            if (!BattleAiSiegePlanner.ShouldRelocateLadder(openings, friendly))
            {
                AppendBattleLog(ladder, "AI", BattleFormat("log.ai.ladder_hold",
                    "Hold ladder at {0} for {1} wall entries.", sourceGrid, entries.Count));
                MarkUnitActed(ladder);
                return true;
            }
        }

        var commandIntelligence = GetAiCommandIntelligence(sourceGrid, ladder);
        var plans = new List<(BattleGridKey Goal, BattleGridKey Destination, int Score, int PathEnergy, int PathSteps, int OpenWallTopCount, int NearbyClimberCount)>();
        foreach (var goal in GetAiLadderDeploymentGrids())
        {
            if (!TryGetAiPathEndpointToward(sourceGrid, ladder, goal, out var destination, out var pathEnergy, out var pathSteps))
            {
                continue;
            }

            var wallTopEndpoints = GetCarLadderWallTopEndpoints(goal.Grid)
                .Select(ToWallWalkGridKey)
                .ToList();
            var openWallTopCount = wallTopEndpoints.Count(grid => !HasBlockingOccupant(grid));
            if (openWallTopCount == 0) continue;
            var groundEndpoints = GetCarLadderGroundEndpoints(goal.Grid)
                .Select(ToGroundGridKey)
                .ToList();
            var nearbyClimberCount = GetAllBattlePieces()
                .Count(entry =>
                    entry.Occupant.TeamName == ladder.TeamName &&
                    entry.Grid.Level != 2 &&
                    CanUseCarLadderBridge(entry.Occupant) &&
                    groundEndpoints.Any(endpoint => GetManhattanDistance(entry.Grid.Grid, endpoint.Grid) <= 6));
            var enemyWallDefenderCount = wallTopEndpoints.Count(grid =>
                _occupantsByGrid.TryGetValue(grid, out var occupants) &&
                occupants.Any(occupant => IsAttackerPiece(occupant) != IsAttackerPiece(ladder)));
            var score = openWallTopCount * 5000 +
                        nearbyClimberCount * 1000 -
                        enemyWallDefenderCount * 350 -
                        pathEnergy * 300 -
                        pathSteps * 40 -
                        GetAiThreatScore(goal, ladder) * (50 + commandIntelligence) / 200 +
                        commandIntelligence * 8;
            plans.Add((goal, destination, score, pathEnergy, pathSteps, openWallTopCount, nearbyClimberCount));
        }

        var plan = plans
            .OrderByDescending(candidate => candidate.Score)
            .ThenByDescending(candidate => candidate.OpenWallTopCount)
            .ThenByDescending(candidate => candidate.NearbyClimberCount)
            .ThenBy(candidate => candidate.PathEnergy)
            .ThenBy(candidate => candidate.PathSteps)
            .ThenBy(candidate => candidate.Goal.Y)
            .ThenBy(candidate => candidate.Goal.X)
            .FirstOrDefault();
        if (plan == default)
        {
            if (!deployed) return false;
            AppendBattleLog(ladder, "AI", BattleFormat("log.ai.ladder_blocked",
                "All entries blocked. Hold ladder at {0}.", sourceGrid));
            MarkUnitActed(ladder);
            return true;
        }

        if (deployed)
            AppendBattleLog(ladder, "AI", BattleFormat("log.ai.ladder_relocate",
                "Wall defended at {0}. Relocate ladder toward {1}.", sourceGrid, plan.Goal));

        var moveEnergyCost = 0;
        var moveRangeCost = 0;
        if (plan.Destination != sourceGrid &&
            TryBuildMovePath(sourceGrid, plan.Destination, ladder.Energy, GetAvailableMoveRange(ladder), out var movePath))
        {
            moveEnergyCost = GetMovePathEnergyCost(movePath);
            moveRangeCost = GetMovePathRangeCost(movePath);
        }

        AppendBattleLog(ladder, "AI", BattleFormat(
            "log.ai.ladder_deploy",
            "Decision: deploy ladder toward {0}; move {1} -> {2}. Open wall-top entries {3}, nearby climbers {4}, A* energy {5}, steps {6}, this move energy {7}, range {8}, score {9}.",
            plan.Goal, sourceGrid, plan.Destination, plan.OpenWallTopCount, plan.NearbyClimberCount,
            plan.PathEnergy, plan.PathSteps, moveEnergyCost, moveRangeCost, plan.Score));
        return TryExecuteBattleActionIntent(
            new BattleActionIntent(BattleActionKind.Move, sourceGrid, plan.Destination),
            ladder);
    }

    private IEnumerable<BattleGridKey> GetAiLadderDeploymentGrids()
    {
        if (_mapData == null)
        {
            yield break;
        }

        for (var y = 0; y < BattleMapData.Height; y++)
        {
            for (var x = 0; x < BattleMapData.Width; x++)
            {
                var grid = new Vector2I(x, y);
                var deploymentGrid = ToGroundGridKey(grid);
                if (IsGateGrid(grid) || !IsAiLadderDeploymentGrid(deploymentGrid))
                {
                    continue;
                }

                yield return deploymentGrid;
            }
        }
    }

    private bool IsAiLadderDeploymentGrid(BattleGridKey grid)
    {
        if (_mapData == null ||
            grid.Level != 0 ||
            !IsWithinMap(grid.Grid) ||
            IsGateGrid(grid.Grid))
        {
            return false;
        }

        return GetCarLadderGroundEndpoints(grid.Grid).Any() &&
               GetCarLadderWallTopEndpoints(grid.Grid).Any();
    }

    private bool TryExecuteAiLadderAssault(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        if (_mapData == null || _mapData.ScenarioDefinition.ScenarioType == BattleScenarioType.FieldBattle ||
            !candidates.Any(c => CanUseCarLadderBridge(c.Occupant)))
            return false;

        // Once the gate falls, ordinary pursuit can use either stair in both
        // directions. Forcing a descent here would undo a pursuit up the wall.
        if (HasBreachedCityGate()) return false;
        var ladders = GetAllBattlePieces()
            .Where(e => IsAttackerPiece(e.Occupant) && e.Occupant.TroopType == TroopLadder &&
                        e.Occupant.Marker != null && IsAiLadderDeploymentGrid(e.Grid))
            .Select(e => e.Grid).ToList();
        var entries = ladders.SelectMany(l => GetCarLadderWallTopEndpoints(l.Grid)
            .Select(g => (Ladder: l, Landing: ToWallWalkGridKey(g)))).ToList();
        var gates = GetAiGateGrids().ToList();
        var previousUnit = _selectedUnit;
        var previousGrid = _selectedUnitGrid;
        var acted = false;
        try
        {
            // Keep advancing after the ladder moves or is destroyed.
            foreach (var (source, unit) in candidates.Where(c => c.Grid.Level == 2 && CanUseCarLadderBridge(c.Occupant)))
            {
                _selectedUnit = unit;
                _selectedUnitGrid = source;
                acted = TryAdvanceOnWall(source, unit, gates, entries.Any(e => e.Landing == source));
                if (acted) return true;
            }

            var plans = new List<(BattleGridKey Source, BattleOccupantInfo Unit, BattleGridKey Ladder,
                BattleGridKey Landing, BattleGridKey Next, int Score)>();
            foreach (var (ladder, landing) in entries)
            {
                if (HasBlockingOccupant(landing)) continue;
                var approaches = GetCarLadderGroundEndpoints(ladder.Grid).Select(ToGroundGridKey).ToList();
                // A team already staged at the foot of this ladder gets first use next turn.
                if (approaches.Any(g => _occupantsByGrid.TryGetValue(g, out var units) &&
                    units.Any(u => CanUseCarLadderBridge(u) && HasUnitActed(u)))) continue;

                foreach (var (source, unit) in candidates)
                {
                    if (source.Level != 0 || !CanUseCarLadderBridge(unit) || IsInsideCityGroundGrid(source.Grid) ||
                        !approaches.Any(g => GetManhattanDistance(g.Grid, source.Grid) <= 6)) continue;
                    _selectedUnit = unit;
                    _selectedUnitGrid = source;
                    if (!TryGetAiPathEndpointToward(source, unit, landing, out var next, out _, out var steps, ladder))
                        continue;
                    plans.Add((source, unit, ladder, landing, next,
                        BattleAiSiegePlanner.ClimberScore(unit.TroopType, steps, next == landing)));
                }
            }

            foreach (var plan in plans.OrderByDescending(p => p.Score))
            {
                FocusCameraOnBattleGrid(plan.Source);
                acted = TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move,
                    plan.Source, plan.Next), plan.Unit);
                if (!acted) continue;
                AppendBattleLog(plan.Unit, "AI", BattleFormat("log.ai.ladder_assign",
                    "Assign {0} to ladder {1}, landing {2}. Move to {3}.",
                    FormatLogUnit(plan.Unit), plan.Ladder, plan.Landing, plan.Next));
                return true;
            }
            return false;
        }
        finally
        {
            if (!acted)
            {
                _selectedUnit = previousUnit;
                _selectedUnitGrid = previousGrid;
            }
        }
    }

    private bool TryFlankViaSideStairs(BattleGridKey source, BattleOccupantInfo unit,
        IReadOnlyList<BattleGridKey> gates, bool gateBlocked)
    {
        var gateDistance = gates.Select(g => GetManhattanDistance(source.Grid, g.Grid))
            .DefaultIfEmpty(int.MaxValue).Min();
        foreach (var foot in SideStairFeet().OrderBy(g => GetManhattanDistance(source.Grid, g.Grid)))
        {
            var top = ToWallWalkGridKey(foot.Grid);
            var goal = HasBlockingOccupant(foot) ? SideStairEntrance(foot) : foot;
            if (!BattleAiSiegePlanner.PreferFlank(GetManhattanDistance(source.Grid, top.Grid), gateDistance, gateBlocked) ||
                !IsAiSafeMovementDestination(foot) || !IsAiSafeMovementDestination(goal) ||
                !TryGetAiPathEndpointToward(source, unit, goal, out var next, out _, out var steps) ||
                steps > GetManhattanDistance(source.Grid, goal.Grid) + 1 || (next.Level != 2 && next != goal)) continue;
            FocusCameraOnBattleGrid(source);
            if (!TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, source, next), unit)) continue;
            AppendBattleLog(unit, "AI", BattleFormat("log.ai.wall_flank",
                "{0} advances to {1} to enter the city via side stairs at {2}.", FormatLogUnit(unit), next, foot));
            return true;
        }
        return false;
    }

    private bool TryAdvanceOnWall(BattleGridKey source, BattleOccupantInfo unit,
        IReadOnlyList<BattleGridKey> gates, bool onLanding)
    {
        if (unit.Energy >= NormalAttackEnergyCost && CanUseAttackCommand(unit))
        {
            var targets = CalculateAttackableGrids(source, unit)
                .Where(t => t.Level == 2 && TryGetAiOrdinaryAttackTarget(t, unit.TeamName, out _))
                .OrderByDescending(t => _occupantsByGrid[t].Any(u => u.TroopType is TroopArcher or TroopCrossbow));
            foreach (var target in targets)
            {
                if (!TryGetAiOrdinaryAttackTarget(target, unit.TeamName, out var enemy)) continue;
                var score = GetAiOffensiveActionScore(target, unit.TeamName, enemy, GetAttackDamageAgainst(unit, enemy), 0);
                if (!TryExecuteAiAttack(source, unit, target, score, GetAiDecisionNoise(source, target, 1))) continue;
                AppendBattleLog(unit, "AI", BattleFormat("log.ai.wall_assault",
                    "{0} attacks wall defenders at {1}.", FormatLogUnit(unit), target));
                return true;
            }
        }

        if (TryFlankViaSideStairs(source, unit, gates, false)) return true;
        foreach (var gate in gates.OrderBy(g => GetManhattanDistance(source.Grid, g.Grid)))
        {
            if (HasBlockingOccupant(gate) ||
                !TryGetAiPathEndpointToward(source, unit, gate, out var next, out _, out _) ||
                (next.Level != 2 && next != gate)) continue;
            FocusCameraOnBattleGrid(source);
            if (!TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, source, next), unit))
                continue;
            AppendBattleLog(unit, "AI", BattleFormat("log.ai.wall_gate",
                "{0} advances to {1} to seize gate {2}.", FormatLogUnit(unit), next, gate));
            return true;
        }

        if (TryFlankViaSideStairs(source, unit, gates, true)) return true;
        if (!onLanding) return false;
        foreach (var next in GetOrthogonalNeighbors(source.Grid).Where(IsWallTopGrid).Select(ToWallWalkGridKey))
        {
            if (HasBlockingOccupant(next) ||
                !TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, source, next), unit))
                continue;
            AppendBattleLog(unit, "AI", BattleFormat("log.ai.wall_clear",
                "{0} moves to {1} to clear the ladder landing.", FormatLogUnit(unit), next));
            return true;
        }
        return false;
    }

    private bool TryExecuteAiGateControl(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        if (_mapData == null || _mapData.ScenarioDefinition.ScenarioType == BattleScenarioType.FieldBattle)
        {
            return false;
        }

        var gateGrids = GetAiGateGrids().ToList();
        if (gateGrids.Count == 0)
        {
            return false;
        }

        var actingAttackers = candidates.Where(candidate => IsAttackerPiece(candidate.Occupant)).ToList();
        if (actingAttackers.Count > 0)
        {
            foreach (var attacker in actingAttackers)
            {
                var attackerGateCell = _mapData.GetCell(attacker.Grid.X, attacker.Grid.Y);
                if (!CanToggleGateAtGrid(attacker.Grid, attacker.Occupant) || attackerGateCell.IsGateOpen)
                {
                    continue;
                }

                FocusCameraOnBattleGrid(attacker.Grid);
                AppendBattleLog(attacker.Occupant, "AI", BattleFormat("log.ai.gate_capture", "Gate capture: open controlled gate at {0} for the ground assault.", attacker.Grid));
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.ToggleGate, attacker.Grid, attacker.Grid),
                    attacker.Occupant);
            }

            return false;
        }

        if (TryExecuteAiDefenderSortiePlan(candidates))
        {
            return true;
        }

        var defenderCandidates = candidates
            .Where(candidate => IsDefenderPiece(candidate.Occupant) && candidate.Occupant.Category == CategoryUnit)
            .ToList();
        if (defenderCandidates.Count == 0)
        {
            return false;
        }

        // A breach does not invalidate a useful firing position.
        foreach (var (post, archer) in defenderCandidates.Where(d => d.Grid.Level == 2 &&
                     d.Occupant.TroopType is TroopArcher or TroopCrossbow &&
                     d.Occupant.WeaponAmmo > 0 && !IsAiVulnerable(d.Occupant)))
        {
            if (!HasAiDirectAttackOpportunity(post, archer) || !TryExecuteAiAttack(post, archer)) continue;
            AppendBattleLog(archer, "AI", BattleFormat("log.ai.wall_fire",
                "{0} maintains covering fire from {1}.", FormatLogUnit(archer), post));
            return true;
        }

        if (TryHoldInnerDefense(defenderCandidates, gateGrids)) return true;

        var capturedGate = gateGrids.FirstOrDefault(gateGrid => HasAttackerGateController(gateGrid));
        if (capturedGate != default)
        {
            foreach (var defender in defenderCandidates)
            {
                _selectedUnit = defender.Occupant;
                _selectedUnitGrid = defender.Grid;
                if (CalculateAttackableGrids(defender.Grid, defender.Occupant).Contains(capturedGate))
                {
                    var score = 20000 + GetAttackDamageAgainst(defender.Occupant, GetAiAttackTargetForAttack(_occupantsByGrid[capturedGate], defender.Occupant.TeamName, capturedGate)!);
                    return TryExecuteAiAttack(defender.Grid, defender.Occupant, capturedGate, score, GetAiDecisionNoise(defender.Grid, capturedGate, participantCount: 1));
                }
            }

            var recoveryMoves = new List<(BattleGridKey Source, BattleOccupantInfo Unit, BattleGridKey Destination, int PathEnergy, int PathSteps)>();
            foreach (var defender in defenderCandidates)
            {
                _selectedUnit = defender.Occupant;
                _selectedUnitGrid = defender.Grid;
                if (TryGetAiPathEndpointTowardEnemy(defender.Grid, defender.Occupant, capturedGate, out var destination, out var pathEnergy, out var pathSteps) &&
                    BattleAiSiegePlanner.TimelyGateRoute(pathSteps, GetManhattanDistance(defender.Grid.Grid, capturedGate.Grid),
                        GetTeamMoveRangeCap(defender.Occupant)))
                {
                    recoveryMoves.Add((defender.Grid, defender.Occupant, destination, pathEnergy, pathSteps));
                }
            }

            var recoveryMove = recoveryMoves
                .OrderBy(move => move.PathEnergy)
                .ThenBy(move => move.PathSteps)
                .ThenByDescending(move => move.Unit.TroopCount)
                .FirstOrDefault();
            if (recoveryMove != default)
            {
                FocusCameraOnBattleGrid(recoveryMove.Source);
                AppendBattleLog(recoveryMove.Unit, "AI", BattleFormat("log.ai.gate_recover_move", "Gate defense: {0} moves {1} -> {2} to recover attacker-controlled gate {3}; A* energy {4}, steps {5}.", FormatLogUnit(recoveryMove.Unit), recoveryMove.Source, recoveryMove.Destination, capturedGate, recoveryMove.PathEnergy, recoveryMove.PathSteps));
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Move, recoveryMove.Source, recoveryMove.Destination),
                    recoveryMove.Unit);
            }
        }

        if (TryExecuteWallDefense(defenderCandidates, gateGrids))
        {
            return true;
        }

        foreach (var defender in defenderCandidates.Where(candidate => candidate.Grid.Level == 2 &&
                     !BattleAiSiegePlanner.IsWallMelee(candidate.Occupant.TroopType)))
        {
            var wallTopThreat = gateGrids
                .Where(gateGrid => GetManhattanDistance(defender.Grid.Grid, gateGrid.Grid) <= 1)
                .Select(GetAiGateDefensePriority)
                .DefaultIfEmpty(0)
                .Max();
            if (wallTopThreat > 0 &&
                !HasAiDirectAttackOpportunity(defender.Grid, defender.Occupant) &&
                CanUseGuard(defender.Occupant))
            {
                FocusCameraOnBattleGrid(defender.Grid);
                AppendBattleLog(defender.Occupant, "AI", BattleFormat("log.ai.gate_wall_guard", "Gate defense: {0} holds wall top at {1} against gate threat {2}.", FormatLogUnit(defender.Occupant), defender.Grid, wallTopThreat));
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Guard, defender.Grid, defender.Grid),
                    defender.Occupant);
            }
        }

        foreach (var defender in defenderCandidates)
        {
            if (!CanToggleGateAtGrid(defender.Grid, defender.Occupant))
            {
                continue;
            }

            var gateCell = _mapData.GetCell(defender.Grid.X, defender.Grid.Y);
            if (!gateCell.IsGateOpen &&
                defender.Occupant.Marker != null &&
                TryGetAiDefenderSortieTarget(defender.Grid, out var sortieTarget, out var sortieExit))
            {
                var sortiePlan = new AiGateSortiePlan(
                    defender.Grid,
                    sortieTarget,
                    sortieExit,
                    defender.Occupant.Marker,
                    defender.Occupant.TroopCount,
                    _turnNumber + 1,
                    AiGateSortiePhase.Exit);
                FocusCameraOnBattleGrid(defender.Grid);
                if (!TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.ToggleGate, defender.Grid, defender.Grid),
                    defender.Occupant))
                {
                    return false;
                }

                // Do not leave a pending sortie plan behind when opening the
                // gate was rejected by the shared action rules.
                _aiGateSortiePlan = sortiePlan;
                AppendBattleLog(defender.Occupant, "AI", BattleFormat("log.ai.gate_sortie_open", "Gate defense: {0} opens controlled gate at {1}; sortie exit {2}, target {3}, scheduled for defender turn {4}.", FormatLogUnit(defender.Occupant), defender.Grid, sortieExit, sortieTarget, _turnNumber + 1));
                return true;
            }

            if (gateCell.IsGateOpen)
            {
                if (IsAiDefenderSortiePlanHoldingGate(defender.Grid))
                {
                    continue;
                }

                FocusCameraOnBattleGrid(defender.Grid);
                AppendBattleLog(defender.Occupant, "AI", BattleFormat("log.ai.gate_close", "Gate defense: {0} closes controlled gate at {1} before attackers can exploit the passage.", FormatLogUnit(defender.Occupant), defender.Grid));
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.ToggleGate, defender.Grid, defender.Grid),
                    defender.Occupant);
            }

            if (GetAiGateDefensePriority(defender.Grid) > 0 && CanUseGuard(defender.Occupant))
            {
                FocusCameraOnBattleGrid(defender.Grid);
                AppendBattleLog(defender.Occupant, "AI", BattleFormat("log.ai.gate_guard", "Gate defense: {0} guards threatened closed gate at {1}.", FormatLogUnit(defender.Occupant), defender.Grid));
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Guard, defender.Grid, defender.Grid),
                    defender.Occupant);
            }
        }

        var threatenedGates = gateGrids.Where(gateGrid => GetAiGateDefensePriority(gateGrid) > 0).ToList();
        var protectionMoves = new List<(BattleGridKey Source, BattleOccupantInfo Unit, BattleGridKey Destination, BattleGridKey Gate, int Threat, int PathEnergy, int PathSteps)>();
        foreach (var defender in defenderCandidates)
        {
            _selectedUnit = defender.Occupant;
            _selectedUnitGrid = defender.Grid;
            var currentPriority = gateGrids.Contains(defender.Grid) ? GetAiGateDefensePriority(defender.Grid) : 0;
            foreach (var gateGrid in threatenedGates)
            {
                if (GetAiGateDefensePriority(gateGrid) <= currentPriority ||
                    !TryGetAiPathEndpointToward(defender.Grid, defender.Occupant, gateGrid, out var destination, out var pathEnergy, out var pathSteps) ||
                    !BattleAiSiegePlanner.TimelyGateRoute(pathSteps, GetManhattanDistance(defender.Grid.Grid, gateGrid.Grid),
                        GetTeamMoveRangeCap(defender.Occupant)))
                {
                    continue;
                }

                protectionMoves.Add((defender.Grid, defender.Occupant, destination, gateGrid, GetAiGateDefensePriority(gateGrid), pathEnergy, pathSteps));
            }
        }

        var protectionMove = protectionMoves
            .OrderByDescending(move => move.Threat)
            .ThenBy(move => move.PathEnergy)
            .ThenBy(move => move.PathSteps)
            .ThenByDescending(move => move.Unit.TroopCount)
            .FirstOrDefault();
        if (protectionMove == default)
        {
            return false;
        }

        FocusCameraOnBattleGrid(protectionMove.Source);
        AppendBattleLog(protectionMove.Unit, "AI", BattleFormat("log.ai.gate_protect_move", "Gate defense: {0} moves {1} -> {2} to protect threatened gate {3}; threat {4}, A* energy {5}, steps {6}.", FormatLogUnit(protectionMove.Unit), protectionMove.Source, protectionMove.Destination, protectionMove.Gate, protectionMove.Threat, protectionMove.PathEnergy, protectionMove.PathSteps));
        return TryExecuteBattleActionIntent(
            new BattleActionIntent(BattleActionKind.Move, protectionMove.Source, protectionMove.Destination),
            protectionMove.Unit);
    }

    private bool TryHoldInnerDefense(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates,
        IReadOnlyList<BattleGridKey> gates)
    {
        var team = candidates[0].Occupant.TeamName;
        var pieces = GetAllBattlePieces().ToList();
        var enemies = pieces.Where(e => e.Grid.Level == 0 && IsAttackerPiece(e.Occupant) &&
            !IsHiddenFromSide(e.Occupant, team)).ToList();
        int GateDistance(BattleGridKey grid) => gates.Min(g => GetManhattanDistance(grid.Grid, g.Grid));
        var breached = HasBreachedCityGate();
        if (!enemies.Any(e => (breached || e.Occupant.TroopType == TroopRam) && GateDistance(e.Grid) <= 4))
            return false;

        // Pick one reserve from the entire side, including those already acted.
        // Otherwise each successive AI action would pull another unit off the wall.
        var reserve = pieces.Where(e => e.Occupant.TeamName == team && e.Grid.Level == 0 &&
                BattleBridgeSystem.CanEmergencyRepair(e.Occupant) && !IsMessed(e.Occupant) &&
                !IsAiVulnerable(e.Occupant) && !IsOutsideCityWall(e.Grid.Grid) &&
                string.IsNullOrEmpty(GetCampaignTeam(e.Occupant)?.CooperationObjective))
            .OrderBy(e => GateDistance(e.Grid)).ThenByDescending(e => e.Occupant.TroopCount).FirstOrDefault();
        if (reserve.Occupant == null || !candidates.Any(c => c.Grid == reserve.Grid && c.Occupant == reserve.Occupant))
            return false;
        var (source, unit) = reserve;
        if (!IsAiSafeMovementDestination(source)) return false;
        var saved = (_selectedUnit, _selectedUnitGrid);
        _selectedUnit = unit;
        _selectedUnitGrid = source;
        var acted = false;
        try
        {
            if (HasAiDirectAttackOpportunity(source, unit))
                return acted = TryExecuteAiAttack(source, unit);

            var allies = pieces.Where(e => e.Grid.Level == 0 && e.Occupant.TeamName == team &&
                e.Occupant.TroopType is TroopArcher or TroopCrossbow or TroopSupplyCart &&
                IsInsideCityGroundGrid(e.Grid.Grid)).ToList();
            var threats = enemies.Where(e => e.Occupant.Category == CategoryUnit).ToList();
            var positions = CalculateReachableGrids(source, GetAvailableMoveEnergy(unit), GetAvailableMoveRange(unit))
                .Prepend(source).Where(g => g.Level == 0 && IsAiSafeMovementDestination(g) &&
                    (IsInsideCityGroundGrid(g.Grid) || (!breached && gates.Contains(g))))
                .ToList();
            // When the enemy has already reached a protected unit, intercept
            // from a legal attack square instead of waiting behind the gate.
            foreach (var target in threats.Where(t => GateDistance(t.Grid) <= 4 &&
                         allies.Any(a => GetManhattanDistance(a.Grid.Grid, t.Grid.Grid) <= 2)))
            {
                if (unit.Energy <= NormalAttackEnergyCost || !CanUseAttackCommand(unit) ||
                    !TryGetAiOrdinaryAttackTarget(target.Grid, team, out var enemy)) continue;
                foreach (var g in positions.Where(p => p != source && GateDistance(p) <= 4 &&
                             CalculateAttackableGrids(p, unit).Contains(target.Grid)))
                {
                    if (!TryBuildMovePath(source, g, unit.Energy - NormalAttackEnergyCost, GetAvailableMoveRange(unit), out _))
                        continue;
                    var score = GetAiOffensiveActionScore(target.Grid, team, enemy, GetAttackDamageAgainst(unit, enemy), 0);
                    acted = TryExecuteAiMoveAndAttack(source, unit, g, target.Grid, score, 0);
                    if (!acted) continue;
                    AppendBattleLog(unit, "AI", BattleFormat("log.ai.inner_intercept",
                        "{0} intercepts a threat to the rear at {1}.", FormatLogUnit(unit), target.Grid));
                    return true;
                }
            }
            var screens = from ally in allies
                          from enemy in threats
                          let distance = GetManhattanDistance(ally.Grid.Grid, enemy.Grid.Grid)
                          from g in positions
                          where BattleAiSiegePlanner.CanScreen(GateDistance(g), GetManhattanDistance(g.Grid, ally.Grid.Grid),
                                    distance, IsInsideCityGroundGrid(g.Grid)) &&
                                GetManhattanDistance(g.Grid, enemy.Grid.Grid) < distance
                          orderby distance, g == source descending, GetManhattanDistance(source.Grid, g.Grid)
                          select (Position: g, Ally: ally.Occupant);
            var screen = screens.FirstOrDefault();
            var position = screen.Ally != null ? screen.Position : positions
                .Where(g => GateDistance(g) <= (breached ? 3 : 1))
                .OrderBy(g => breached ? Math.Abs(GateDistance(g) - 2) : GateDistance(g))
                .ThenBy(g => GetManhattanDistance(source.Grid, g.Grid))
                .FirstOrDefault();
            if (position == default) return false;
            if (position == source)
            {
                if (!CanUseGuard(unit)) return false;
                acted = TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Guard, source, source), unit);
            }
            else
            {
                acted = TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, source, position), unit);
            }
            if (acted)
                AppendBattleLog(unit, "AI", screen.Ally != null
                    ? BattleFormat("log.ai.inner_screen", "{0} screens {1} at {2}.",
                        FormatLogUnit(unit), FormatLogUnit(screen.Ally), position)
                    : BattleFormat("log.ai.inner_line", "{0} holds the inner line at {1}.", FormatLogUnit(unit), position));
            return acted;
        }
        finally
        {
            if (!acted) (_selectedUnit, _selectedUnitGrid) = saved;
        }
    }

    private bool _restrictAiMeleeAscent;
    private readonly Dictionary<BattlePieceMarker, (BattleGridKey Landing, int Turn)> _lastDefenderStair = new();

    // Short-lived AI route preference. No change to player movement or the map.
    private bool AvoidRecentStair(BattleOccupantInfo unit, BattleGridKey from, BattleGridKey to)
    {
        if (!_restrictAiMeleeAscent || from.Level == to.Level || unit.Marker == null ||
            !_lastDefenderStair.TryGetValue(unit.Marker, out var recent) ||
            recent.Landing != from || SideStairPeer(from) != to) return false;
        var supplied = _wallRelief.TryGetValue(unit.Marker, out var request) &&
            BattleAiSupplyPlanner.ReadyToReturn(unit.WeaponAmmo.GetValueOrDefault(), request.Ammo,
                unit.WoundedTroops, request.Wounded);
        return BattleAiSiegePlanner.AvoidStairReversal(_turnNumber - recent.Turn, IsAiVulnerable(unit),
            supplied, !IsAiSafeMovementDestination(from));
    }

    private bool TryExecuteWallDefense(
        IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> defenders,
        IReadOnlyList<BattleGridKey> gates)
    {
        var team = defenders[0].Occupant.TeamName;
        var enemies = GetAllBattlePieces()
            .Where(e => IsAttackerPiece(e.Occupant) && !IsHiddenFromSide(e.Occupant, team))
            .Select(e => e.Grid).ToHashSet();
        if (enemies.Count == 0) return false;

        var wallEnemy = enemies.Any(g => g.Level == 2);
        var cityThreat = HasBreachedCityGate() ||
            enemies.Any(g => g.Level == 0 && IsInsideCityGroundGrid(g.Grid));
        var posts = new List<BattleGridKey>();
        for (var y = 0; y < BattleMapData.Height; y++)
        for (var x = 0; x < BattleMapData.Width; x++)
        {
            var grid = new Vector2I(x, y);
            if (IsWallTopGrid(grid)) posts.Add(ToWallWalkGridKey(grid));
        }

        var previousUnit = _selectedUnit;
        var previousGrid = _selectedUnitGrid;
        var restricted = _restrictAiMeleeAscent;
        var acted = false;
        try
        {
            // Let melee reinforcements claim scarce adjacent tiles before archers reposition.
            foreach (var (source, unit) in defenders.OrderByDescending(d =>
                         wallEnemy && BattleAiSiegePlanner.IsWallMelee(d.Occupant.TroopType)))
            {
                var order = BattleAiSiegePlanner.GetWallOrder(unit.TroopType, source.Level,
                    IsInsideCityGroundGrid(source.Grid) || gates.Contains(source), wallEnemy, cityThreat);
                if (order == WallOrder.None || !IsAiSafeMovementDestination(source)) continue;
                _selectedUnit = unit;
                _selectedUnitGrid = source;
                _restrictAiMeleeAscent = restricted && order != WallOrder.Support;
                if (HasAiDirectAttackOpportunity(source, unit))
                {
                    if (source.Level == 2)
                    {
                        acted = TryExecuteAiAttack(source, unit);
                        if (acted) return true;
                    }
                    continue;
                }

                var supplied = order == WallOrder.Ranged && GetAllBattlePieces().Any(e =>
                    e.Occupant.TeamName == team && e.Occupant.TroopType == TroopSupplyCart && e.Occupant.Stock.Arrows > 0 &&
                    !IsOutsideCityWall(e.Grid.Grid));
                var goals = order == WallOrder.Return
                    ? gates.SelectMany(g => GetOrthogonalNeighbors(g.Grid))
                        .Where(IsInsideCityGroundGrid).Select(ToGroundGridKey).Concat(SideStairFeet().Select(SideStairEntrance)).Distinct()
                    : posts.AsEnumerable();
                var ranked = goals.Where(g => IsAiSafeMovementDestination(g) &&
                        (g == source || !HasBlockingOccupant(g)))
                    .Select(g =>
                    {
                        var target = order == WallOrder.Return ? default : CalculateAttackableGrids(g, unit)
                            .Where(t => enemies.Contains(t) && (order != WallOrder.Support || t.Level == 2) &&
                                TryGetAiOrdinaryAttackTarget(t, team, out _))
                            .OrderByDescending(t => t.Level).FirstOrDefault();
                        var distance = order == WallOrder.Return ? 0 :
                            enemies.Min(e => GetManhattanDistance(g.Grid, e.Grid));
                        var score = BattleAiSiegePlanner.WallPositionScore(target != default,
                            g.Level == 2 && IsWallAccess(g), distance, GetManhattanDistance(source.Grid, g.Grid), supplied);
                        return (Goal: g, Target: target, Score: score);
                    })
                    .Where(p => order != WallOrder.Support || p.Target != default)
                    .OrderByDescending(p => p.Score);

                foreach (var plan in ranked)
                {
                    if (plan.Goal == source) break;
                    if (!TryGetAiPathEndpointToward(source, unit, plan.Goal, out var next, out var cost, out var steps) ||
                        (order == WallOrder.Support && !BattleAiSiegePlanner.TimelyGateRoute(steps,
                            GetManhattanDistance(source.Grid, plan.Goal.Grid), GetTeamMoveRangeCap(unit))) ||
                        (source.Level == 2 && next.Level == 0 && order != WallOrder.Return))
                        continue;
                    FocusCameraOnBattleGrid(source);
                    if (next == plan.Goal && plan.Target != default &&
                        unit.Energy >= cost + NormalAttackEnergyCost && CanUseAttackCommand(unit))
                    {
                        acted = TryExecuteAiMoveAndAttack(source, unit, next, plan.Target, plan.Score, 0);
                    }
                    else
                    {
                        acted = TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move,
                            source, next), unit);
                    }
                    if (!acted) continue;
                    var message = order switch
                    {
                        WallOrder.Support => BattleFormat("log.ai.wall_support", "Wall defense: {0} moves to {1} to engage {2} on the wall.", FormatLogUnit(unit), next, plan.Target),
                        WallOrder.Return => BattleFormat("log.ai.wall_return", "Wall clear: {0} descends via {1} to defend the city.", FormatLogUnit(unit), next),
                        WallOrder.Ranged when supplied && IsWallAccess(plan.Goal) =>
                            BattleFormat("log.ai.wall_cover_stair", "{0} moves to {1} to cover stair {2} and keep a supply route.",
                                FormatLogUnit(unit), next, plan.Goal),
                        _ => BattleFormat("log.ai.wall_ranged", "Wall defense: {0} moves to {1} toward firing position {2}.", FormatLogUnit(unit), next, plan.Goal)
                    };
                    AppendBattleLog(unit, "AI", message);
                    return true;
                }

                if (source.Level == 2 && order == WallOrder.Ranged && CanUseGuard(unit) &&
                    TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Guard, source, source), unit))
                {
                    acted = true;
                    AppendBattleLog(unit, "AI", BattleFormat("log.ai.wall_hold", "Wall defense: {0} holds firing position {1}.", FormatLogUnit(unit), source));
                    return true;
                }
            }
            return false;
        }
        finally
        {
            _restrictAiMeleeAscent = restricted;
            if (!acted)
            {
                _selectedUnit = previousUnit;
                _selectedUnitGrid = previousGrid;
            }
        }
    }

    private IEnumerable<BattleGridKey> GetAiGateGrids()
    {
        if (_mapData == null)
        {
            yield break;
        }

        for (var y = 0; y < BattleMapData.Height; y++)
        {
            for (var x = 0; x < BattleMapData.Width; x++)
            {
                var grid = new Vector2I(x, y);
                if (_mapData.GetCell(x, y).Structure == BattleStructureType.Gate)
                {
                    yield return ToGroundGridKey(grid);
                }
            }
        }
    }

    private bool TryExecuteAiDefenderSortiePlan(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        var plan = _aiGateSortiePlan;
        if (plan == null || _currentTurnSide != BattleTurnSide.TeamB)
        {
            return false;
        }

        if (_turnNumber > plan.ExecuteTurn + 4 || _mapData == null)
        {
            _aiGateSortiePlan = null;
            return false;
        }

        var gateCell = _mapData.GetCell(plan.GateGrid.X, plan.GateGrid.Y);
        if (!gateCell.IsGateOpen)
        {
            _aiGateSortiePlan = null;
            return false;
        }

        var sortieUnit = GetAllBattlePieces().FirstOrDefault(entry => entry.Occupant.Marker == plan.SortieMarker);
        if (sortieUnit == default || !IsDefenderPiece(sortieUnit.Occupant))
        {
            _aiGateSortiePlan = null;
            return false;
        }

        if (plan.Phase == AiGateSortiePhase.Exit)
        {
            if (_turnNumber < plan.ExecuteTurn || sortieUnit.Grid != plan.GateGrid ||
                !candidates.Any(candidate => candidate.Occupant.Marker == plan.SortieMarker))
            {
                return false;
            }

            _aiGateSortiePlan = plan with { Phase = AiGateSortiePhase.Engage };
            FocusCameraOnBattleGrid(sortieUnit.Grid);
            AppendBattleLog(sortieUnit.Occupant, "AI", BattleFormat("log.ai.sortie_exit", "Gate sortie: exit {0} -> {1}; target {2} remains isolated outside the city.", plan.GateGrid, plan.ExitGrid, plan.TargetGrid));
            return TryExecuteBattleActionIntent(
                new BattleActionIntent(BattleActionKind.Move, sortieUnit.Grid, plan.ExitGrid),
                sortieUnit.Occupant);
        }

        if (plan.Phase == AiGateSortiePhase.Return)
        {
            var innerCityGoal = GetOrthogonalNeighbors(plan.GateGrid.Grid)
                .Where(IsWithinMap)
                .Where(IsInsideCityGroundGrid)
                .Select(ToGroundGridKey)
                .FirstOrDefault();
            if (innerCityGoal == default ||
                !candidates.Any(candidate => candidate.Occupant.Marker == plan.SortieMarker) ||
                !TryGetAiPathEndpointToward(sortieUnit.Grid, sortieUnit.Occupant, innerCityGoal, out var returnDestination, out var returnEnergy, out var returnSteps))
            {
                return false;
            }

            _aiGateSortiePlan = plan with { Phase = AiGateSortiePhase.Close };
            FocusCameraOnBattleGrid(sortieUnit.Grid);
            AppendBattleLog(sortieUnit.Occupant, "AI", BattleFormat("log.ai.sortie_retreat", "Gate sortie: retreat {0} -> {1} through opened gate {2}; A* energy {3}, steps {4}.", sortieUnit.Grid, returnDestination, plan.GateGrid, returnEnergy, returnSteps));
            return TryExecuteBattleActionIntent(
                new BattleActionIntent(BattleActionKind.Move, sortieUnit.Grid, returnDestination),
                sortieUnit.Occupant);
        }

        if (plan.Phase == AiGateSortiePhase.Close)
        {
            var closer = candidates.FirstOrDefault(candidate =>
                candidate.Grid == plan.GateGrid &&
                IsDefenderPiece(candidate.Occupant) &&
                candidate.Occupant.Category == CategoryUnit &&
                CanToggleGateAtGrid(candidate.Grid, candidate.Occupant));
            if (closer != default)
            {
                _aiGateSortiePlan = null;
                FocusCameraOnBattleGrid(closer.Grid);
                AppendBattleLog(closer.Occupant, "AI", BattleFormat("log.ai.sortie_close", "Gate sortie: close gate {0} after the sortie unit returned to the inner city.", plan.GateGrid));
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.ToggleGate, closer.Grid, closer.Grid),
                    closer.Occupant);
            }

            var closerMove = candidates
                .Where(candidate => candidate.Occupant.Category == CategoryUnit && candidate.Occupant.Marker != plan.SortieMarker)
                .Select(candidate =>
                {
                    var canReach = TryGetAiPathEndpointToward(candidate.Grid, candidate.Occupant, plan.GateGrid, out var destination, out var pathEnergy, out var pathSteps);
                    return (Candidate: candidate, CanReach: canReach, Destination: destination, PathEnergy: pathEnergy, PathSteps: pathSteps);
                })
                .Where(move => move.CanReach)
                .OrderBy(move => move.PathEnergy)
                .ThenBy(move => move.PathSteps)
                .FirstOrDefault();
            if (closerMove != default)
            {
                FocusCameraOnBattleGrid(closerMove.Candidate.Grid);
                AppendBattleLog(closerMove.Candidate.Occupant, "AI", BattleFormat("log.ai.sortie_closer_move", "Gate sortie: move {0} -> {1} to close returned-sortie gate {2}; A* energy {3}, steps {4}.", closerMove.Candidate.Grid, closerMove.Destination, plan.GateGrid, closerMove.PathEnergy, closerMove.PathSteps));
                return TryExecuteBattleActionIntent(
                    new BattleActionIntent(BattleActionKind.Move, closerMove.Candidate.Grid, closerMove.Destination),
                    closerMove.Candidate.Occupant);
            }

            return false;
        }

        if (plan.Phase != AiGateSortiePhase.Engage ||
            !candidates.Any(candidate => candidate.Occupant.Marker == plan.SortieMarker))
        {
            return false;
        }

        if (IsAiSortieRetreatRequired(sortieUnit.Grid, sortieUnit.Occupant, plan) ||
            !_occupantsByGrid.TryGetValue(plan.TargetGrid, out var targetOccupants) ||
            !targetOccupants.Any(IsAttackerPiece))
        {
            _aiGateSortiePlan = plan with { Phase = AiGateSortiePhase.Return };
            return TryExecuteAiDefenderSortiePlan(candidates);
        }

        _selectedUnit = sortieUnit.Occupant;
        _selectedUnitGrid = sortieUnit.Grid;
        if (CalculateAttackableGrids(sortieUnit.Grid, sortieUnit.Occupant).Contains(plan.TargetGrid))
        {
            var target = GetAiAttackTargetForAttack(targetOccupants, sortieUnit.Occupant.TeamName, plan.TargetGrid);
            if (target != null)
            {
                var score = 16000 + GetAttackDamageAgainst(sortieUnit.Occupant, target);
                FocusCameraOnBattleGrid(sortieUnit.Grid);
                AppendBattleLog(sortieUnit.Occupant, "AI", BattleFormat("log.ai.sortie_attack", "Gate sortie: attack isolated attacker at {0} from exterior grid {1}.", plan.TargetGrid, sortieUnit.Grid));
                return TryExecuteAiAttack(sortieUnit.Grid, sortieUnit.Occupant, plan.TargetGrid, score, GetAiDecisionNoise(sortieUnit.Grid, plan.TargetGrid, participantCount: 1));
            }
        }

        return false;
    }

    private bool IsAiSortieRetreatRequired(BattleGridKey sortieGrid, BattleOccupantInfo sortieUnit, AiGateSortiePlan plan)
    {
        if (sortieUnit.TroopCount * 100 <= plan.StartingTroopCount * 35 ||
            sortieUnit.Morale.HasValue && sortieUnit.Morale.Value <= LowMoraleMovePenaltyThreshold)
        {
            return true;
        }

        var adjacentAttackers = GetOrthogonalNeighbors(sortieGrid.Grid)
            .Select(ToGroundGridKey)
            .Count(grid => _occupantsByGrid.TryGetValue(grid, out var occupants) && occupants.Any(IsAttackerPiece));
        if (adjacentAttackers >= 2)
        {
            return true;
        }

        return TryGetAiGateBreachEstimate(plan.GateGrid, out var arrivalTurns, out var breachTurns, out _) &&
               arrivalTurns <= 1 && breachTurns <= 2;
    }

    private bool IsAiDefenderSortiePlanHoldingGate(BattleGridKey gateGrid)
    {
        return _aiGateSortiePlan is { } plan &&
               gateGrid.Level == 0 &&
               GetConnectedGateGroup(plan.GateGrid.Grid).Contains(gateGrid.Grid) &&
               plan.Phase == AiGateSortiePhase.Exit &&
               _turnNumber <= plan.ExecuteTurn;
    }

    private bool TryAdvanceRam(BattleGridKey source, BattleOccupantInfo ram, IReadOnlyList<BattleGridKey> gates,
        IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        _selectedUnit = ram;
        _selectedUnitGrid = source;
        var slots = gates.SelectMany(g => GetOrthogonalNeighbors(g.Grid)
            .Where(p => IsWithinMap(p) && IsOutsideCityWall(p))
            .Select(p => (Gate: g, Slot: ToGroundGridKey(p))))
            .Where(p => IsAiSafeMovementDestination(p.Slot)).ToList();
        var allies = candidates.Where(c => c.Grid.Level == 0 && c.Occupant.TeamName == ram.TeamName &&
            BattleAiSiegePlanner.CanYieldForRam(c.Occupant.TroopType,
                !string.IsNullOrEmpty(GetCampaignTeam(c.Occupant)?.CooperationObjective), IsMessed(c.Occupant)))
            .ToDictionary(c => c.Grid, c => c.Occupant);
        var vacancies = allies.Keys.ToHashSet();
        var routes = new List<(BattleGridKey Gate, BattleGridKey Slot, List<BattleGridKey> Path, int Cost)>();
        const int budget = BattleMapData.Width * BattleMapData.Height * 2;
        // Only forecast vacancies here. Movement intents always revalidate the actual board.
        var inPosition = slots.Any(p => p.Slot == source);
        foreach (var (gate, slot) in slots)
        {
            if (inPosition) break;
            foreach (var clear in new[] { false, true })
            {
                if (!TryBuildMovePath(source, slot, budget, budget, out var path,
                    projectedVacancies: clear ? vacancies : null)) continue;
                var blockers = path.Count(vacancies.Contains);
                routes.Add((gate, slot, path, BattleAiSiegePlanner.RamRouteCost(GetMovePathEnergyCost(path), blockers)));
                if (clear || path.Count <= ram.MoveRange) break;
            }
        }

        foreach (var route in routes.OrderBy(r => r.Cost).ThenBy(r => r.Path.Count))
        {
            var energy = GetAvailableMoveEnergy(ram);
            var range = GetAvailableMoveRange(ram);
            var destination = source;
            foreach (var step in route.Path)
            {
                var cell = _mapData!.GetCell(step.X, step.Y);
                energy -= GetMoveEnergyCost(cell);
                range -= GetMoveRangeCost(cell);
                if (energy < 0 || range < 0) break;
                if (allies.TryGetValue(step, out var ally))
                {
                    _selectedUnit = ally;
                    _selectedUnitGrid = step;
                    var threat = GetAiThreatScore(step, ally);
                    var aside = CalculateReachableGrids(step, GetAvailableMoveEnergy(ally), GetAvailableMoveRange(ally))
                        .Where(p => p.Level == 0 && p != step && !slots.Any(s => s.Slot == p) &&
                            BattleAiSiegePlanner.IsRamYieldSafe(route.Path.Contains(p), _mapData.GetCell(p.X, p.Y).HasBridgeHealth,
                                IsAiSafeMovementDestination(p), GetAiThreatScore(p, ally), threat))
                        .OrderBy(p => GetManhattanDistance(step.Grid, p.Grid)).ThenBy(p => GetAiThreatScore(p, ally))
                        .ThenBy(p => p.Y).ThenBy(p => p.X).FirstOrDefault();
                    if (aside != default && TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, step, aside), ally))
                    {
                        AppendBattleLog(ally, "AI", BattleFormat("log.ai.ram_yield",
                            "{0} moves from {1} to {2} to clear the ram's approach to {3}.", FormatLogUnit(ally), step, aside, route.Slot));
                        return true;
                    }
                    _selectedUnit = ram;
                    _selectedUnitGrid = source;
                    break;
                }
                if (IsAiSafeMovementDestination(step)) destination = step;
            }
            if (destination == source) continue;
            if (!TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, source, destination), ram)) continue;
            AppendBattleLog(ram, "AI", BattleFormat("log.ai.ram_advance",
                "Ram targets gate {0} from {1}. Advance from {2} to {3}.", route.Gate, route.Slot, source, destination));
            return true;
        }

        AppendBattleLog(ram, "AI", BattleFormat("log.ai.ram_hold",
            "Ram holds at {0}. No safe advance or gate attack this turn.", source));
        MarkUnitActed(ram);
        return true;
    }

    private bool TryExecuteAiSiegeBreachAction(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        if (_mapData == null ||
            _mapData.ScenarioDefinition.ScenarioType == BattleScenarioType.FieldBattle ||
            !candidates.Any(candidate => IsAttackerPiece(candidate.Occupant)))
        {
            return false;
        }

        var intactGates = GetAiGateGrids()
            .Where(gateGrid =>
            {
                var cell = _mapData.GetCell(gateGrid.X, gateGrid.Y);
                return !cell.IsGateOpen && !cell.IsBroken && cell.HasStructureHealth;
            })
            .ToList();
        if (intactGates.Count == 0)
        {
            return false;
        }

        // Attackers need an entrance when the city is sealed; otherwise
        // generic enemy pursuit can lead them back and forth along the wall.
        var sealedGateNeedsBreach = BattleAiSiegePlanner.NeedsSealedGateBreach(HasBreachedCityGate());

        var breachActions = new List<(BattleGridKey Source, BattleOccupantInfo Unit, BattleGridKey Gate, int Damage, int Score)>();
        foreach (var attacker in candidates.Where(candidate => IsAttackerPiece(candidate.Occupant)))
        {
            if (attacker.Occupant.Energy < NormalAttackEnergyCost || !CanUseAttackCommand(attacker.Occupant))
            {
                continue;
            }

            _selectedUnit = attacker.Occupant;
            _selectedUnitGrid = attacker.Grid;
            foreach (var gateGrid in intactGates.Where(gateGrid => CalculateAttackableGrids(attacker.Grid, attacker.Occupant).Contains(gateGrid)))
            {
                var damage = GetStructureAttackDamage(attacker.Occupant);
                if (damage <= 0)
                {
                    continue;
                }

                var gateHealth = _mapData.GetCell(gateGrid.X, gateGrid.Y).StructureHealth;
                var turnsToBreach = Mathf.CeilToInt((float)gateHealth / damage);
                var isRam = attacker.Occupant.TroopType == TroopRam;
                var defenderRepair = GetAiDefenderGateRepairPotential(gateGrid);
                var isUnit = attacker.Occupant.Category == CategoryUnit;
                if (!BattleAiSiegePlanner.CanAttackGate(isRam, isUnit,
                    sealedGateNeedsBreach && isUnit && IsOutsideCityWall(attacker.Grid.Grid),
                    sealedGateNeedsBreach, turnsToBreach, damage, defenderRepair))
                {
                    continue;
                }

                var commandIntelligence = GetAiCommandIntelligence(attacker.Grid, attacker.Occupant);
                var score = BattleAiSiegePlanner.AttackScore(turnsToBreach, damage, isRam,
                    GetAiThreatScore(attacker.Grid, attacker.Occupant), commandIntelligence);
                breachActions.Add((attacker.Grid, attacker.Occupant, gateGrid, damage, score));
            }
        }

        if (sealedGateNeedsBreach)
        {
            var ram = candidates.FirstOrDefault(c => c.Occupant.TroopType == TroopRam && IsAttackerPiece(c.Occupant) &&
                !IsMessed(c.Occupant) && string.IsNullOrEmpty(GetCampaignTeam(c.Occupant)?.CooperationObjective));
            if (breachActions.Any(a => a.Unit.TroopType == TroopRam))
                breachActions.RemoveAll(a => a.Unit.TroopType != TroopRam);
            else if (ram.Occupant != null)
                return TryAdvanceRam(ram.Grid, ram.Occupant, intactGates, candidates);
        }

        var breachIndex = BattleAiSiegePlanner.SelectAttackIndex(breachActions
            .Select(action => (action.Score, action.Damage, action.Gate.Y, action.Gate.X)).ToArray());
        if (breachIndex >= 0)
        {
            var breachAction = breachActions[breachIndex];
            FocusCameraOnBattleGrid(breachAction.Source);
            AppendBattleLog(breachAction.Unit, "AI", BattleFormat("log.ai.breach_attack", "Siege breach: attack gate {0} with {1}; structure damage {2}, score {3}.", breachAction.Gate, FormatTroopType(breachAction.Unit.TroopType), breachAction.Damage, breachAction.Score));
            return TryExecuteBattleActionIntent(
                new BattleActionIntent(BattleActionKind.Attack, breachAction.Source, breachAction.Gate),
                breachAction.Unit);
        }

        var unitMoves = new List<(BattleGridKey Source, BattleOccupantInfo Unit, BattleGridKey Destination, BattleGridKey Gate, int PathEnergy, int PathSteps, int Score)>();
        foreach (var unit in candidates.Where(candidate => IsAttackerPiece(candidate.Occupant) &&
                     sealedGateNeedsBreach &&
                      BattleAiSiegePlanner.CanApproachGate(false,
                         candidate.Occupant.Category == CategoryUnit, IsOutsideCityWall(candidate.Grid.Grid),
                         true, CanUseAttackCommand(candidate.Occupant), GetStructureAttackDamage(candidate.Occupant))))
        {
            _selectedUnit = unit.Occupant;
            _selectedUnitGrid = unit.Grid;
            foreach (var gateGrid in intactGates)
            {
                foreach (var approachGrid in GetOrthogonalNeighbors(gateGrid.Grid).Select(ToGroundGridKey))
                {
                    if (!IsWithinMap(approachGrid.Grid) ||
                        !TryGetAiPathEndpointToward(unit.Grid, unit.Occupant, approachGrid, out var destination, out var pathEnergy, out var pathSteps))
                    {
                        continue;
                    }

                    var commandIntelligence = GetAiCommandIntelligence(unit.Grid, unit.Occupant);
                    var nearbyFriendlySupport = GetAllBattlePieces().Count(entry =>
                        entry.Occupant.TeamName == unit.Occupant.TeamName &&
                        entry.Occupant.Category == CategoryUnit &&
                        GetManhattanDistance(entry.Grid.Grid, gateGrid.Grid) <= 4);
                    var nearbyEnemyDefenders = GetAllBattlePieces().Count(entry =>
                        entry.Occupant.TeamName != unit.Occupant.TeamName &&
                        GetManhattanDistance(entry.Grid.Grid, gateGrid.Grid) <= 3);
                    var score = BattleAiSiegePlanner.MoveScore(unit.Occupant.TroopType == TroopRam,
                        nearbyFriendlySupport, nearbyEnemyDefenders, pathEnergy, pathSteps,
                        GetAiThreatScore(destination, unit.Occupant), commandIntelligence);
                    unitMoves.Add((unit.Grid, unit.Occupant, destination, gateGrid, pathEnergy, pathSteps, score));
                }
            }
        }

        var moveIndex = BattleAiSiegePlanner.SelectMoveIndex(unitMoves
            .Select(move => (move.Score, move.PathEnergy, move.PathSteps, move.Gate.Y, move.Gate.X)).ToArray());
        if (moveIndex < 0)
        {
            return false;
        }

        var unitMove = unitMoves[moveIndex];
        FocusCameraOnBattleGrid(unitMove.Source);
        AppendBattleLog(unitMove.Unit, "AI", BattleFormat("log.ai.breach_move", "Siege breach: move {0} -> {1} toward gate {2}; A* energy {3}, steps {4}.", unitMove.Source, unitMove.Destination, unitMove.Gate, unitMove.PathEnergy, unitMove.PathSteps));
        return TryExecuteBattleActionIntent(
            new BattleActionIntent(BattleActionKind.Move, unitMove.Source, unitMove.Destination),
            unitMove.Unit);
    }

    private int GetAiDefenderGateRepairPotential(BattleGridKey gateGrid)
    {
        if (_mapData == null || !IsWithinMap(gateGrid.Grid))
        {
            return 0;
        }

        var gateCell = _mapData.GetCell(gateGrid.X, gateGrid.Y);
        var missingHealth = gateCell.StructureMaxHealth - gateCell.StructureHealth;
        if (missingHealth <= 0)
        {
            return 0;
        }

        var repairPotential = 0;
        foreach (var defender in GetAllBattlePieces().Where(entry =>
                     IsDefenderPiece(entry.Occupant) &&
                     !HasUnitActed(entry.Occupant) &&
                     GetManhattanDistance(entry.Grid.Grid, gateGrid.Grid) == 1))
        {
            if (!CanRepairGate(defender.Occupant, gateGrid.Grid, gateCell) ||
                defender.Occupant.Energy < GetWorkEnergyCost(defender.Occupant, gateCell, WorkerWorkAction.General))
            {
                continue;
            }

            repairPotential += defender.Occupant.TroopType == TroopWorker
                ? WorkerGateRepairAmount
                : BattleBridgeSystem.EmergencyGateRepairAmount;
        }

        return Math.Min(missingHealth, repairPotential);
    }

    private bool TryGetAiOrdinaryAttackTarget(BattleGridKey targetGrid, string attackerTeamName, out BattleOccupantInfo target)
    {
        target = null!;
        // Closed gates own their target square. Their concealed defender must
        // never leak into normal attack, move+attack, or union scoring.
        if (IsClosedGateStructureTarget(targetGrid) ||
            !_occupantsByGrid.TryGetValue(targetGrid, out var occupants))
        {
            return false;
        }

        target = GetAiAttackTargetForAttack(occupants, attackerTeamName, targetGrid)!;
        return target != null;
    }

    private bool HasAttackerGateController(BattleGridKey gateGrid)
    {
        return _occupantsByGrid.TryGetValue(gateGrid, out var occupants) &&
               occupants.Any(occupant => IsAttackerPiece(occupant) && occupant.Category == CategoryUnit);
    }

    private int GetAiGateThreatLevel(BattleGridKey gateGrid)
    {
        if (_mapData == null || !IsWithinMap(gateGrid.Grid))
        {
            return 0;
        }

        if (HasAttackerGateController(gateGrid))
        {
            return 3;
        }

        if (_occupantsByGrid.TryGetValue(ToWallWalkGridKey(gateGrid.Grid), out var wallTopOccupants) &&
            wallTopOccupants.Any(IsAttackerPiece))
        {
            return 2;
        }

        if (GetOrthogonalNeighbors(gateGrid.Grid)
            .Select(ToGroundGridKey)
            .Any(grid => _occupantsByGrid.TryGetValue(grid, out var occupants) && occupants.Any(IsAttackerPiece)))
        {
            return 2;
        }

        return GetUsableCarLadderGrids()
            .Any(ladderGrid => GetCarLadderWallTopEndpoints(ladderGrid.Grid)
                .Any(wallTopGrid => GetManhattanDistance(wallTopGrid, gateGrid.Grid) <= 1))
            ? 1
            : 0;
    }

    private int GetAiGateDefensePriority(BattleGridKey gateGrid)
    {
        var immediateThreat = GetAiGateThreatLevel(gateGrid);
        if (immediateThreat <= 0 && !TryGetAiGateBreachEstimate(gateGrid, out _, out _, out _))
        {
            return 0;
        }

        var priority = immediateThreat * 5000;
        if (!TryGetAiGateBreachEstimate(gateGrid, out var arrivalTurns, out var breachTurns, out var damage))
        {
            return priority;
        }

        var totalTurns = arrivalTurns + breachTurns;
        return priority + Math.Max(0, 12000 - totalTurns * 2000) + damage * 25;
    }

    private bool TryGetAiGateBreachEstimate(BattleGridKey gateGrid, out int arrivalTurns, out int breachTurns, out int damage)
    {
        arrivalTurns = 0;
        breachTurns = 0;
        damage = 0;
        if (_mapData == null || !IsWithinMap(gateGrid.Grid))
        {
            return false;
        }

        var gateCell = _mapData.GetCell(gateGrid.X, gateGrid.Y);
        if (gateCell.IsGateOpen || gateCell.IsBroken || !gateCell.HasStructureHealth)
        {
            return false;
        }

        var estimates = new List<(int ArrivalTurns, int BreachTurns, int Damage)>();
        foreach (var attacker in GetAllBattlePieces().Where(entry => IsAttackerPiece(entry.Occupant)))
        {
            var structureDamage = GetStructureAttackDamage(attacker.Occupant);
            if (structureDamage <= 0)
            {
                continue;
            }

            var requiredAttacks = Mathf.CeilToInt((float)gateCell.StructureHealth / structureDamage);
            var isRam = attacker.Occupant.TroopType == TroopRam;
            if (!isRam && requiredAttacks > 2)
            {
                continue;
            }

            var pathEnergy = 0;
            var canAttackNow = CalculateAttackableGrids(attacker.Grid, attacker.Occupant).Contains(gateGrid);
            if (!canAttackNow)
            {
                var approachCosts = new List<int>();
                foreach (var approachGrid in GetOrthogonalNeighbors(gateGrid.Grid).Select(ToGroundGridKey))
                {
                    if (!IsWithinMap(approachGrid.Grid) ||
                        !TryGetAiPathEndpointToward(attacker.Grid, attacker.Occupant, approachGrid, out _, out var fullPathEnergy, out _))
                    {
                        continue;
                    }

                    approachCosts.Add(fullPathEnergy);
                }

                if (approachCosts.Count == 0)
                {
                    continue;
                }

                pathEnergy = approachCosts.Min();
            }

            var energyPerTurn = Math.Max(1, GetTeamEnergyCap(attacker.Occupant.TeamName));
            estimates.Add((Mathf.CeilToInt((float)pathEnergy / energyPerTurn), requiredAttacks, structureDamage));
        }

        var best = estimates
            .OrderBy(estimate => estimate.ArrivalTurns + estimate.BreachTurns)
            .ThenBy(estimate => estimate.ArrivalTurns)
            .ThenByDescending(estimate => estimate.Damage)
            .FirstOrDefault();
        if (best == default)
        {
            return false;
        }

        arrivalTurns = best.ArrivalTurns;
        breachTurns = best.BreachTurns;
        damage = best.Damage;
        return true;
    }

    private bool TryGetAiDefenderSortieTarget(BattleGridKey gateGrid, out BattleGridKey targetGrid, out BattleGridKey exitGrid)
    {
        targetGrid = default;
        exitGrid = default;
        if (_mapData == null ||
            gateGrid.Level != 0 ||
            !IsWithinMap(gateGrid.Grid) ||
            _mapData.GetCell(gateGrid.X, gateGrid.Y).IsGateOpen ||
            HasAttackerGateController(gateGrid))
        {
            return false;
        }

        if (_occupantsByGrid.TryGetValue(ToWallWalkGridKey(gateGrid.Grid), out var wallTopOccupants) &&
            wallTopOccupants.Any(IsAttackerPiece))
        {
            return false;
        }

        var exteriorAttackers = GetAllBattlePieces()
            .Where(entry => IsAttackerPiece(entry.Occupant) &&
                            entry.Grid.Level == 0 &&
                            !IsInsideCityGroundGrid(entry.Grid.Grid) &&
                            GetManhattanDistance(entry.Grid.Grid, gateGrid.Grid) is >= 2 and <= 3)
            .Select(entry => entry.Grid)
            .ToList();
        if (exteriorAttackers.Count != 1)
        {
            return false;
        }

        var exitGrids = GetOrthogonalNeighbors(gateGrid.Grid)
            .Where(IsWithinMap)
            .Where(grid => !IsInsideCityGroundGrid(grid))
            .Select(ToGroundGridKey)
            .Where(grid => !HasBlockingOccupant(grid))
            .Where(grid => GetManhattanDistance(grid.Grid, exteriorAttackers[0].Grid) < GetManhattanDistance(gateGrid.Grid, exteriorAttackers[0].Grid))
            .ToList();
        if (exitGrids.Count == 0)
        {
            return false;
        }

        if (TryGetAiGateBreachEstimate(gateGrid, out var arrivalTurns, out var breachTurns, out _) &&
            arrivalTurns <= 1 && breachTurns <= 2)
        {
            return false;
        }

        var defenderSupport = GetAllBattlePieces()
            .Count(entry => IsDefenderPiece(entry.Occupant) &&
                            entry.Occupant.Category == CategoryUnit &&
                            GetManhattanDistance(entry.Grid.Grid, gateGrid.Grid) <= 2);
        if (defenderSupport < 2)
        {
            return false;
        }

        var selectedTarget = exteriorAttackers[0];
        targetGrid = selectedTarget;
        exitGrid = exitGrids
            .OrderBy(grid => GetManhattanDistance(grid.Grid, selectedTarget.Grid))
            .First();
        return true;
    }

    private bool TryExecuteAiPostGateBreachSiegeEngineAction(BattleGridKey sourceGrid, BattleOccupantInfo unit)
    {
        _selectedUnit = unit;
        _selectedUnitGrid = sourceGrid;
        FocusCameraOnBattleGrid(sourceGrid);

        // A ladder remains on the exterior wall line to support climbing troops. It
        // only moves away if it is physically occupying the opened gate corridor.
        if (unit.TroopType == TroopLadder && !IsGateGrid(sourceGrid.Grid))
        {
            AppendBattleLog(unit, "AI", BattleFormat(
                "log.ai.post_breach_ladder_hold",
                "Gate breached: ladder holds at {0} outside the wall and will not enter the inner city.",
                sourceGrid));
            MarkUnitActed(unit);
            return true;
        }

        var rearDestination = GetAiRetreatExitAdvanceGrid(sourceGrid, unit);
        if (rearDestination.HasValue)
        {
            AppendBattleLog(unit, "AI", BattleFormat(
                "log.ai.post_breach_withdraw",
                "Gate breached: {0} withdraws {1} -> {2} to clear the gate corridor.",
                FormatTroopType(unit.TroopType),
                sourceGrid,
                rearDestination.Value));
            return TryExecuteBattleActionIntent(
                new BattleActionIntent(BattleActionKind.Move, sourceGrid, rearDestination.Value),
                unit);
        }

        AppendBattleLog(unit, "AI", BattleFormat(
            "log.ai.post_breach_hold",
            "Gate breached: {0} holds at {1}; no clear rear route is currently available.",
            FormatTroopType(unit.TroopType),
            sourceGrid));
        MarkUnitActed(unit);
        return true;
    }

    private bool TryExecuteAiFortressMissionAdvance(IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        if (candidates.Count == 0 || IsDefenderTeam(candidates[0].Occupant))
        {
            return false;
        }

        var teamName = candidates[0].Occupant.TeamName;
        if (!IsAiAttackerHiddenEnemyFortressMission(teamName))
        {
            return false;
        }

        var advances = new List<(BattleGridKey SourceGrid, BattleOccupantInfo Unit, BattleGridKey DestinationGrid, AiOutpostObjective Objective, int PathEnergy, int PathSteps, bool UsesFullAStar)>();
        foreach (var candidate in candidates.Where(candidate =>
                     candidate.Occupant.Category == CategoryUnit &&
                     candidate.Occupant.TroopType != TroopWorker &&
                     !candidate.Occupant.HasAttackedThisTurn))
        {
            // Path helpers read the selected piece for category-specific movement rules.
            // Bind them to this candidate, never to the last unit clicked or evaluated.
            var previousSelectedUnit = _selectedUnit;
            var previousSelectedUnitGrid = _selectedUnitGrid;
            _selectedUnit = candidate.Occupant;
            _selectedUnitGrid = candidate.Grid;
            foreach (var objective in GetAiOutpostObjectives(candidate.Occupant, []))
            {
                // A hidden defender may already occupy the fortress. In that case, advance to a legal adjacent grid
                // until the defender is discovered instead of treating the occupied fortress as an unreachable mission.
                var missionGoals = new[] { objective.Grid }
                    .Concat(GetMovementNeighbors(objective.Grid).Select(step => step.Grid))
                    .Distinct();
                foreach (var missionGoal in missionGoals)
                {
                    if (TryGetAiPathEndpointToward(
                            candidate.Grid,
                            candidate.Occupant,
                            missionGoal,
                            out var destinationGrid,
                            out var fullPathEnergy,
                            out var fullPathSteps))
                    {
                        advances.Add((candidate.Grid, candidate.Occupant, destinationGrid, objective, fullPathEnergy, fullPathSteps, UsesFullAStar: true));
                        break;
                    }

                    // Friendly units can temporarily block a bridge or narrow road. Keep the mission moving by
                    // selecting this turn's legal progress cell instead of treating that congestion as a permanent dead end.
                    if (TryGetAiLocalFortressAdvance(
                            candidate.Grid,
                            candidate.Occupant,
                            missionGoal,
                            out destinationGrid,
                            out var localPathEnergy,
                            out var localPathSteps))
                    {
                        advances.Add((candidate.Grid, candidate.Occupant, destinationGrid, objective, localPathEnergy, localPathSteps, UsesFullAStar: false));
                        break;
                    }
                }
            }

            _selectedUnit = previousSelectedUnit;
            _selectedUnitGrid = previousSelectedUnitGrid;
        }

        if (advances.Count == 0)
        {
            return false;
        }

        var chosenAdvance = advances
            .OrderByDescending(advance => advance.Objective.Score)
            .ThenBy(advance => advance.PathEnergy)
            .ThenBy(advance => advance.PathSteps)
            .ThenByDescending(advance => GetAiOfficerDecisionTieBreakScore(advance.Unit))
            .First();
        var routedObjective = chosenAdvance.Objective with
        {
            Reason = chosenAdvance.UsesFullAStar
                ? $"mission advance while enemy is hidden; A* energy {chosenAdvance.PathEnergy}, steps {chosenAdvance.PathSteps}"
                : $"mission advance while enemy is hidden; local progress around current blockage, energy {chosenAdvance.PathEnergy}, steps {chosenAdvance.PathSteps}"
        };
        var score = routedObjective.Score + GetOfficerTacticalIntelligence(chosenAdvance.Unit.OfficerName) * 15;
        return TryExecuteAiOutpostMove(
            chosenAdvance.SourceGrid,
            chosenAdvance.Unit,
            chosenAdvance.DestinationGrid,
            routedObjective,
            score,
            GetAiDecisionNoise(chosenAdvance.SourceGrid, chosenAdvance.DestinationGrid, participantCount: 1));
    }
}
