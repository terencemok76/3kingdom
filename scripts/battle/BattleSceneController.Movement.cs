using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattlePresentationSettings;
using static ThreeKingdom.Battle.BattleResourcePaths;
using static ThreeKingdom.Battle.BattleUnitTypes;
using static ThreeKingdom.Battle.BattleUnitVisualCatalog;
using ThreeKingdom.Core;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private bool TryMoveSelectedUnit(bool markAiActed = true, Action? onMoveAnimationComplete = null)
    {
        if (!_selectedGrid.HasValue || !_selectedUnitGrid.HasValue || _selectedUnit == null || _groundLayer == null)
        {
            return false;
        }

        if (!IsCurrentTurnPiece(_selectedUnit))
        {
            return false;
        }

        var destinationGrid = _selectedGridKey ?? GetDefaultGridKey(_selectedGrid.Value);
        var sourceGrid = _selectedUnitGrid.Value;
        if (destinationGrid == sourceGrid || HasBlockingOccupant(destinationGrid) || !_movableGrids.Contains(destinationGrid))
        {
            return false;
        }

        if (!_occupantsByGrid.TryGetValue(sourceGrid, out var sourceOccupants))
        {
            return false;
        }

        var movingOccupant = sourceOccupants.FirstOrDefault(static occupant => occupant.Marker != null && IsBattlePiece(occupant));
        if (movingOccupant == null || movingOccupant.Marker == null)
        {
            return false;
        }

        if (movingOccupant.HasAttackedThisTurn ||
            !TryBuildMovePath(sourceGrid, destinationGrid, movingOccupant.Energy, GetAvailableMoveRange(movingOccupant), out var movePath))
        {
            return false;
        }

        var moveEnergyCost = GetMovePathEnergyCost(movePath);
        var moveRangeCost = GetMovePathRangeCost(movePath);
        if (moveEnergyCost > movingOccupant.Energy || moveRangeCost > GetAvailableMoveRange(movingOccupant))
        {
            return false;
        }

        var passed = movePath.Where(HasBlockingOccupant).ToArray();
        movePath = ExpandMovePathWithCarLadderWaypoints(sourceGrid, movePath, movingOccupant);
        var pathPositions = movePath.Select(GetMarkerPosition).ToArray();
        var pathDirections = BuildPathDirections(sourceGrid, movePath);
        var pathModulates = BuildMovePathModulates(sourceGrid, movePath, movingOccupant);
        var moveDirection = pathDirections.Length > 0
            ? pathDirections[^1]
            : GetInfantryDirection(sourceGrid.Grid, destinationGrid.Grid);
        var remainsHidden = movingOccupant.IsHidden && IsForestGrid(destinationGrid);
        var movedOccupant = movingOccupant with
        {
            Marker = movingOccupant.Marker,
            FacingDirection = moveDirection,
            IsHidden = remainsHidden,
            Energy = movingOccupant.Energy - moveEnergyCost,
            RemainingMoveRange = movingOccupant.RemainingMoveRange - moveRangeCost
        };
        if (!_occupantsByGrid.Move(sourceGrid, movingOccupant, destinationGrid, movedOccupant))
        {
            return false;
        }
        if (IsCurrentTurnManagedByAi())
        {
            var prior = sourceGrid;
            foreach (var step in movePath)
            {
                if (prior.Level != step.Level && SideStairPeer(prior) == step)
                {
                    if (IsDefenderPiece(movedOccupant))
                        _lastDefenderStair[movedOccupant.Marker!] = (step, _turnNumber);
                    var flank = IsAttackerPiece(movedOccupant) && step.Level == 0;
                    AppendBattleLog(movedOccupant, "AI", flank
                        ? BattleFormat("log.ai.flank_entry", "{0} enters the city via side stairs from {1} to {2}.",
                            FormatLogUnit(movedOccupant), prior, step)
                        : BattleFormat("log.ai.side_stair", "{0} takes the side stairs from {1} to {2}.",
                            FormatLogUnit(movedOccupant), prior, step));
                }
                prior = step;
            }
        }
        UpdateMarkerStatusIndicator(movedOccupant);
        // A player may continue issuing commands after moving. Only the reminder is cleared.
        if (movedOccupant.Marker != null && !IsCurrentTurnManagedByAi())
        {
            _orderedThisTurn.Add(movedOccupant.Marker);
            _patrolDirty = true;
        }
        RegisterBattleDepthEntry(
            movedOccupant.Marker!,
            destinationGrid,
            movedOccupant.Category == CategorySiegeEngine ? BattleDepthRenderKind.SiegeEngine : BattleDepthRenderKind.Unit);
        RefreshBattleDepthLayerOrder();
        // A wall-top move does not need to reveal ground units hidden behind the
        // castle foreground.  Clearing every silhouette here made unrelated gate
        // and wall silhouettes disappear until this animation completed.
        var shouldTemporarilyRevealOccludedUnits =
            IsUnitOccludedByCastleVisual(sourceGrid) ||
            IsUnitOccludedByCastleVisual(destinationGrid);
        if (shouldTemporarilyRevealOccludedUnits)
        {
            RemoveOccludedUnitSilhouette(sourceGrid);
            RevealMarkerForOccludedMovement(movedOccupant);
        }
        _selectedUnitGrid = destinationGrid;
        _selectedUnit = movedOccupant;
        _selectedGrid = destinationGrid.Grid;
        _selectedGridKey = destinationGrid;
        _commandMode = BattleCommandMode.None;
        _selectedStrategyAction = BattleStrategyAction.None;
        _movableGrids.Clear();
        _attackableGrids.Clear();
        HideCommandMenu();
        PlayBattleMovementSfx(movedOccupant, sourceGrid, movePath);
        var trackAlliedMovement = _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn;
        if (trackAlliedMovement) _alliedAiMovementAnimations++;
        ApplyMoveAnimation(
            movedOccupant,
            moveDirection,
            GetMarkerPosition(destinationGrid),
            pathPositions,
            pathDirections,
            pathModulates,
            () =>
            {
                try
                {
                    RestoreMarkerAfterOccludedMovement(movedOccupant);
                    CaptureDefenseOutpost(destinationGrid, movedOccupant);
                    ApplyBattleFireEntryDamage(destinationGrid, movedOccupant);
                    RefreshOccludedUnitSilhouettes();
                    TryShowTerrainSpeech(movedOccupant, destinationGrid);
                    onMoveAnimationComplete?.Invoke();
                    RestorePlayerCommandMenuAfterMove(movedOccupant, destinationGrid);
                }
                finally
                {
                    if (trackAlliedMovement) _alliedAiMovementAnimations--;
                }
            });
        RememberWallDeparture(sourceGrid, destinationGrid, movedOccupant);
        if (passed.Length > 0)
            AppendBattleLog(movedOccupant, IsCurrentTurnManagedByAi() ? "AI" : "Move",
                BattleFormat("log.wall_transit", "{0} passes allies at {1} and stops at {2}.",
                    FormatLogUnit(movedOccupant), string.Join(" → ", passed), destinationGrid));
        AppendBattleLog(movedOccupant, "Move", BattleFormat("log.move", "{0} {1} -> {2}", FormatLogUnit(movedOccupant), sourceGrid, destinationGrid));
        if (movingOccupant.IsHidden && !remainsHidden)
        {
            AppendBattleLog(movedOccupant, "Status", BattleFormat("log.leave_forest", "{0} leaves forest and is no longer hidden", FormatLogUnit(movedOccupant)));
        }
        RefreshHiddenUnitVisibility();
        if (markAiActed)
        {
            MarkUnitActedForAiOnly(movedOccupant);
        }

        return true;
    }

    private void PlayBattleMovementSfx(BattleOccupantInfo occupant, BattleGridKey sourceGrid, IReadOnlyList<BattleGridKey> movePath)
    {
        if (GameAudioController.Instance == null)
        {
            return;
        }

        var crossesBridge = IsBridgeGrid(sourceGrid) || movePath.Any(IsBridgeGrid);
        if (occupant.Category == CategoryUnit)
        {
            if (occupant.TroopType == TroopCavalry)
            {
                GameAudioController.Instance.PlayGameplaySfx(
                    crossesBridge ? [CavalryCrossBridgeSfxPath] : CavalryMovementSfxPaths);
                return;
            }

            GameAudioController.Instance.PlayGameplaySfx(
                crossesBridge ? [InfantryCrossBridgeSfxPath] : InfantryMovementSfxPaths);
            return;
        }

        if (occupant.Category == CategorySiegeEngine &&
            occupant.TroopType is TroopCatapult or TroopSupplyCart or TroopRam or TroopLadder)
        {
            GameAudioController.Instance.PlayGameplaySfx(CatapultMovementSfxPaths);
        }
    }

    private bool IsBridgeGrid(BattleGridKey grid)
    {
        return _mapData != null &&
               grid.Level == 0 &&
               IsWithinMap(grid.Grid) &&
               _mapData.GetCell(grid.X, grid.Y).Terrain == BattleTerrainType.Bridge;
    }

    private void RestorePlayerCommandMenuAfterMove(BattleOccupantInfo movedOccupant, BattleGridKey destinationGrid)
    {
        // AI uses one planned action per step.  A player movement, however, is
        // non-terminal: keep the same team selected and restore its commands
        // after the animation, including when the marker itself is hidden by a
        // closed gate's foreground occlusion.
        if (IsCurrentTurnManagedByAi() ||
            _selectedUnit?.Marker != movedOccupant.Marker ||
            _selectedUnitGrid != destinationGrid ||
            !IsCurrentTurnPiece(movedOccupant))
        {
            return;
        }

        if (_selectedUnitGrid is { } menuGrid) ShowUnitMenu(menuGrid);
        RefreshInfoPanel();
        RefreshHighlights();
    }

    private Color?[]? BuildMovePathModulates(BattleGridKey sourceGrid, IReadOnlyList<BattleGridKey> movePath, BattleOccupantInfo movingOccupant)
    {
        if (movePath.Count == 0)
        {
            return null;
        }

        var silhouetteColor = GetOccludedUnitSilhouetteColor(movingOccupant);
        var pathModulates = new Color?[movePath.Count];
        var hasSilhouetteSegment = false;
        var previousGrid = sourceGrid;
        for (var index = 0; index < movePath.Count; index++)
        {
            var nextGrid = movePath[index];
            if (ShouldUseMovingSegmentSilhouette(previousGrid, nextGrid))
            {
                pathModulates[index] = silhouetteColor;
                hasSilhouetteSegment = true;
            }

            previousGrid = nextGrid;
        }

        return hasSilhouetteSegment ? pathModulates : null;
    }

    private bool ShouldUseMovingSegmentSilhouette(BattleGridKey sourceGrid, BattleGridKey destinationGrid)
    {
        return IsStairStep(sourceGrid, destinationGrid) ||
               IsUnitOccludedByCastleVisual(destinationGrid);
    }

    private BattleGridKey? SideStairPeer(BattleGridKey grid)
    {
        if (_mapData == null) return null;
        var scenario = _mapData.ScenarioDefinition;
        if (BattleMovementService.SideStairPeer(scenario.ScenarioType, scenario.DefaultStructureFacing, grid) is not { } peer)
            return null;
        return _mapData.GetCell(grid.X, grid.Y).Structure == BattleStructureType.Wall &&
            IsInsideCityGroundGrid(SideStairEntrance(grid).Grid) ? peer : null;
    }

    private BattleGridKey SideStairEntrance(BattleGridKey stair) =>
        ToGroundGridKey(stair.Grid + (_mapData?.ScenarioDefinition.DefaultStructureFacing == BattleStructureFacing.NorthWest
            ? Vector2I.Left : Vector2I.Up));

    private IEnumerable<BattleGridKey> SideStairFeet()
    {
        var nw = _mapData?.ScenarioDefinition.DefaultStructureFacing == BattleStructureFacing.NorthWest;
        foreach (var edge in new[] { 0, (nw ? BattleMapData.Height : BattleMapData.Width) - 1 })
        {
            var foot = nw ? new BattleGridKey(7, edge, 0) : new BattleGridKey(edge, 7, 0);
            if (SideStairPeer(foot).HasValue) yield return foot;
        }
    }

    private bool IsWallAccess(BattleGridKey grid) => IsGateGrid(grid.Grid) || SideStairPeer(grid).HasValue;

    private bool IsStairStep(BattleGridKey sourceGrid, BattleGridKey destinationGrid)
    {
        if (_mapData == null ||
            sourceGrid.Grid != destinationGrid.Grid ||
            !IsWithinMap(sourceGrid.Grid))
        {
            return false;
        }

        var isGateVerticalMove =
            (sourceGrid.Level == 0 && destinationGrid.Level == 2) ||
            (sourceGrid.Level == 2 && destinationGrid.Level == 0);
        if (!isGateVerticalMove)
        {
            return false;
        }

        return IsWallAccess(sourceGrid);
    }


    private void UpdateUnitSelection()
    {
        _selectedUnit = null;
        _selectedUnitGrid = null;
        _movableGrids.Clear();
        _attackableGrids.Clear();
        _strategyTargetGrids.Clear();
        _duelTargetGrids.Clear();
        _chargeTargetGrids.Clear();
        _hireOfficerTargetGrids.Clear();
        _commandMode = BattleCommandMode.None;

        if (!_selectedGrid.HasValue || _mapData == null)
        {
            return;
        }

        var selectedGridKey = _selectedGridKey;
        if (!selectedGridKey.HasValue)
        {
            return;
        }

        if (!_occupantsByGrid.TryGetValue(selectedGridKey.Value, out var occupants))
        {
            return;
        }

        var selectedUnit = occupants.FirstOrDefault(occupant => IsBattlePiece(occupant) && IsVisibleToCurrentTurnSide(occupant));
        if (selectedUnit == null)
        {
            return;
        }

        _selectedUnit = selectedUnit;
        _selectedUnitGrid = selectedGridKey.Value;
        if (IsPlayerControllableCurrentTurnPiece(selectedUnit))
        {
            _commandMode = BattleCommandMode.AwaitingCommand;
        }
    }

    private bool CanPassWallAlly(BattleGridKey grid, BattleOccupantInfo mover, bool ladder = false)
    {
        if (_mapData == null || _mapData.ScenarioDefinition.ScenarioType == BattleScenarioType.FieldBattle ||
            !_occupantsByGrid.TryGetValue(grid, out var units)) return false;
        var wall = grid.Level == 2 && IsWallTopGrid(grid.Grid);
        var stair = grid.Level == 0 && IsWallAccess(grid);
        return units.Any(IsBattlePiece) && units.Where(IsBattlePiece)
            .All(u => BattleMovementService.CanPassFriendly(mover, u, wall, stair, ladder));
    }

    // Use the same directed stair edges for range display and A*. A party
    // entering an occupied gate from the courtyard must go up on its next step.
    private bool CanTraverseOccupiedStep(BattleGridKey start, BattleGridKey from, BattleGridKey to,
        bool ladder, bool occupied)
    {
        if (from != start && from.Level == 0 && IsWallAccess(from) && HasBlockingOccupant(from) &&
            _selectedUnit?.Category == CategoryUnit &&
            !BattleMovementService.CanExitOccupiedGate(start.Level, IsStairStep(from, to)))
            return false;
        if (!occupied) return true;
        if (to.Level == 0 && (start.Level == 2) != IsStairStep(from, to)) return false;
        return _selectedUnit != null && CanPassWallAlly(to, _selectedUnit, ladder);
    }

    private IEnumerable<BattleGridKey> CalculateReachableGrids(BattleGridKey startGrid, int energyBudget, int rangeBudget)
    {
        if (_mapData == null || energyBudget <= 0 || rangeBudget <= 0)
        {
            yield break;
        }

        var frontier = new Queue<(BattleGridKey Grid, int RemainingEnergy, int RemainingRange)>();
        var visitedStates = new HashSet<(BattleGridKey Grid, int RemainingEnergy, int RemainingRange)> { (startGrid, energyBudget, rangeBudget) };
        var reachableGrids = new HashSet<BattleGridKey>();
        frontier.Enqueue((startGrid, energyBudget, rangeBudget));

        while (frontier.Count > 0)
        {
            var current = frontier.Dequeue();
            foreach (var step in GetMovementNeighbors(current.Grid))
            {
                var neighbor = step.Grid;
                if (!IsWithinMap(neighbor.Grid))
                {
                    continue;
                }

                var cell = _mapData.GetCell(neighbor.X, neighbor.Y);
                if (!CanEnterCell(current.Grid, neighbor, cell, step.UsesLadderBridge))
                {
                    continue;
                }

                if (IsCellBlockingMovement(cell))
                {
                    if (!CanTraverseBlockedCell(neighbor, cell, step.UsesLadderBridge))
                    {
                        continue;
                    }
                }

                var transit = neighbor != startGrid && HasBlockingOccupant(neighbor);
                if (!CanTraverseOccupiedStep(startGrid, current.Grid, neighbor, step.UsesLadderBridge, transit))
                {
                    continue;
                }

                var moveCost = GetMoveEnergyCost(cell);
                var remainingEnergy = current.RemainingEnergy - moveCost;
                var remainingRange = current.RemainingRange - GetMoveRangeCost(cell) - GetCarLadderTraversalRangePenalty(current.Grid, neighbor);
                if (remainingEnergy < 0 || remainingRange < 0)
                {
                    continue;
                }

                if (!visitedStates.Add((neighbor, remainingEnergy, remainingRange)))
                {
                    continue;
                }

                frontier.Enqueue((neighbor, remainingEnergy, remainingRange));

                if (!transit && neighbor != startGrid && reachableGrids.Add(neighbor))
                {
                    yield return neighbor;
                }
            }
        }
    }

    private bool TryBuildMovePath(
        BattleGridKey startGrid,
        BattleGridKey destinationGrid,
        int energyBudget,
        int rangeBudget,
        out List<BattleGridKey> path,
        BattleGridKey? ignoredBlockingGrid = null,
        IReadOnlySet<BattleGridKey>? additionalBlockedGrids = null,
        IReadOnlySet<BattleGridKey>? projectedVacancies = null)
    {
        path = [];
        if (_mapData == null || energyBudget <= 0 || rangeBudget <= 0)
        {
            return false;
        }

        var frontier = new PriorityQueue<BattleGridKey, (int EstimatedTotalCost, int LayerChanges, int GateVerticalSteps, int RangeCost, int Steps, int Sequence)>();
        var bestCost = new Dictionary<BattleGridKey, int> { [startGrid] = 0 };
        var pathStatsByGrid = new Dictionary<BattleGridKey, (int LayerChanges, int GateVerticalSteps, int RangeCost, int Steps)>
        {
            [startGrid] = (0, 0, 0, 0)
        };
        var previousByGrid = new Dictionary<BattleGridKey, BattleGridKey>();
        var sequence = 0;
        frontier.Enqueue(startGrid, (EstimateMoveCost(startGrid, destinationGrid), 0, 0, 0, 0, sequence++));

        while (frontier.Count > 0)
        {
            var current = frontier.Dequeue();
            if (current == destinationGrid)
            {
                path = RebuildMovePath(startGrid, destinationGrid, previousByGrid);
                return path.Count > 0 && GetMovePathRangeCost(path) <= rangeBudget;
            }

            foreach (var step in GetMovementNeighbors(current))
            {
                var neighbor = step.Grid;
                if (!IsWithinMap(neighbor.Grid))
                {
                    continue;
                }

                var cell = _mapData.GetCell(neighbor.X, neighbor.Y);
                if (!CanEnterCell(current, neighbor, cell, step.UsesLadderBridge))
                {
                    continue;
                }

                if (IsCellBlockingMovement(cell) && !CanTraverseBlockedCell(neighbor, cell, step.UsesLadderBridge))
                {
                    continue;
                }

                var checkOccupant = neighbor != startGrid && neighbor != ignoredBlockingGrid;
                if (checkOccupant && additionalBlockedGrids?.Contains(neighbor) == true) continue;
                var transit = checkOccupant && projectedVacancies?.Contains(neighbor) != true && HasBlockingOccupant(neighbor);
                if ((transit && neighbor == destinationGrid) ||
                    !CanTraverseOccupiedStep(startGrid, current, neighbor, step.UsesLadderBridge, transit))
                {
                    continue;
                }

                var moveCost = GetMoveEnergyCost(cell);
                var newCost = bestCost[current] + moveCost;
                if (newCost > energyBudget)
                {
                    continue;
                }

                var currentStats = pathStatsByGrid[current];
                var newStats = (
                    LayerChanges: currentStats.LayerChanges + (current.Level == neighbor.Level ? 0 : 1),
                    GateVerticalSteps: currentStats.GateVerticalSteps + (IsStairStep(current, neighbor) ? 1 : 0),
                    RangeCost: currentStats.RangeCost + GetMoveRangeCost(cell) + GetCarLadderTraversalRangePenalty(current, neighbor),
                    Steps: currentStats.Steps + 1);
                if (newStats.RangeCost > rangeBudget)
                {
                    continue;
                }
                if (bestCost.TryGetValue(neighbor, out var knownCost) &&
                    (knownCost < newCost ||
                     knownCost == newCost && !IsBetterPathTieBreak(newStats, pathStatsByGrid[neighbor])))
                {
                    continue;
                }

                bestCost[neighbor] = newCost;
                pathStatsByGrid[neighbor] = newStats;
                previousByGrid[neighbor] = current;
                var estimatedTotalCost = newCost + EstimateMoveCost(neighbor, destinationGrid);
                frontier.Enqueue(neighbor, (estimatedTotalCost, newStats.LayerChanges, newStats.GateVerticalSteps, newStats.RangeCost, newStats.Steps, sequence++));
            }
        }

        return false;
    }

    private bool TryGetAiPathEndpointToward(
        BattleGridKey startGrid,
        BattleOccupantInfo unit,
        BattleGridKey goalGrid,
        out BattleGridKey destinationGrid,
        out int fullPathEnergyCost,
        out int fullPathSteps,
        BattleGridKey? requiredLadder = null)
    {
        destinationGrid = default;
        fullPathEnergyCost = 0;
        fullPathSteps = 0;
        if (_mapData == null || goalGrid == startGrid)
        {
            return false;
        }

        var fullPathBudget = BattleMapData.Width * BattleMapData.Height * 2;
        if (!TryBuildMovePath(startGrid, goalGrid, fullPathBudget, fullPathBudget, out var fullPath))
        {
            return false;
        }

        if (requiredLadder.HasValue)
        {
            var landing = fullPath.FindIndex(g => g.Level == 2);
            if (landing != fullPath.Count - 1 ||
                !TryGetCarLadderGridForTransition(landing == 0 ? startGrid : fullPath[landing - 1],
                    goalGrid, out var ladder) || ladder != requiredLadder.Value)
                return false;
        }

        fullPathEnergyCost = GetMovePathEnergyCost(fullPath);
        bool foundEndpoint = false;
        fullPathSteps = fullPath.Count;
        var availableEnergy = GetAvailableMoveEnergy(unit);
        var availableRange = GetAvailableMoveRange(unit);
        var spentEnergy = 0;
        var spentRange = 0;
        var previous = startGrid;
        foreach (var grid in fullPath)
        {
            var cell = _mapData.GetCell(grid.X, grid.Y);
            spentEnergy += GetMoveEnergyCost(cell);
            spentRange += GetMoveRangeCost(cell) + GetCarLadderTraversalRangePenalty(previous, grid);
            previous = grid;
            if (spentEnergy > availableEnergy || spentRange > availableRange)
            {
                break;
            }

            if (!HasBlockingOccupant(grid) && IsAiSafeMovementDestination(grid))
            {
                destinationGrid = grid;
                foundEndpoint = true;
            }
        }

        return foundEndpoint; // (0,0,L0) is a valid north corner exit.
    }

    private bool TryGetAiPathEndpointTowardEnemy(
        BattleGridKey startGrid,
        BattleOccupantInfo unit,
        BattleGridKey enemyGrid,
        out BattleGridKey destinationGrid,
        out int fullPathEnergyCost,
        out int fullPathSteps)
    {
        destinationGrid = default;
        fullPathEnergyCost = 0;
        fullPathSteps = 0;

        // The enemy grid itself is occupied, so route to a legal adjacent approach
        // grid. This keeps full A* routing useful for pursuit across rivers, bridges,
        // gates, and other detours instead of scoring only the straight-line distance.
        var routes = new List<(BattleGridKey Destination, int EnergyCost, int Steps)>();
        foreach (var approachGrid in GetMovementNeighbors(enemyGrid)
                     .Select(step => step.Grid)
                     .Where(grid => IsWithinMap(grid.Grid))
                     .Distinct())
        {
            if (approachGrid == startGrid ||
                !TryGetAiPathEndpointToward(
                    startGrid,
                    unit,
                    approachGrid,
                    out var endpoint,
                    out var energyCost,
                    out var steps))
            {
                continue;
            }

            routes.Add((endpoint, energyCost, steps));
        }

        if (routes.Count == 0)
        {
            return false;
        }

        var bestRoute = routes
            .OrderBy(route => route.EnergyCost)
            .ThenBy(route => route.Steps)
            .ThenBy(route => route.Destination.Y)
            .ThenBy(route => route.Destination.X)
            .First();
        destinationGrid = bestRoute.Destination;
        fullPathEnergyCost = bestRoute.EnergyCost;
        fullPathSteps = bestRoute.Steps;
        return true;
    }

    private bool TryGetAiLocalFortressAdvance(
        BattleGridKey startGrid,
        BattleOccupantInfo unit,
        BattleGridKey goalGrid,
        out BattleGridKey destinationGrid,
        out int pathEnergyCost,
        out int pathSteps)
    {
        destinationGrid = default;
        pathEnergyCost = 0;
        pathSteps = 0;
        if (_mapData == null)
        {
            return false;
        }

        var currentDistance = GetManhattanDistance(startGrid.Grid, goalGrid.Grid);
        foreach (var candidateGrid in CalculateReachableGrids(
                     startGrid,
                     GetAvailableMoveEnergy(unit),
                     GetAvailableMoveRange(unit))
                 .Where(IsAiSafeMovementDestination)
                 .OrderBy(grid => GetManhattanDistance(grid.Grid, goalGrid.Grid))
                 .ThenBy(grid => GetManhattanDistance(startGrid.Grid, grid.Grid)))
        {
            if (GetManhattanDistance(candidateGrid.Grid, goalGrid.Grid) >= currentDistance ||
                !TryBuildMovePath(
                    startGrid,
                    candidateGrid,
                    GetAvailableMoveEnergy(unit),
                    GetAvailableMoveRange(unit),
                    out var path))
            {
                continue;
            }

            destinationGrid = candidateGrid;
            pathEnergyCost = GetMovePathEnergyCost(path);
            pathSteps = path.Count;
            return true;
        }

        return false;
    }

    private static int EstimateMoveCost(BattleGridKey fromGrid, BattleGridKey toGrid)
    {
        return Mathf.Abs(fromGrid.X - toGrid.X) +
               Mathf.Abs(fromGrid.Y - toGrid.Y) +
               (fromGrid.Level == toGrid.Level ? 0 : 1);
    }

    private static bool IsBetterPathTieBreak(
        (int LayerChanges, int GateVerticalSteps, int RangeCost, int Steps) candidate,
        (int LayerChanges, int GateVerticalSteps, int RangeCost, int Steps) known)
    {
        return candidate.LayerChanges < known.LayerChanges ||
               candidate.LayerChanges == known.LayerChanges && candidate.GateVerticalSteps < known.GateVerticalSteps ||
               candidate.LayerChanges == known.LayerChanges && candidate.GateVerticalSteps == known.GateVerticalSteps && candidate.RangeCost < known.RangeCost ||
               candidate.LayerChanges == known.LayerChanges && candidate.GateVerticalSteps == known.GateVerticalSteps && candidate.RangeCost == known.RangeCost && candidate.Steps < known.Steps;
    }

    private static List<BattleGridKey> RebuildMovePath(BattleGridKey startGrid, BattleGridKey destinationGrid, IReadOnlyDictionary<BattleGridKey, BattleGridKey> previousByGrid)
    {
        var path = new List<BattleGridKey>();
        var current = destinationGrid;
        while (current != startGrid)
        {
            path.Add(current);
            if (!previousByGrid.TryGetValue(current, out current))
            {
                return [];
            }
        }

        path.Reverse();
        return path;
    }

    private List<BattleGridKey> ExpandMovePathWithCarLadderWaypoints(BattleGridKey sourceGrid, IReadOnlyList<BattleGridKey> movePath, BattleOccupantInfo movingOccupant)
    {
        if (_mapData == null || movePath.Count == 0 || !CanUseCarLadderBridge(movingOccupant))
        {
            return movePath.ToList();
        }

        var expandedPath = new List<BattleGridKey>();
        var previousGrid = sourceGrid;
        foreach (var nextGrid in movePath)
        {
            if (TryGetCarLadderGridForTransition(previousGrid, nextGrid, out var ladderGrid))
            {
                AddPathGrid(expandedPath, ladderGrid, previousGrid);
            }

            AddPathGrid(expandedPath, nextGrid, previousGrid);
            previousGrid = nextGrid;
        }

        return expandedPath;
    }

    private bool TryGetCarLadderGridForTransition(BattleGridKey fromGrid, BattleGridKey toGrid, out BattleGridKey ladderGrid)
    {
        ladderGrid = default;
        if (_mapData == null || !IsWithinMap(fromGrid.Grid) || !IsWithinMap(toGrid.Grid))
        {
            return false;
        }

        if (!ShouldUseCarLadderBridgeForMove(fromGrid, toGrid) || IsStairStep(fromGrid, toGrid))
        {
            return false;
        }

        foreach (var candidateLadderGrid in GetUsableCarLadderGrids())
        {
            var groundGrids = GetCarLadderGroundEndpoints(candidateLadderGrid.Grid).Select(ToGroundGridKey).ToList();
            var wallWalkGrids = GetCarLadderWallTopEndpoints(candidateLadderGrid.Grid).Select(ToWallWalkGridKey).ToList();
            var matchesGroundToWall = fromGrid.Level != 2 &&
                                      groundGrids.Contains(fromGrid) &&
                                      wallWalkGrids.Contains(toGrid);
            var matchesWallToGround = fromGrid.Level == 2 &&
                                      wallWalkGrids.Contains(fromGrid) &&
                                      groundGrids.Contains(toGrid);
            if (!matchesGroundToWall && !matchesWallToGround)
            {
                continue;
            }

            ladderGrid = candidateLadderGrid;
            return true;
        }

        return false;
    }

    private IEnumerable<(BattleGridKey Grid, bool UsesLadderBridge)> GetMovementNeighbors(BattleGridKey grid)
    {
        if (_selectedUnit != null && BattleMovementService.CanUseSideStair(_selectedUnit) &&
            SideStairPeer(grid) is { } peer)
            yield return (peer, false);

        var verticalGateStep = ResolveGateVerticalStepGridKey(grid);
        if (verticalGateStep.HasValue)
        {
            yield return (verticalGateStep.Value, false);
        }

        foreach (var neighbor in GetOrthogonalNeighbors(grid.Grid))
        {
            var neighborKey = ResolveStepGridKey(grid, neighbor);
            if (neighborKey.HasValue)
            {
                yield return (neighborKey.Value, false);
            }
        }

        foreach (var bridgeNeighbor in GetCarLadderBridgeNeighbors(grid))
        {
            yield return (bridgeNeighbor, true);
        }
    }

    private BattleGridKey? ResolveGateVerticalStepGridKey(BattleGridKey grid)
    {
        if (_mapData == null || !IsWithinMap(grid.Grid) || !CanUseGateVerticalStep(grid))
        {
            return null;
        }

        return grid.Level switch
        {
            2 => ToGroundGridKey(grid.Grid),
            0 => ToWallWalkGridKey(grid.Grid),
            _ => null
        };
    }

    private bool CanUseGateVerticalStep(BattleGridKey grid)
    {
        if (_mapData == null || _selectedUnit == null || !IsWithinMap(grid.Grid))
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        if (cell.Structure != BattleStructureType.Gate)
        {
            return false;
        }

        if (cell.IsGateOpen || cell.IsBroken)
        {
            return true;
        }

        if (_selectedUnit.Category != CategoryUnit)
        {
            return false;
        }

        return IsDefenderPiece(_selectedUnit) || grid.Level == 2;
    }

    private IEnumerable<BattleGridKey> GetCarLadderBridgeNeighbors(BattleGridKey grid)
    {
        if (_mapData == null || _selectedUnit == null || !CanUseCarLadderBridge(_selectedUnit) || !IsWithinMap(grid.Grid))
        {
            yield break;
        }

        var currentCell = _mapData.GetCell(grid.X, grid.Y);
        foreach (var ladderGrid in GetUsableCarLadderGrids())
        {
            var bridgeGroundGrids = GetCarLadderGroundEndpoints(ladderGrid.Grid).Select(ToGroundGridKey).ToList();
            var bridgeWallWalkGrids = GetCarLadderWallTopEndpoints(ladderGrid.Grid).Select(ToWallWalkGridKey).ToList();
            if (grid.Level == 2)
            {
                if (!bridgeWallWalkGrids.Contains(grid))
                {
                    continue;
                }

                foreach (var groundGrid in bridgeGroundGrids)
                {
                    yield return groundGrid;
                }

                continue;
            }

            if (!bridgeGroundGrids.Contains(grid))
            {
                continue;
            }

            foreach (var wallWalkGrid in bridgeWallWalkGrids)
            {
                yield return wallWalkGrid;
            }
        }
    }

    private bool TryGetCarLadderBridgePath(BattleGridKey sourceGrid, BattleGridKey destinationGrid, BattleOccupantInfo movingOccupant, out Vector2[] pathPositions, out BattleSpriteDirection[] pathDirections)
    {
        pathPositions = [];
        pathDirections = [];
        if (_mapData == null || !CanUseCarLadderBridge(movingOccupant) || !IsWithinMap(sourceGrid.Grid) || !IsWithinMap(destinationGrid.Grid))
        {
            return false;
        }

        if (!ShouldUseCarLadderBridgeForMove(sourceGrid, destinationGrid))
        {
            return false;
        }

        if (sourceGrid.Level == destinationGrid.Level ||
            (sourceGrid.Level != 2 && destinationGrid.Level != 2))
        {
            return false;
        }

        foreach (var ladderGrid in GetUsableCarLadderGrids())
        {
            var groundGrids = GetCarLadderGroundEndpoints(ladderGrid.Grid).Select(ToGroundGridKey).ToList();
            var wallWalkGrids = GetCarLadderWallTopEndpoints(ladderGrid.Grid).Select(ToWallWalkGridKey).ToList();
            var pathGrids = new List<BattleGridKey>();
            if (sourceGrid.Level != 2 && wallWalkGrids.Contains(destinationGrid))
            {
                var entryGrid = GetNearestGrid(sourceGrid, groundGrids);
                if (!entryGrid.HasValue)
                {
                    continue;
                }

                AddPathGrid(pathGrids, entryGrid.Value, sourceGrid);
                AddPathGrid(pathGrids, ladderGrid, sourceGrid);
                AddPathGrid(pathGrids, destinationGrid, sourceGrid);
            }
            else if (sourceGrid.Level == 2 && wallWalkGrids.Contains(sourceGrid))
            {
                var exitGrid = GetNearestGrid(destinationGrid, groundGrids);
                if (!exitGrid.HasValue)
                {
                    continue;
                }

                AddPathGrid(pathGrids, ladderGrid, sourceGrid);
                AddPathGrid(pathGrids, exitGrid.Value, sourceGrid);
                AddPathGrid(pathGrids, destinationGrid, sourceGrid);
            }
            else
            {
                continue;
            }

            if (pathGrids.Count == 0)
            {
                continue;
            }

            pathPositions = pathGrids.Select(GetMarkerPosition).ToArray();
            pathDirections = BuildPathDirections(sourceGrid, pathGrids);
            return true;
        }

        return false;
    }

    private static BattleGridKey? GetNearestGrid(BattleGridKey fromGrid, IEnumerable<BattleGridKey> candidates)
    {
        BattleGridKey? nearestGrid = null;
        var nearestDistance = int.MaxValue;
        foreach (var candidate in candidates)
        {
            var distance = Mathf.Abs(candidate.X - fromGrid.X) + Mathf.Abs(candidate.Y - fromGrid.Y);
            if (distance >= nearestDistance)
            {
                continue;
            }

            nearestGrid = candidate;
            nearestDistance = distance;
        }

        return nearestGrid;
    }

    private static void AddPathGrid(List<BattleGridKey> pathGrids, BattleGridKey grid, BattleGridKey sourceGrid)
    {
        if (grid == sourceGrid || (pathGrids.Count > 0 && pathGrids[^1] == grid))
        {
            return;
        }

        pathGrids.Add(grid);
    }

    private static BattleSpriteDirection[] BuildPathDirections(BattleGridKey sourceGrid, IReadOnlyList<BattleGridKey> pathGrids)
    {
        var directions = new BattleSpriteDirection[pathGrids.Count];
        var previousGrid = sourceGrid;
        for (var index = 0; index < pathGrids.Count; index++)
        {
            directions[index] = GetInfantryDirection(previousGrid.Grid, pathGrids[index].Grid);
            previousGrid = pathGrids[index];
        }

        return directions;
    }

    private static bool ShouldUseCarLadderBridgeForMove(BattleGridKey sourceGrid, BattleGridKey destinationGrid)
    {
        return sourceGrid.Level != destinationGrid.Level &&
               (sourceGrid.Level == 2 || destinationGrid.Level == 2);
    }

    private IEnumerable<BattleGridKey> GetUsableCarLadderGrids()
    {
        foreach (var (grid, occupants) in _occupantsByGrid)
        {
            if (!IsWithinMap(grid.Grid) || grid.Level!=0 || _mapData==null ||
                _mapData.GetCell(grid.X,grid.Y).IsBlockingStructure ||
                _mapData.GetCell(grid.X,grid.Y).IsWoodenBridge ||
                !GetCarLadderWallTopEndpoints(grid.Grid).Any())
            {
                continue;
            }

            if (occupants.Any(static occupant =>
                    occupant.Category == CategorySiegeEngine &&
                    occupant.TroopType == TroopLadder &&
                    occupant.Marker != null))
            {
                yield return grid;
            }
        }
    }

    private IEnumerable<Vector2I> GetCarLadderGroundEndpoints(Vector2I ladderGrid)
    {
        if (_mapData == null)
        {
            yield break;
        }

        foreach (var neighbor in GetOrthogonalNeighbors(ladderGrid))
        {
            if (!IsWithinMap(neighbor))
            {
                continue;
            }

            var cell = _mapData.GetCell(neighbor.X, neighbor.Y);
            if (!IsWallTopGrid(neighbor) && !cell.IsBlockingStructure)
            {
                yield return neighbor;
            }
        }
    }

    private IEnumerable<Vector2I> GetCarLadderWallTopEndpoints(Vector2I ladderGrid)
    {
        if (_mapData == null)
        {
            yield break;
        }

        foreach (var direction in GetOrthogonalDirections())
        {
            var adjacentGrid = ladderGrid + direction;
            if (!IsWithinMap(adjacentGrid))
            {
                continue;
            }

            if (!IsWallTopGrid(adjacentGrid))
            {
                continue;
            }

            yield return adjacentGrid;
        }
    }

    private static IEnumerable<Vector2I> GetOrthogonalDirections()
    {
        yield return new Vector2I(1, 0);
        yield return new Vector2I(-1, 0);
        yield return new Vector2I(0, 1);
        yield return new Vector2I(0, -1);
    }

    private IEnumerable<Vector2I> GetOrthogonalNeighbors(Vector2I grid)
    {
        yield return new Vector2I(grid.X + 1, grid.Y);
        yield return new Vector2I(grid.X - 1, grid.Y);
        yield return new Vector2I(grid.X, grid.Y + 1);
        yield return new Vector2I(grid.X, grid.Y - 1);
    }

    private IEnumerable<Vector2I> GetAdjacentEightNeighbors(Vector2I grid)
    {
        for (var y = -1; y <= 1; y++)
        {
            for (var x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0)
                {
                    continue;
                }

                yield return new Vector2I(grid.X + x, grid.Y + y);
            }
        }
    }

    private bool HasBlockingOccupant(BattleGridKey grid)
    {
        if (!_occupantsByGrid.TryGetValue(grid, out var occupants))
        {
            return false;
        }

        return occupants.Any(static occupant => IsBattlePiece(occupant));
    }

    private static bool IsBattlePiece(BattleOccupantInfo occupant)
    {
        return BattleMovementService.IsBattlePiece(occupant);
    }

    private static bool CanUseCarLadderBridge(BattleOccupantInfo occupant)
    {
        return BattleMovementService.CanUseCarLadderBridge(occupant);
    }

    private static int GetMoveCost(BattleCellData cell)
    {
        return BattleMovementService.GetMoveCost(cell);
    }

    private static int GetAvailableMoveEnergy(BattleOccupantInfo unit)
    {
        return BattleMovementService.GetAvailableMoveEnergy(unit);
    }

    private int GetTeamMoveRangeCap(BattleOccupantInfo unit)
    {
        if (IsPalaceGuard(unit)) return unit.MoveRange;
        var moveRange = Math.Max(1, GetEffectiveMoveRange(unit) - GetSiegeEngineMovePenalty(unit));
        return IsSustainedZeroFood(unit.TeamName)
            ? Math.Min(moveRange, SustainedZeroFoodMoveRangeCap)
            : moveRange;
    }

    private static int GetSiegeEngineMovePenalty(BattleOccupantInfo unit)
    {
        if (unit.Category != CategorySiegeEngine || unit.MaxHitPoints <= 0)
        {
            return 0;
        }

        var healthRatio = unit.HitPoints / (float)unit.MaxHitPoints;
        return healthRatio <= SiegeEngineCriticalHpRatio
            ? CriticalSiegeEngineMovePenalty
            : healthRatio <= SiegeEngineDamagedHpRatio
                ? DamagedSiegeEngineMovePenalty
                : 0;
    }

    private int GetAvailableMoveRange(BattleOccupantInfo unit)
    {
        return unit.HasAttackedThisTurn
            ? 0
            : Math.Min(unit.RemainingMoveRange, GetTeamMoveRangeCap(unit));
    }

    private static int GetMoveEnergyCost(BattleCellData cell)
    {
        return BattleMovementService.GetMoveEnergyCost(cell);
    }

    private int GetMoveRangeCost(BattleCellData cell)
    {
        // Road escort cavalry can enter forest, but one forest tile consumes its
        // complete movement-range allowance.  This is intentionally scoped to
        // the escort scenario; regular field and siege battles retain the
        // existing cavalry-forest prohibition.
        if (_selectedUnit != null &&
            IsCaravanEscortCavalryForestStep(_selectedUnit, cell))
        {
            return Math.Max(1, GetTeamMoveRangeCap(_selectedUnit));
        }

        return BattleMovementService.GetMoveRangeCost(cell);
    }

    private int GetCarLadderTraversalRangePenalty(BattleGridKey fromGrid, BattleGridKey toGrid)
    {
        if (!TryGetCarLadderGridForTransition(fromGrid, toGrid, out var ladderGrid) ||
            !_occupantsByGrid.TryGetValue(ladderGrid, out var occupants))
        {
            return 0;
        }

        var ladder = occupants.FirstOrDefault(occupant =>
            occupant.Category == CategorySiegeEngine &&
            occupant.TroopType == TroopLadder &&
            occupant.Marker != null);
        if (ladder == null || ladder.MaxHitPoints <= 0)
        {
            return 0;
        }

        var healthRatio = ladder.HitPoints / (float)ladder.MaxHitPoints;
        return healthRatio <= SiegeEngineCriticalHpRatio
            ? CriticalLadderTraversalRangeCost
            : healthRatio <= SiegeEngineDamagedHpRatio
                ? DamagedLadderTraversalRangeCost
                : 0;
    }

    private int GetMovePathEnergyCost(IEnumerable<BattleGridKey> path)
    {
        if (_mapData == null)
        {
            return int.MaxValue;
        }

        return path.Sum(grid => GetMoveEnergyCost(_mapData.GetCell(grid.X, grid.Y)));
    }

    private int GetMovePathRangeCost(IEnumerable<BattleGridKey> path)
    {
        if (_mapData == null)
        {
            return int.MaxValue;
        }

        var rangeCost = 0;
        var previousGrid = _selectedUnitGrid;
        foreach (var grid in path)
        {
            rangeCost += GetMoveRangeCost(_mapData.GetCell(grid.X, grid.Y));
            if (previousGrid.HasValue)
            {
                rangeCost += GetCarLadderTraversalRangePenalty(previousGrid.Value, grid);
            }

            previousGrid = grid;
        }

        return rangeCost;
    }

    private bool TryGetMovePreview(BattleGridKey? destinationGrid, out int energyCost, out int remainingEnergy, out int remainingMoveRange)
    {
        energyCost = 0;
        remainingEnergy = 0;
        remainingMoveRange = 0;
        if (_commandMode != BattleCommandMode.MoveSelect ||
            !destinationGrid.HasValue ||
            !IsVisibleMoveTarget(destinationGrid.Value) ||
            !_selectedUnitGrid.HasValue ||
            _selectedUnit == null ||
            !TryBuildMovePath(_selectedUnitGrid.Value, destinationGrid.Value, _selectedUnit.Energy, GetAvailableMoveRange(_selectedUnit), out var movePath))
        {
            return false;
        }

        energyCost = GetMovePathEnergyCost(movePath);
        remainingEnergy = _selectedUnit.Energy - energyCost;
        remainingMoveRange = _selectedUnit.RemainingMoveRange - GetMovePathRangeCost(movePath);
        return remainingEnergy >= 0 && remainingMoveRange >= 0;
    }

    private BattleHighlightVisualKind GetMoveHighlightVisualKind(BattleGridKey grid)
    {
        var canAttackAfterMove = TryGetMovePreview(grid, out _, out var remainingEnergy, out _) &&
                                 remainingEnergy >= NormalAttackEnergyCost;
        if (grid.Level == 2)
        {
            return canAttackAfterMove
                ? BattleHighlightVisualKind.WallTopMoveCanAttack
                : BattleHighlightVisualKind.WallTopMoveCannotAttack;
        }

        return canAttackAfterMove
            ? BattleHighlightVisualKind.MoveCanAttack
            : BattleHighlightVisualKind.MoveCannotAttack;
    }

    private BattleHighlightRenderer? _sideStairs;
    private BattleHighlightRenderer? _wallRoute;

    private void RefreshSideStairs()
    {
        if (_battleDepthLayer == null || _groundLayer == null) return;
        var marks = SideStairFeet().Select(foot =>
        {
            var top = SideStairPeer(foot)!.Value;
            return (GetHighlightPosition(foot), GetHighlightPosition(top),
                _hoverGridKey == foot || _hoverGridKey == top, _hoverGridKey == top);
        }).ToArray();
        if (_sideStairs == null)
        {
            if (marks.Length == 0) return;
            _sideStairs = new BattleHighlightRenderer { Name = "SideStairs", ZIndex = 1 };
            _battleDepthLayer.AddChild(_sideStairs);
        }
        _sideStairs.SetStairs(marks);
    }

    private string SideStairHint(BattleGridKey grid) =>
        SideStairPeer(grid) is not { } other ? "" : grid.Level == 0
            ? BattleFormat("ui.battle.stair_up", "↑ Ascend to {0}", other)
            : BattleFormat("ui.battle.stair_down", "↓ Descend to {0}", other);

    private void RefreshWallRoute()
    {
        if (_wallRoute != null) _wallRoute.Visible = false;
        if (_battleDepthLayer == null || _commandMode != BattleCommandMode.MoveSelect ||
            _selectedUnitGrid is not { } start || _selectedUnit == null ||
            _hoverGridKey is not { } goal || !IsVisibleMoveTarget(goal) ||
            (start.Level != 2 && goal.Level != 2) ||
            !TryBuildMovePath(start, goal, _selectedUnit.Energy, GetAvailableMoveRange(_selectedUnit), out var path))
            return;

        var marks = new List<(Vector2, Vector2, bool, bool)>();
        var previous = start;
        foreach (var step in path)
        {
            var stair = IsStairStep(previous, step);
            var point = GetHighlightPosition(step);
            var direction = (point - GetHighlightPosition(previous)).Normalized();
            if (stair || step != goal && IsVisibleCommandLevel(step))
                marks.Add((point, direction, stair, HasBlockingOccupant(step)));
            previous = step;
        }
        if (marks.Count == 0) return;
        if (_wallRoute == null)
        {
            _wallRoute = new BattleHighlightRenderer { Name = "WallRoute", ZIndex = 1 };
            _battleDepthLayer.AddChild(_wallRoute);
        }
        _wallRoute.SetRoute(marks.ToArray());
        _wallRoute.Visible = true;
    }

    private void RefreshHighlights()
    {
        RefreshActionGuide();
        RefreshLevelButton();
        ClearHighlightDepthVisuals();
        if (_battleDepthLayer == null || _groundLayer == null)
        {
            return;
        }

        AddRetreatExitHighlights(attacker: true, BattleHighlightVisualKind.AttackerRetreatExit);
        AddRetreatExitHighlights(attacker: false, BattleHighlightVisualKind.DefenderRetreatExit);

        RefreshSideStairs();
        RefreshWallRoute();
        foreach (var grid in _movableGrids.Where(IsVisibleMoveTarget))
        {
            AddHighlightDepthVisual(grid, GetMoveHighlightVisualKind(grid));
        }

        foreach (var grid in _attackableGrids.Where(IsVisibleCommandLevel))
        {
            AddHighlightDepthVisual(grid, BattleHighlightVisualKind.Attackable);
        }

        foreach (var grid in _workableGrids)
        {
            AddHighlightDepthVisual(grid, BattleHighlightVisualKind.Workable);
        }

        foreach (var grid in _strategyTargetGrids)
        {
            AddHighlightDepthVisual(grid, BattleHighlightVisualKind.Attackable);
        }

        if (_commandMode == BattleCommandMode.StrategySelect &&
            _selectedStrategyAction == BattleStrategyAction.Fire &&
            _hoverGridKey.HasValue &&
            _strategyTargetGrids.Contains(_hoverGridKey.Value))
        {
            foreach (var spreadGrid in GetFireSpreadTargets(_hoverGridKey.Value))
            {
                AddHighlightDepthVisual(spreadGrid, BattleHighlightVisualKind.Workable);
            }
        }

        foreach (var grid in _duelTargetGrids)
        {
            AddHighlightDepthVisual(grid, BattleHighlightVisualKind.Attackable);
        }

        foreach (var grid in _chargeTargetGrids)
        {
            AddHighlightDepthVisual(grid, BattleHighlightVisualKind.Attackable);
        }

        foreach (var grid in _hireOfficerTargetGrids)
        {
            AddHighlightDepthVisual(grid, BattleHighlightVisualKind.Attackable);
        }

        if (_selectedGridKey.HasValue && ShouldDisplaySelectedGridHighlight(_selectedGridKey.Value))
        {
            AddHighlightDepthVisual(_selectedGridKey.Value, BattleHighlightVisualKind.Selected);
        }
        else if (_selectedGrid.HasValue)
        {
            var defaultSelectedGridKey = GetDefaultGridKey(_selectedGrid.Value);
            if (ShouldDisplaySelectedGridHighlight(defaultSelectedGridKey))
            {
                AddHighlightDepthVisual(defaultSelectedGridKey, BattleHighlightVisualKind.Selected);
            }
        }

        RefreshBattleDepthLayerOrder();
    }

    private void AddRetreatExitHighlights(bool attacker, BattleHighlightVisualKind visualKind)
    {
        foreach (var exitGrid in GetRetreatExitGrids(attacker)
                     .Where(IsWithinMap)
                     .Select(GetDefaultGridKey))
        {
            AddHighlightDepthVisual(exitGrid, visualKind);
        }
    }

    private bool ShouldDisplaySelectedGridHighlight(BattleGridKey selectedGridKey)
    {
        return !_selectedUnitGrid.HasValue ||
               _selectedUnit == null ||
               selectedGridKey != _selectedUnitGrid.Value ||
               selectedGridKey.Level != 2 ||
               !IsBattlePiece(_selectedUnit);
    }

    private void AddHighlightDepthVisual(BattleGridKey grid, BattleHighlightVisualKind visualKind)
    {
        if (_battleDepthLayer == null)
        {
            return;
        }

        var visual = new BattleHighlightRenderer
        {
            Name = $"Highlight_{visualKind}_{grid.X}_{grid.Y}_L{grid.Level}",
            Position = GetHighlightPosition(grid),
            ZIndex = 0
        };
        visual.Configure(visualKind);
        _battleDepthLayer.AddChild(visual);
        _highlightDepthVisuals.Add(visual);
        RegisterBattleDepthEntry(visual, grid, ToBattleDepthRenderKind(visualKind));
    }

    private static BattleDepthRenderKind ToBattleDepthRenderKind(BattleHighlightVisualKind visualKind)
    {
        return visualKind switch
        {
            BattleHighlightVisualKind.Movable or
            BattleHighlightVisualKind.WallTopMovable or
            BattleHighlightVisualKind.MoveCanAttack or
            BattleHighlightVisualKind.MoveCannotAttack or
            BattleHighlightVisualKind.WallTopMoveCanAttack or
            BattleHighlightVisualKind.WallTopMoveCannotAttack => BattleDepthRenderKind.MoveHighlight,
            BattleHighlightVisualKind.Attackable => BattleDepthRenderKind.AttackHighlight,
            BattleHighlightVisualKind.Workable => BattleDepthRenderKind.MoveHighlight,
            BattleHighlightVisualKind.AttackerRetreatExit or BattleHighlightVisualKind.DefenderRetreatExit => BattleDepthRenderKind.MoveHighlight,
            BattleHighlightVisualKind.Selected => BattleDepthRenderKind.SelectedHighlight,
            _ => BattleDepthRenderKind.MoveHighlight
        };
    }


    private Button? _moveLevelButton;
    private int _inspectionLevel; // Ground at the start of each battle.
    private int? _commandTargetLevel;
    private bool UsesLevelSelector => ScenarioType is BattleScenarioType.SiegeAssault or BattleScenarioType.MoatSiegeBattle;
    private bool InspectingGrid => _commandMode is BattleCommandMode.None or BattleCommandMode.AwaitingCommand;
    private bool IsVisibleCommandLevel(BattleGridKey grid) =>
        !_commandTargetLevel.HasValue || grid.Level == _commandTargetLevel;

    private bool IsVisibleMoveTarget(BattleGridKey grid) =>
        IsVisibleCommandLevel(grid) && _movableGrids.Contains(grid);

    private void ChooseTargetLevel(IEnumerable<BattleGridKey> targets)
    {
        if (!UsesLevelSelector) return;
        bool ground = targets.Any(g => g.Level == 0);
        bool wall = targets.Any(g => g.Level == 2);
        _commandTargetLevel = ground && wall ? _selectedUnitGrid?.Level ?? _inspectionLevel
            : wall ? 2 : ground ? 0 : null;
    }

    private void SwapLevel()
    {
        if (_isBattleFinished || IsTurnBannerInputLocked()) return;
        if (InspectingGrid)
        {
            _inspectionLevel = _inspectionLevel == 0 ? 2 : 0;
            if (_selectedGridKey is { } previous)
            {
                var next = PickLevel(GetHighlightPosition(previous), _inspectionLevel);
                _selectedGridKey = next;
                _selectedGrid = next?.Grid;
                UpdateUnitSelection();
                if (_selectedUnit != null && next.HasValue) ShowUnitMenu(next.Value);
                else HideCommandMenu();
            }
        }
        else if (_commandTargetLevel.HasValue && _moveLevelButton is { Disabled: false })
            _commandTargetLevel = _commandTargetLevel == 2 ? 0 : 2;
        else return;
        UpdateHoverGrid();
        RefreshCoordinateLabel();
        RefreshInfoPanel();
        RefreshHighlights();
    }

    private void RefreshLevelButton()
    {
        if (!UsesLevelSelector || _isBattleFinished || _mapData == null)
        {
            _moveLevelButton?.Hide();
            return;
        }

        if (_moveLevelButton == null)
        {
            _moveLevelButton = new Button
            {
                Name = "MoveLevelButton",
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            GetNode<CanvasLayer>("UiLayer").AddChild(_moveLevelButton);
            _moveLevelButton.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
            _moveLevelButton.OffsetLeft = -190;
            _moveLevelButton.OffsetRight = 190;
            _moveLevelButton.OffsetTop = -68;
            _moveLevelButton.OffsetBottom = -22;
            ApplyBattleHudButtonStyle(_moveLevelButton, new Color("1c201e"), new Color("c69b4a"));
            _moveLevelButton.Pressed += SwapLevel;
        }

        var targets = _commandMode == BattleCommandMode.MoveSelect ? _movableGrids : _attackableGrids;
        bool canSwap = InspectingGrid || (_commandTargetLevel.HasValue &&
            targets.Any(g => g.Level != _commandTargetLevel));
        _moveLevelButton.Disabled = !canSwap;
        foreach (var silhouette in _occludedUnitSilhouettesByGrid.Values)
            silhouette.Modulate = OccludedUnitTint;
        string current = (_commandTargetLevel ?? _inspectionLevel) == 2
            ? BattleText("ui.battle.level_wall", "Wall L2")
            : BattleText("ui.battle.level_ground", "Ground L0");
        _moveLevelButton.Text = !canSwap ? current
            : _commandTargetLevel == 2 ? BattleText("ui.battle.move_wall", "Target: Wall L2   |   Switch to Ground L0")
            : _commandTargetLevel == 0 ? BattleText("ui.battle.move_ground", "Target: Ground L0   |   Switch to Wall L2")
            : _inspectionLevel == 2 ? BattleText("ui.battle.pick_wall", "Wall L2   |   Switch to Ground L0")
            : BattleText("ui.battle.pick_ground", "Ground L0   |   Switch to Wall L2");
        _moveLevelButton.Show();
    }

    private void OnMoveButtonPressed()
    {
        if (_selectedUnit == null ||
            !_selectedUnitGrid.HasValue ||
            !IsCurrentTurnPiece(_selectedUnit) ||
            HasUsedChargeThisTurn(_selectedUnit))
        {
            return;
        }

        _commandMode = BattleCommandMode.MoveSelect;
        _attackableGrids.Clear();
        _workableGrids.Clear();
        _movableGrids.Clear();
        _duelTargetGrids.Clear();
        _hireOfficerTargetGrids.Clear();
        foreach (var grid in CalculateReachableGrids(_selectedUnitGrid.Value, GetAvailableMoveEnergy(_selectedUnit), GetAvailableMoveRange(_selectedUnit)))
        {
            _movableGrids.Add(grid);
        }

        ChooseTargetLevel(_movableGrids);
        HideCommandMenu();
        RefreshInfoPanel();
        RefreshHighlights();
        RefreshOccludedUnitSilhouettes();
    }


    private bool CanTraverseBlockedCell(BattleGridKey grid, BattleCellData cell, bool usesLadderBridge = false)
    {
        _ = grid;

        if (grid.Level == 2 && IsWallTopGrid(grid.Grid))
        {
            return true;
        }

        if (!cell.IsBlockingStructure)
        {
            return true;
        }

        if (_selectedUnit == null)
        {
            return false;
        }

        if (grid.Level == 0 && SideStairPeer(grid).HasValue)
            return BattleMovementService.CanUseSideStair(_selectedUnit);

        if (cell.Structure == BattleStructureType.Gate && _selectedUnit.Category == CategoryUnit)
        {
            return IsDefenderPiece(_selectedUnit) || grid.Level == 0;
        }

        if (usesLadderBridge && grid.Level == 2 && IsWallTopGrid(grid.Grid) && CanUseCarLadderBridge(_selectedUnit))
        {
            return true;
        }

        return false;
    }

    private bool CanEnterCell(BattleGridKey sourceGrid, BattleGridKey destinationGrid, BattleCellData cell, bool usesLadderBridge = false)
    {
        if (_selectedUnit is { } guard && IsPalaceGuard(guard) && !InsidePalacePatrol(destinationGrid, guard))
            return false;
        if (_selectedUnit == null)
        {
            return false;
        }

        if (AvoidRecentStair(_selectedUnit, sourceGrid, destinationGrid)) return false;

        if (_restrictAiMeleeAscent && sourceGrid.Level == 0 && destinationGrid.Level == 2 &&
            IsDefenderPiece(_selectedUnit) && BattleAiSiegePlanner.IsWallMelee(_selectedUnit.TroopType))
        {
            return false;
        }

        if (cell.HasBridgeHealth && !BattleBridgeSystem.CanUnitTraverse(_selectedUnit, cell))
        {
            return false;
        }

        if (_selectedUnit.Category == CategorySiegeEngine)
        {
            return CanSiegeEngineEnterCell(sourceGrid, destinationGrid);
        }

        if (destinationGrid.Level == 2 && _selectedUnit.TroopType == TroopCavalry)
        {
            return false;
        }

        if (_selectedUnit.TroopType == TroopCavalry &&
            cell.Terrain == BattleTerrainType.Forest &&
            !CanEnterCaravanEscortForest(_selectedUnit, destinationGrid))
        {
            return false;
        }

        if (IsClosedGateGroundMoveBlocked(sourceGrid, destinationGrid))
        {
            return false;
        }

        var sourceCell = _mapData != null && IsWithinMap(sourceGrid.Grid)
            ? _mapData.GetCell(sourceGrid.X, sourceGrid.Y)
            : null;
        var sourceIsWallWalk = sourceGrid.Level == 2;
        var sourceIsCourtyard = sourceCell?.Terrain == BattleTerrainType.Courtyard &&
                                IsInsideCityGroundGrid(sourceGrid.Grid);
        if (destinationGrid.Level == 2 &&
            IsAttackerPiece(_selectedUnit) &&
            !sourceIsWallWalk &&
            !sourceIsCourtyard &&
            SideStairPeer(sourceGrid) != destinationGrid &&
            !(usesLadderBridge && CanUseCarLadderBridge(_selectedUnit)))
        {
            return false;
        }

        return true;
    }

    private bool CanEnterCaravanEscortForest(BattleOccupantInfo unit, BattleGridKey destinationGrid)
    {
        // A retreat exit is an evacuation route, not a terrain trap.  In the
        // road-escort scenario every battle piece must be able to enter it,
        // including a cavalry team when the authored exit tile is forest.
        return _activeCampaign?.IsCaravanEscortBattle == true &&
               (IsCaravanEscortCavalry(unit) ||
                IsCaravanEscortArrivalExit(unit, destinationGrid) ||
                IsCaravanEscortReturnExit(unit, destinationGrid) ||
                GetRetreatExitGrids(unit).Any(exitGrid => exitGrid == destinationGrid.Grid));
    }

    private bool IsCaravanEscortCavalryForestStep(BattleOccupantInfo unit, BattleCellData cell)
    {
        return cell.Terrain == BattleTerrainType.Forest &&
               IsCaravanEscortCavalry(unit);
    }

    private bool IsCaravanEscortCavalry(BattleOccupantInfo unit)
    {
        return _activeCampaign?.IsCaravanEscortBattle == true &&
               unit.TroopType == TroopCavalry;
    }

    private bool IsClosedGateGroundMoveBlocked(BattleGridKey sourceGrid, BattleGridKey destinationGrid)
    {
        if (_mapData == null ||
            sourceGrid.Level != 0 ||
            destinationGrid.Level != 0 ||
            sourceGrid.Grid == destinationGrid.Grid)
        {
            return false;
        }

        var sourceIsGate = IsGateGrid(sourceGrid.Grid);
        var destinationIsGate = IsGateGrid(destinationGrid.Grid);
        if (sourceIsGate == destinationIsGate)
        {
            return false;
        }

        var gateGrid = sourceIsGate ? sourceGrid.Grid : destinationGrid.Grid;
        var otherGrid = sourceIsGate ? destinationGrid.Grid : sourceGrid.Grid;
        var gateCell = _mapData.GetCell(gateGrid.X, gateGrid.Y);
        if (gateCell.IsGateOpen || gateCell.IsBroken)
        {
            return false;
        }

        return !IsInsideCityGroundGrid(otherGrid);
    }

    private bool CanSiegeEngineEnterCell(BattleGridKey sourceGrid, BattleGridKey destinationGrid)
    {
        if (destinationGrid.Level != 0)
        {
            return false;
        }

        if (_selectedUnit != null &&
            IsAttackerPiece(_selectedUnit) &&
            _selectedUnit.TroopType is TroopRam or TroopLadder &&
            IsInsideCityGroundGrid(destinationGrid.Grid))
        {
            // Rams are gate-breaking equipment and ladders are wall-access equipment;
            // neither may enter the inner courtyard through an opened or broken gate.
            return false;
        }

        // Buildings are defensive positions for human units, not siege engines.
        if (_mapData != null &&
            IsWithinMap(destinationGrid.Grid) &&
            (_mapData.GetCell(destinationGrid.X, destinationGrid.Y).ProvidesBuildingCover ||
             _mapData.GetCell(destinationGrid.X, destinationGrid.Y).IsWoodenBridge))
        {
            return false;
        }

        if (!IsInsideCityGroundGrid(destinationGrid.Grid))
        {
            return true;
        }

        return ScenarioType == BattleScenarioType.PalaceDefense ||
            IsGateGroundPassage(sourceGrid.Grid) || IsInsideCityGroundGrid(sourceGrid.Grid);
    }

    private bool IsInsideCityGroundGrid(Vector2I grid)
    {
        if (_mapData == null || !IsWithinMap(grid))
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        return cell.Terrain == BattleTerrainType.Courtyard && !IsWallTopGrid(grid);
    }


}
