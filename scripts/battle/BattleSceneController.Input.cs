using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattlePresentationSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private void HandleMouseButton(InputEventMouseButton mouseButton)
    {
        if (mouseButton.Pressed &&
            mouseButton.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown &&
            (IsPointInCommandMenu(mouseButton.GlobalPosition) ||
             IsPointInCameraZoomBlockedUi(mouseButton.GlobalPosition)))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mouseButton.Pressed && TryAdjustBattleCameraZoom(mouseButton))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_isBattleFinished)
        {
            HideCommandMenu();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mouseButton.ButtonIndex == MouseButton.Left && mouseButton.Pressed)
        {
            UpdateHoverGrid(mouseButton.Position);
            if (IsWallTransitHover()) return;
            _selectedGrid = _hoverGrid;
            _selectedGridKey = _hoverGridKey;
            if (_commandMode == BattleCommandMode.AllyCooperationTargetSelect)
            {
                if (_selectedGridKey.HasValue)
                    SetSelectedAllyAttackObjective(_selectedGridKey.Value);
                else
                    CancelCommandAction(clearSelection: true);

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }
            if (_commandMode == BattleCommandMode.AllyCooperationProtectSelect)
            {
                if (_selectedGridKey.HasValue)
                    SetSelectedAllyProtectObjective(_selectedGridKey.Value);
                else
                    CancelCommandAction(clearSelection: true);

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }
            if (_commandMode == BattleCommandMode.MoveSelect)
            {
                // Map and unit picking can resolve a tile behind the drawn diamonds.
                if (!_selectedGridKey.HasValue || !IsVisibleMoveTarget(_selectedGridKey.Value) ||
                    !TryExecuteSelectedBattleAction(BattleActionKind.Move))
                {
                    CancelCommandAction(clearSelection: true);
                }

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            if (_commandMode == BattleCommandMode.UnionSelect)
            {
                ConfirmUnionTarget(_selectedGridKey);
                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            if (_commandMode == BattleCommandMode.AttackSelect)
            {
                if (!TryExecuteSelectedBattleAction(BattleActionKind.Attack))
                {
                    CancelCommandAction(clearSelection: true);
                }

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            if (_commandMode == BattleCommandMode.StrategySelect)
            {
                var strategyKind = _selectedStrategyAction switch
                {
                    BattleStrategyAction.Extinguish => BattleActionKind.Extinguish,
                    BattleStrategyAction.Fire => BattleActionKind.FireStrategy,
                    _ => BattleActionKind.MentalStrategy
                };
                if (!TryExecuteSelectedBattleAction(strategyKind))
                {
                    CancelCommandAction(clearSelection: true);
                }

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            if (_commandMode == BattleCommandMode.DuelSelect)
            {
                if (!TryExecuteSelectedBattleAction(BattleActionKind.Duel))
                {
                    CancelCommandAction(clearSelection: true);
                }

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            if (_commandMode == BattleCommandMode.ChargeSelect)
            {
                if (!TryExecuteSelectedBattleAction(BattleActionKind.Charge))
                {
                    CancelCommandAction(clearSelection: true);
                }

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            if (_commandMode == BattleCommandMode.HireOfficerSelect)
            {
                if (!TryExecuteSelectedBattleAction(BattleActionKind.HireOfficer))
                {
                    CancelCommandAction(clearSelection: true);
                }

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            if (_commandMode == BattleCommandMode.WorkSelect)
            {
                if (!TryExecuteSelectedBattleAction(
                        BattleActionKind.Work,
                        useWoodFenceWork: _workerWorkAction == WorkerWorkAction.WoodFence))
                {
                    CancelCommandAction(clearSelection: true);
                }

                RefreshCoordinateLabel();
                RefreshInfoPanel();
                RefreshHighlights();
                return;
            }

            UpdateUnitSelection();
            if (_battleDebugOverlay?.Visible == true && _selectedUnit?.Category == CategoryUnit &&
                _debugNoLossOfficer != null)
            {
                int index = _debugNoLossChoices.IndexOf((_selectedUnit.FactionId, _selectedUnit.OfficerName));
                if (index >= 0)
                {
                    _debugNoLossOfficer.Select(index);
                    RefreshDebugNoLossButton();
                }
            }
            // Visible opponents and already-acted units use the same information
            // panel; ShowCommandMenu independently gates all actionable controls.
            if (_selectedUnit != null)
            {
                if (_selectedUnitGrid is { } grid)
                {
                    if (mouseButton.DoubleClick) FocusCameraOnBattleGrid(grid);
                    ShowUnitMenu(grid);
                }
            }
            else
            {
                HideCommandMenu();
            }

            RefreshCoordinateLabel();
            RefreshInfoPanel();
            RefreshHighlights();
            return;
        }

        if (mouseButton.ButtonIndex == MouseButton.Left && !mouseButton.Pressed)
        {
            _isDraggingBattleLog = false;
            _isResizingBattleLog = false;
        }
    }

    // Capture through _Input so crossing a HUD card cannot swallow the release.
    private bool HandleBattleRightGesture(InputEvent input)
    {
        if (input is not InputEventMouse mouse) return false;
        if (!_rightHeld && input is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
            return false;
        if (IsTurnBannerInputLocked() || BattleOverlayOpen(input))
        {
            _rightHeld = false;
            return false;
        }

        var point = mouse.Position;
        const float thresholdSquared = 8 * 8;
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            if (_isDraggingCommandMenu || _isDraggingBattleLog || _isResizingBattleLog ||
                _isDraggingTileInfoPanel || _isResizingTileInfoPanel ||
                (mouse.ButtonMask & MouseButtonMask.Left) != 0) return false;
            var panel = IsPointInTileInfoPanelMapPanSurface(point) && !IsPointInCommandMenu(point);
            if (!panel && !IsPointInCommandMenu(point) && IsPointInCameraZoomBlockedUi(point)) return false;
            _rightHeld = true;
            _isDraggingMap = false;
            _allowRightCancel = !panel;
            _rightOrigin = _lastMousePosition = point;
        }
        else if (input is InputEventMouseMotion)
        {
            if ((mouse.ButtonMask & MouseButtonMask.Right) == 0)
            {
                _rightHeld = false;
                return false;
            }
            _isDraggingMap |= point.DistanceSquaredTo(_rightOrigin) >= thresholdSquared;
            if (_isDraggingMap && _mapRoot != null)
            {
                var delta = (point - _lastMousePosition) / (_camera?.Zoom ?? Vector2.One);
                _mapRoot.Position = GetClampedMapPosition(_mapRoot.Position + delta);
                _lastMousePosition = point;
                UpdateHoverGrid(point);
            }
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right } release)
        {
            _rightHeld = false;
            if (!release.Canceled && !_isDraggingMap && _allowRightCancel &&
                point.DistanceSquaredTo(_rightOrigin) < thresholdSquared &&
                (IsPointInCommandMenu(point) || !IsPointInCameraZoomBlockedUi(point)))
                BackFromBattleCommand();
        }
        GetViewport().SetInputAsHandled();
        return true;
    }

    private bool BackFromBattleCommand()
    {
        if (!CanPatrol() || (_commandMode == BattleCommandMode.None && _selectedGridKey == null &&
            _commandMenu?.Visible != true)) return false;

        if (_commandMode is not (BattleCommandMode.None or BattleCommandMode.AwaitingCommand) &&
            _selectedUnitGrid is { } grid && _selectedUnit is { } unit &&
            TryGetCurrentOccupantAtGrid(grid, unit, out var current) && IsVisibleToCurrentTurnSide(current))
        {
            CancelCommandAction(clearSelection: false);
            _selectedGrid = grid.Grid;
            _selectedGridKey = grid;
            _selectedUnit = current;
            _commandMode = BattleCommandMode.AwaitingCommand;
            ShowUnitMenu(grid);
        }
        else
        {
            CancelCommandAction(clearSelection: true);
            _selectedGrid = null;
        }
        RefreshCoordinateLabel();
        RefreshInfoPanel();
        RefreshHighlights();
        return true;
    }

    private bool IsPointInCommandMenu(Vector2 globalPosition)
    {
        return _commandMenu?.Visible == true && _commandMenu.GetGlobalRect().HasPoint(globalPosition);
    }

    private bool IsPointInCameraZoomBlockedUi(Vector2 globalPosition)
    {
        return (_topBar?.Visible == true && _topBar.GetGlobalRect().HasPoint(globalPosition)) ||
               (_tileInfoPanel?.Visible == true && _tileInfoPanel.GetGlobalRect().HasPoint(globalPosition)) ||
               (_battleLogPanel?.Visible == true && _battleLogPanel.GetGlobalRect().HasPoint(globalPosition)) ||
               (_battleDebugOverlay?.Visible == true &&
                _battleDebugPanel?.GetGlobalRect().HasPoint(globalPosition) == true);
    }

    private bool TryAdjustBattleCameraZoom(InputEventMouseButton mouseButton)
    {
        if (_camera == null)
        {
            return false;
        }

        var zoomDelta = mouseButton.ButtonIndex switch
        {
            MouseButton.WheelUp => BattleCameraZoomStep,
            MouseButton.WheelDown => -BattleCameraZoomStep,
            _ => 0.0f
        };
        if (Mathf.IsZeroApprox(zoomDelta))
        {
            return false;
        }

        var zoom = Mathf.Clamp(_camera.Zoom.X + zoomDelta, MinimumBattleCameraZoom, MaximumBattleCameraZoom);
        var before = GetViewport().GetCanvasTransform().AffineInverse() * mouseButton.Position;
        _camera.Zoom = new Vector2(zoom, zoom);
        _camera.ForceUpdateScroll();
        if (_mapRoot != null)
        {
            var after = GetViewport().GetCanvasTransform().AffineInverse() * mouseButton.Position;
            _mapRoot.Position = GetClampedMapPosition(_mapRoot.Position + after - before);
            UpdateHoverGrid(mouseButton.Position);
        }

        return true;
    }

    private void HandleMouseMotion(InputEventMouseMotion mouseMotion)
    {
        if (_isDraggingCommandMenu && _commandMenu != null)
        {
            _commandMenu.Position = ClampCommandMenuPosition(mouseMotion.GlobalPosition - _commandMenuDragOffset);
            GetViewport().SetInputAsHandled();
        }
    }

    private Vector2 GetClampedMapPosition(Vector2 position)
    {
        var mapBounds = GetMapBounds();
        var visibleRect = GetVisibleWorldRect();

        return new Vector2(
            ClampAxis(position.X, mapBounds.Position.X, mapBounds.End.X, visibleRect.Position.X, visibleRect.End.X),
            ClampAxis(position.Y, mapBounds.Position.Y, mapBounds.End.Y, visibleRect.Position.Y, visibleRect.End.Y));
    }

    private void UpdateHoverGrid(Vector2? pointer = null)
    {
        if (_groundLayer == null || _mapData == null)
        {
            return;
        }

        var localMouse = pointer is { } point
            ? _groundLayer.GetGlobalTransformWithCanvas().AffineInverse() * point
            : _groundLayer.ToLocal(GetGlobalMousePosition());
        var newHoverGridKey = ResolvePointerGridKey(localMouse);
        var newHoverGrid = newHoverGridKey?.Grid;
        if (_hoverGrid == newHoverGrid && _hoverGridKey == newHoverGridKey)
        {
            return;
        }

        _hoverGrid = newHoverGrid;
        var previous = _hoverGridKey;
        _hoverGridKey = newHoverGridKey;
        if ((previous is { } old && SideStairPeer(old).HasValue) ||
            (newHoverGridKey is { } next && SideStairPeer(next).HasValue))
            RefreshSideStairs();
        if (_commandMode == BattleCommandMode.MoveSelect) RefreshWallRoute();
        RefreshCoordinateLabel();
    }

    private BattleGridKey? PickLevel(Vector2 point, int level)
    {
        var grid = _groundLayer!.LocalToMap(level == 2 ? point - WallTopOffset : point);
        if (level == 2) return IsWallTopGrid(grid) ? ToWallWalkGridKey(grid) : null;
        return IsWithinMap(grid) ? ToGroundGridKey(grid) : null;
    }

    private bool IsWallTransitHover() =>
        _commandMode == BattleCommandMode.MoveSelect && _hoverGridKey is { } grid &&
        grid != _selectedUnitGrid && _selectedUnit != null && CanPassWallAlly(grid, _selectedUnit);

    private BattleGridKey? ResolvePointerGridKey(Vector2 localMouse)
    {
        if (_groundLayer == null || _mapData == null)
        {
            return null;
        }

        var highlightedGrid = ResolvePointerHighlightedGrid(localMouse);
        if (highlightedGrid.HasValue)
        {
            return highlightedGrid.Value;
        }

        if (UsesLevelSelector && InspectingGrid)
        {
            // Unit hits override the inspection filter for this click only.
            // A faded ground silhouette must leave the wall tile above it clickable.
            if (_inspectionLevel == 0 && ResolvePointerOccludedUnitSilhouetteGridKey(localMouse) is { } groundUnit)
                return groundUnit;
            return ResolvePointerMarkerGridKey(localMouse, visibleOnly: true)
                ?? PickLevel(localMouse, _inspectionLevel);
        }
        if (_commandMode is BattleCommandMode.MoveSelect or BattleCommandMode.AttackSelect &&
            _commandTargetLevel is { } targetLevel)
        {
            var marker = ResolvePointerMarkerGridKey(localMouse, visibleOnly: true);
            return marker?.Level == targetLevel ? marker : PickLevel(localMouse, targetLevel);
        }

        var occludedUnitGrid = ResolvePointerOccludedUnitSilhouetteGridKey(localMouse);
        if (occludedUnitGrid.HasValue)
        {
            return occludedUnitGrid.Value;
        }

        // Project the pointer back down before looking up the elevated diamond.
        // Direct LocalToMap on the deck would pick city ground behind the wall.
        var deckCandidate = _groundLayer.LocalToMap(localMouse - WallTopOffset);
        if (IsWallTopGrid(deckCandidate))
        {
            return ToWallWalkGridKey(deckCandidate);
        }

        var groundCandidate = _groundLayer.LocalToMap(localMouse);
        var layeredGrid = ResolvePointerLayeredGridKey(localMouse, groundCandidate);
        if (layeredGrid.HasValue)
        {
            return layeredGrid.Value;
        }

        var markerGridKey = ResolvePointerMarkerGridKey(localMouse);
        if (markerGridKey.HasValue)
        {
            return markerGridKey.Value;
        }

        return IsWithinMap(groundCandidate) ? GetDefaultGridKey(groundCandidate) : null;
    }

    private BattleGridKey? ResolvePointerLayeredGridKey(Vector2 localMouse, Vector2I groundCandidate)
    {
        if (_groundLayer == null || !IsWithinMap(groundCandidate) || !IsWallAccess(ToGroundGridKey(groundCandidate)))
        {
            return null;
        }

        var groundKey = ToGroundGridKey(groundCandidate);
        var wallTopKey = ToWallWalkGridKey(groundCandidate);
        var inGroundDiamond = PointInDiamond(localMouse, GetHighlightPosition(groundKey), 46.0f, 24.0f);
        var inWallTopDiamond = PointInDiamond(localMouse, GetHighlightPosition(wallTopKey), 46.0f, 24.0f);
        if (inGroundDiamond && !inWallTopDiamond)
        {
            return groundKey;
        }

        if (inWallTopDiamond && !inGroundDiamond)
        {
            return wallTopKey;
        }

        if (inGroundDiamond && inWallTopDiamond)
        {
            var groundDistance = localMouse.DistanceSquaredTo(GetHighlightPosition(groundKey));
            var wallTopDistance = localMouse.DistanceSquaredTo(GetHighlightPosition(wallTopKey));
            return groundDistance <= wallTopDistance ? groundKey : wallTopKey;
        }

        return null;
    }

    private BattleGridKey? ResolvePointerHighlightedGrid(Vector2 localMouse)
    {
        var activeGrids = _commandMode switch
        {
            BattleCommandMode.MoveSelect => _movableGrids,
            BattleCommandMode.AttackSelect or BattleCommandMode.UnionSelect => _attackableGrids,
            BattleCommandMode.WorkSelect => _workableGrids,
            BattleCommandMode.StrategySelect => _strategyTargetGrids,
            BattleCommandMode.DuelSelect => _duelTargetGrids,
            BattleCommandMode.ChargeSelect => _chargeTargetGrids,
            BattleCommandMode.HireOfficerSelect => _hireOfficerTargetGrids,
            _ => null
        };

        if (activeGrids == null)
        {
            return null;
        }

        var highlightedCandidates = activeGrids
            .Where(grid => IsVisibleCommandLevel(grid))
            .Where(grid => PointInDiamond(localMouse, GetHighlightPosition(grid), 46.0f, 24.0f))
            .ToList();
        if (highlightedCandidates.Count == 0)
        {
            return null;
        }

        if (highlightedCandidates.Count == 1)
        {
            return highlightedCandidates[0];
        }

        var sharedGrid = highlightedCandidates[0].Grid;
        if (highlightedCandidates.All(grid => grid.Grid == sharedGrid))
        {
            var layeredGrid = ResolvePointerLayeredGridKey(localMouse, sharedGrid);
            if (layeredGrid.HasValue && highlightedCandidates.Contains(layeredGrid.Value))
            {
                return layeredGrid.Value;
            }
        }

        return highlightedCandidates
            .OrderBy(grid => localMouse.DistanceSquaredTo(GetHighlightPosition(grid)))
            .ThenByDescending(grid => grid.Level)
            .First();
    }

    private static bool PointInDiamond(Vector2 point, Vector2 center, float halfWidth, float halfHeight)
    {
        var dx = Mathf.Abs(point.X - center.X) / halfWidth;
        var dy = Mathf.Abs(point.Y - center.Y) / halfHeight;
        return dx + dy <= 1.0f;
    }

    private BattleGridKey? ResolvePointerMarkerGridKey(Vector2 localMouse, bool visibleOnly = false)
    {
        foreach (var (grid, occupants) in _occupantsByGrid)
        {
            foreach (var occupant in occupants)
            {
                if (occupant.Marker == null || !IsBattlePiece(occupant) ||
                    (visibleOnly && (!occupant.Marker.Visible || !IsVisibleToCurrentTurnSide(occupant))))
                {
                    continue;
                }

                var markerRadius = Mathf.Max(20.0f, occupant.Marker.Radius + 8.0f);
                var delta = localMouse - occupant.Marker.Position;
                if (delta.Length() <= markerRadius ||
                    (visibleOnly && Mathf.Abs(delta.X) <= 15 && delta.Y is >= -44 and < 0))
                {
                    return grid;
                }
            }
        }

        return null;
    }

    private BattleGridKey? ResolvePointerOccludedUnitSilhouetteGridKey(Vector2 localMouse)
    {
        if (_commandMode is BattleCommandMode.MoveSelect or BattleCommandMode.AttackSelect or BattleCommandMode.UnionSelect or BattleCommandMode.StrategySelect or BattleCommandMode.DuelSelect or BattleCommandMode.ChargeSelect or BattleCommandMode.HireOfficerSelect)
        {
            return null;
        }

        foreach (var (grid, silhouette) in _occludedUnitSilhouettesByGrid)
        {
            if (!GodotObject.IsInstanceValid(silhouette))
            {
                continue;
            }

            var delta = localMouse - silhouette.Position;
            if (delta.Length() <= 32f || (UsesLevelSelector && Mathf.Abs(delta.X) <= 15 && delta.Y is >= -44 and < 0))
            {
                return grid;
            }
        }

        return null;
    }

    private bool IsWithinMap(Vector2I grid)
    {
        return grid.X >= 0 &&
               grid.X < BattleMapData.Width &&
               grid.Y >= 0 &&
               grid.Y < BattleMapData.Height;
    }

    private BattleGridKey GetDefaultGridKey(Vector2I grid)
    {
        if (_mapData == null || !IsWithinMap(grid))
        {
            return ToGroundGridKey(grid);
        }

        return IsWallTopGrid(grid)
            ? ToWallWalkGridKey(grid)
            : ToGroundGridKey(grid);
    }

    private static BattleGridKey ToGroundGridKey(Vector2I grid)
    {
        return new BattleGridKey(grid.X, grid.Y, 0);
    }

    private static BattleGridKey ToWallWalkGridKey(Vector2I grid)
    {
        return new BattleGridKey(grid.X, grid.Y, 2);
    }

    private bool IsWallTopGrid(Vector2I grid)
    {
        if (_mapData == null || !IsWithinMap(grid))
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        return cell.Structure is BattleStructureType.Wall or BattleStructureType.Gate or BattleStructureType.Tower;
    }

    private BattleGridKey? ResolveStepGridKey(BattleGridKey sourceGrid, Vector2I destinationGrid)
    {
        if (_mapData == null || !IsWithinMap(destinationGrid))
        {
            return null;
        }

        if (sourceGrid.Level == 2)
        {
            if (IsWallTopGrid(destinationGrid))
            {
                return ToWallWalkGridKey(destinationGrid);
            }

            return null;
        }

        // The L0 landing is a dead end on the inside face. Its only
        // horizontal connection is the courtyard tile, even after a breach.
        if (sourceGrid.Level == 0 && SideStairPeer(sourceGrid).HasValue)
            return destinationGrid == SideStairEntrance(sourceGrid).Grid ? ToGroundGridKey(destinationGrid) : null;

        if (IsWallTopGrid(destinationGrid))
        {
            var foot = ToGroundGridKey(destinationGrid);
            if (SideStairPeer(foot).HasValue)
                return _selectedUnit != null && BattleMovementService.CanUseSideStair(_selectedUnit) &&
                    sourceGrid == SideStairEntrance(foot) ? foot : null;

            if (sourceGrid.Level == 0 &&
                IsGateGrid(sourceGrid.Grid) &&
                IsGateGrid(destinationGrid))
            {
                return ToGroundGridKey(destinationGrid);
            }

            // A closed gate is still a defendable L0 station.  Its wall-top
            // classification must not prevent defenders in the courtyard from
            // reaching it; later shared movement checks keep the exterior side
            // blocked until the gate opens or breaks.
            if (sourceGrid.Level == 0 &&
                IsGateGrid(destinationGrid) &&
                _selectedUnit != null &&
                IsDefenderPiece(_selectedUnit) &&
                IsInsideCityGroundGrid(sourceGrid.Grid))
            {
                return ToGroundGridKey(destinationGrid);
            }

            if (CanUseGateGroundPassage(destinationGrid) && sourceGrid.Level == 0)
            {
                return ToGroundGridKey(destinationGrid);
            }

            // A wall-top cell is never an implicit ramp from the adjacent courtyard.
            // GetMovementNeighbors adds explicit stairs, gates and deployed ladders.
            // This resolver is shared by previews, A*, action validation, and AI.
            return null;
        }

        return ToGroundGridKey(destinationGrid);
    }

    private bool IsGateGroundPassage(Vector2I grid)
    {
        if (_mapData == null || !IsWithinMap(grid))
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        return cell.Structure == BattleStructureType.Gate && (cell.IsGateOpen || cell.IsBroken);
    }

    private bool CanUseGateGroundPassage(Vector2I grid)
    {
        if (_mapData == null || !IsWithinMap(grid))
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        if (cell.Structure != BattleStructureType.Gate)
        {
            return false;
        }

        return cell.IsGateOpen || cell.IsBroken;
    }

    private bool IsGateGrid(Vector2I grid)
    {
        if (_mapData == null || !IsWithinMap(grid))
        {
            return false;
        }

        return _mapData.GetCell(grid.X, grid.Y).Structure == BattleStructureType.Gate;
    }
}
