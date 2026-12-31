using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattlePresentationSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;
using static ThreeKingdom.Battle.BattleUnitVisualCatalog;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private void BuildCastleDepthVisuals()
    {
        ClearCastleDepthVisuals();
        if (_battleDepthLayer == null || _groundLayer == null || _mapData == null)
        {
            return;
        }

        if (_castleLayer != null)
        {
            _castleLayer.Visible = false;
        }

        for (var y = 0; y < BattleMapData.Height; y++)
        {
            for (var x = 0; x < BattleMapData.Width; x++)
            {
                var cell = _mapData.GetCell(x, y);
                if (!BattleTileMapBuilder.TryGetCastleSpriteSpec(cell, out var spec))
                {
                    continue;
                }

                var sprite = CreateCastleDepthSprite(cell.Grid, spec);
                _battleDepthLayer.AddChild(sprite);
                _castleDepthSpritesByGrid[cell.Grid] = sprite;
                RegisterBattleDepthEntry(sprite, ToGroundGridKey(cell.Grid), BattleDepthRenderKind.CastleVisual);
            }
        }
    }

    private void ClearCastleDepthVisuals()
    {
        _luoWall?.Free();
        _luoWall = null;
        if (ScenarioType == BattleScenarioType.PalaceDefense)
        {
            _fieldLayer?.Free();
            _fieldLayer = null;
            _luoLandscape?.Free();
            _luoLandscape = null;
            _groundLayer?.Show();
        }
        foreach (var sprite in _castleDepthSpritesByGrid.Values)
        {
            _battleDepthEntries.Remove(sprite);
            sprite.QueueFree();
        }

        _castleDepthSpritesByGrid.Clear();
    }

    private Node2D? _palacePaving;

    private void BuildPalacePaving()
    {
        if (_groundLayer == null || _objectLayer == null || _mapRoot == null) return;
        var paving = new Node2D { Name = "PalacePaving", ZIndex = 2 };
        _mapRoot.AddChild(paving);
        _palacePaving = paving;
        // Decorative gardens extend beyond the playable diamond without creating walkable cells.
        var lawns = new TileMapLayer { TileSet = _groundLayer.TileSet, ZIndex = -4, Modulate = new Color("63766b") };
        var groves = new TileMapLayer { TileSet = _objectLayer.TileSet, ZIndex = -3, Modulate = new Color("879582") };
        paving.AddChild(lawns);
        paving.AddChild(groves);
        for (int y = -24; y < BattleMapData.Height + 24; y++)
        for (int x = -24; x < BattleMapData.Width + 24; x++)
        {
            var grid = new Vector2I(x, y);
            if (IsWithinMap(grid)) continue;
            lawns.SetCell(grid, 0, Vector2I.Zero);
            if (Math.Abs(x * 73 + y * 19 + x * y) % 7 < 3)
                groves.SetCell(grid, 0, Vector2I.Zero);
        }
        var origin = _groundLayer.MapToLocal(Vector2I.Zero);
        var east = _groundLayer.MapToLocal(Vector2I.Right) - origin;
        var south = _groundLayer.MapToLocal(Vector2I.Down) - origin;
        Vector2 Point(float x, float y) => origin + x * east + y * south;
        void Strip(float x, float y, float w, float h, string color)
        {
            paving.AddChild(new Polygon2D { Color = new Color(color), Antialiased = true,
                Polygon = [Point(x,y), Point(x+w,y), Point(x+w,y+h), Point(x,y+h)] });
        }
        // Stone coping follows the impassable water tiles. The center lane remains walkable.
        foreach (int start in new[] { 5, 15 })
        {
            foreach (var (width, color) in new[] { (0.19f, "574234"), (0.14f, "e5d0a4"), (0.045f, "a38863") })
            {
                foreach (var x in new[] { start - .5f, start + 4.5f }) Strip(x-width/2, 9.5f, width, 4, color);
                foreach (var y in new[] { 9.5f, 13.5f }) Strip(start-.5f-width/2, y-width/2, 5+width, width, color);
            }
        }
        Strip(11.29f, 5.5f, 1.42f, 10, "66261f");
        Strip(11.33f, 5.5f, 1.34f, 9.96f, "dda94c");
        Strip(11.39f, 5.5f, 1.22f, 9.9f, "913022");
        Strip(11.47f, 5.5f, 1.06f, 9.82f, "a83625d9");
        for (int y = 7; y <= 15; y++)
        {
            foreach (var (size, color) in new[] { (.35f, "e1a449"), (.29f, "8b251e"), (.16f, "f4ce76") })
                paving.AddChild(new Polygon2D { Color = new Color(color), Antialiased = true,
                    Polygon = Enumerable.Range(0, 16).Select(i =>
                    {
                        float radius = i % 2 == 0 ? size : size * .58f;
                        return Point(12 + radius * Mathf.Cos(i * Mathf.Pi / 8), y + radius * Mathf.Sin(i * Mathf.Pi / 8));
                    }).ToArray() });
        }
    }

    private void BuildBuildingDepthVisuals()
    {
        ClearBuildingDepthVisuals();
        if (_battleDepthLayer == null || _objectLayer == null || _mapData == null)
        {
            return;
        }

        if (_mapData.ScenarioDefinition.ScenarioType == BattleScenarioType.PalaceDefense)
        {
            BuildPalacePaving();
            var hall = GD.Load<PackedScene>("res://scenes/battle/ImperialHall.tscn").Instantiate<Sprite2D>();
            var center = BattleMapData.HallCenter;
            hall.Position = GetCastleDepthSpritePosition(center);
            _battleDepthLayer.AddChild(hall);
            _buildingDepthSpritesByGrid[center] = hall;
            RegisterBattleDepthEntry(hall, ToGroundGridKey(center), BattleDepthRenderKind.BuildingVisual);
        }

        for (var y = 0; y < BattleMapData.Height; y++)
        {
            for (var x = 0; x < BattleMapData.Width; x++)
            {
                var cell = _mapData.GetCell(x, y);
                if (!BattleTileMapBuilder.TryGetBuildingSpriteSpec(cell, out var spec))
                {
                    continue;
                }

                if (ShouldKeepFieldOutpostInObjectLayer(cell))
                {
                    // Keep the authored fortress tile with the forest tiles in ObjectLayer.
                    // A separate runtime host carries only the owner flag, so it can still update on capture.
                    var flagHost = new Node2D
                    {
                        Name = $"OutpostFlagHost_{cell.Grid.X}_{cell.Grid.Y}",
                        Position = GetCastleDepthSpritePosition(cell.Grid)
                    };
                    _battleDepthLayer.AddChild(flagHost);
                    _staticOutpostFlagHostsByGrid[cell.Grid] = flagHost;
                    RefreshDefenseOutpostFlag(cell.Grid);
                    RegisterBattleDepthEntry(flagHost, ToGroundGridKey(cell.Grid), BattleDepthRenderKind.BuildingVisual);
                    continue;
                }

                // Building tiles are rendered in the shared depth layer, not the fixed ObjectLayer.
                _objectLayer.EraseCell(cell.Grid);
                var sprite = CreateCastleDepthSprite(cell.Grid, spec);
                sprite.Name = $"Building_{cell.Grid.X}_{cell.Grid.Y}";
                _battleDepthLayer.AddChild(sprite);
                _buildingDepthSpritesByGrid[cell.Grid] = sprite;
                RefreshDefenseOutpostFlag(cell.Grid);
                RegisterBattleDepthEntry(sprite, ToGroundGridKey(cell.Grid), BattleDepthRenderKind.BuildingVisual);
            }
        }

        _objectLayer.UpdateInternals();
        RefreshLuoyangLandscape();
    }

    private void ClearBuildingDepthVisuals()
    {
        _palacePaving?.QueueFree();
        _palacePaving = null;
        foreach (var sprite in _buildingDepthSpritesByGrid.Values)
        {
            _battleDepthEntries.Remove(sprite);
            sprite.QueueFree();
        }

        foreach (var flagHost in _staticOutpostFlagHostsByGrid.Values)
        {
            _battleDepthEntries.Remove(flagHost);
            flagHost.QueueFree();
        }

        _buildingDepthSpritesByGrid.Clear();
        _staticOutpostFlagHostsByGrid.Clear();
        _outpostOwnerFlagsByGrid.Clear();
    }

    private void ClearHighlightDepthVisuals()
    {
        _wallRoute?.QueueFree();
        _wallRoute = null;
        foreach (var visual in _highlightDepthVisuals)
        {
            _battleDepthEntries.Remove(visual);
            visual.QueueFree();
        }

        _highlightDepthVisuals.Clear();
    }

    private Sprite2D CreateCastleDepthSprite(Vector2I grid, BattleTileMapBuilder.BattleTileSpriteSpec spec)
    {
        var sprite = new Sprite2D
        {
            Name = $"Castle_{grid.X}_{grid.Y}",
            Texture = spec.Texture,
            RegionEnabled = true,
            RegionRect = spec.Region,
            FlipH = spec.FlipHorizontally,
            Centered = false,
            Offset = -spec.Pivot,
            Position = GetCastleDepthSpritePosition(grid),
            ZIndex = 0
        };
        return sprite;
    }

    private Vector2 GetCastleDepthSpritePosition(Vector2I grid)
    {
        return _groundLayer?.MapToLocal(grid) ?? BattleMapRenderer.GridToWorld(grid);
    }

    private void RefreshCastleDepthVisual(Vector2I grid)
    {
        if (_battleDepthLayer == null || _mapData == null || !IsWithinMap(grid))
        {
            return;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        if (!BattleTileMapBuilder.TryGetCastleSpriteSpec(cell, out var spec))
        {
            if (_castleDepthSpritesByGrid.Remove(grid, out var removedSprite))
            {
                _battleDepthEntries.Remove(removedSprite);
                removedSprite.QueueFree();
            }

            RefreshBattleDepthLayerOrder();
            return;
        }

        if (!_castleDepthSpritesByGrid.TryGetValue(grid, out var sprite))
        {
            sprite = CreateCastleDepthSprite(grid, spec);
            _battleDepthLayer.AddChild(sprite);
            _castleDepthSpritesByGrid[grid] = sprite;
        }
        else
        {
            sprite.Texture = spec.Texture;
            sprite.RegionRect = spec.Region;
            sprite.FlipH = spec.FlipHorizontally;
            sprite.Offset = -spec.Pivot;
            sprite.Position = GetCastleDepthSpritePosition(grid);
        }

        if (_luoWall != null)
        {
            sprite.Hide();
            _luoWall.Sync();
            _luoWall.QueueRedraw();
        }
        RegisterBattleDepthEntry(sprite, ToGroundGridKey(grid), BattleDepthRenderKind.CastleVisual);
        RefreshBattleDepthLayerOrder();
    }

    private void RegisterBattleDepthEntry(Node2D node, BattleGridKey grid, BattleDepthRenderKind kind)
    {
        if (_battleDepthLayer != null && node.GetParent() != _battleDepthLayer)
        {
            node.Reparent(_battleDepthLayer);
        }

        node.ZIndex = 0;
        _battleDepthEntries[node] = new BattleDepthEntry(node, grid, kind, GetBattleDepthLocalOrder(kind));
    }

    private void RefreshBattleDepthLayerOrder()
    {
        if (_battleDepthLayer == null)
        {
            return;
        }

        var sortedEntries = _battleDepthEntries.Values
            .Where(entry => GodotObject.IsInstanceValid(entry.Node) && entry.Node.GetParent() == _battleDepthLayer)
            .OrderBy(entry => entry, Comparer<BattleDepthEntry>.Create(CompareBattleDepthEntries))
            .ToList();

        for (var index = 0; index < sortedEntries.Count; index++)
        {
            _battleDepthLayer.MoveChild(sortedEntries[index].Node, index);
        }
    }

    private static int CompareBattleDepthEntries(BattleDepthEntry left, BattleDepthEntry right)
    {
        var leftBand = GetBattleDepthRenderBand(left.Kind);
        var rightBand = GetBattleDepthRenderBand(right.Kind);
        if (leftBand != rightBand)
        {
            return leftBand.CompareTo(rightBand);
        }

        var leftDepth = GetBattleDepth(left.Grid);
        var rightDepth = GetBattleDepth(right.Grid);
        if (leftDepth != rightDepth)
        {
            return leftDepth.CompareTo(rightDepth);
        }

        if (left.LocalOrder != right.LocalOrder)
        {
            return left.LocalOrder.CompareTo(right.LocalOrder);
        }

        if (left.Grid.Y != right.Grid.Y)
        {
            return left.Grid.Y.CompareTo(right.Grid.Y);
        }

        return left.Grid.X.CompareTo(right.Grid.X);
    }

    private static int GetBattleDepthRenderBand(BattleDepthRenderKind kind)
    {
        return kind switch
        {
            BattleDepthRenderKind.CastleVisual => 0,
            BattleDepthRenderKind.BuildingVisual or
            BattleDepthRenderKind.MoveHighlight or
            BattleDepthRenderKind.SelectedHighlight => 3,
            BattleDepthRenderKind.AttackHighlight => 2,
            BattleDepthRenderKind.SiegeEngine or
            BattleDepthRenderKind.Unit => 3,
            BattleDepthRenderKind.FireEffect => 4,
            _ => 0
        };
    }

    private static int GetBattleDepth(BattleGridKey grid)
    {
        return grid.X + grid.Y + GetBattleLevelDepthOffset(grid.Level);
    }

    private static int GetBattleLevelDepthOffset(int level)
    {
        return level * WallTopLevelDepthOffset;
    }

    private static int GetBattleDepthLocalOrder(BattleDepthRenderKind kind)
    {
        return kind switch
        {
            BattleDepthRenderKind.CastleVisual => 0,
            BattleDepthRenderKind.BuildingVisual => 0,
            BattleDepthRenderKind.MoveHighlight => 4,
            BattleDepthRenderKind.AttackHighlight => 5,
            BattleDepthRenderKind.SelectedHighlight => 6,
            BattleDepthRenderKind.SiegeEngine => 10,
            BattleDepthRenderKind.Unit => 20,
            BattleDepthRenderKind.FireEffect => 30,
            _ => 0
        };
    }

    private void RefreshOccludedUnitSilhouettes()
    {
        ClearOccludedUnitSilhouettes();
        if (_occludedUnitSilhouetteLayer == null || _mapData == null)
        {
            return;
        }

        foreach (var (grid, occupants) in _occupantsByGrid)
        {
            if (!IsUnitOccludedByCastleVisual(grid))
            {
                continue;
            }

            var occupant = occupants.FirstOrDefault(candidate =>
                candidate.Marker != null &&
                IsBattlePiece(candidate) &&
                IsVisibleToCurrentTurnSide(candidate));
            if (occupant?.Marker == null)
            {
                continue;
            }

            occupant.Marker.Visible = false;
            // A silhouette is a resting visibility substitute.  Never copy the
            // marker's transient attack/hurt scene: that clone has no action
            // completion callback and would otherwise loop beneath the gate.
            var silhouette = occupant.Marker.CreateSilhouetteVisual(
                GetOccludedUnitSilhouetteColor(occupant),
                GetOccludedUnitIdleScene(occupant));
            if (silhouette == null)
            {
                ApplyHiddenMarkerVisibility(occupant);
                continue;
            }

            silhouette.Name = $"Occluded_{occupant.ShortLabel}_{grid.X}_{grid.Y}_L{grid.Level}";
            silhouette.Position = GetOccludedUnitSilhouettePosition(grid);
            // A ground unit on the inner stairs can project onto a wall defender.
            // Move only its clickable silhouette, leaving both logical cells intact.
            if (_luoWall != null)
            {
                var anchor = silhouette.Position;
                bool Clear(Vector2 point) => !_occupantsByGrid.Any(pair => pair.Key != grid &&
                    pair.Value.Any(u => u.Marker is { Visible: true } marker && marker.Position.DistanceTo(point) < 52)) &&
                    !_occludedUnitSilhouettesByGrid.Values.Any(s => s.Position.DistanceTo(point) < 52);
                if (!Clear(anchor))
                {
                    foreach (int side in new[] { _luoWall.West ? -1 : 1, _luoWall.West ? 1 : -1 })
                    {
                        var offset = new Vector2(62*side,-24);
                        if (!Clear(anchor+offset)) continue;
                        silhouette.Position += offset;
                        silhouette.AddChild(new Line2D { Points = [Vector2.Zero,-offset], Width = 1.5f,
                            DefaultColor = new Color("ffe1a5be"), ShowBehindParent = true });
                        break;
                    }
                }
            }
            _occludedUnitSilhouetteLayer.AddChild(silhouette);
            _occludedUnitSilhouettesByGrid[grid] = silhouette;
        }
    }

    private void ClearOccludedUnitSilhouettes()
    {
        RestoreOccludedMarkerVisibility();
        foreach (var silhouette in _occludedUnitSilhouettesByGrid.Values)
        {
            silhouette.QueueFree();
        }

        _occludedUnitSilhouettesByGrid.Clear();
    }

    private void RemoveOccludedUnitSilhouette(BattleGridKey grid)
    {
        if (!_occludedUnitSilhouettesByGrid.Remove(grid, out var silhouette))
        {
            return;
        }

        silhouette.QueueFree();
    }

    private static string GetOccludedUnitIdleScene(BattleOccupantInfo occupant)
    {
        return occupant.TroopType switch
        {
            TroopSpearman => GetSpearmanIdleScene(occupant.FacingDirection),
            TroopArcher => GetArcherIdleScene(occupant.FacingDirection),
            TroopCavalry => GetCavalryIdleScene(occupant.FacingDirection),
            TroopWorker => GetWorkerIdleScene(occupant.FacingDirection),
            TroopCatapult => GetCatapultIdleScene(occupant.FacingDirection),
            TroopSupplyCart => GetSupplyCarIdleScene(occupant.FacingDirection),
            TroopLadder => GetCarLadderIdleScene(occupant.FacingDirection),
            TroopRam => GetCarIdleScene(occupant.FacingDirection),
            _ => GetInfantryIdleScene(occupant.FacingDirection)
        };
    }

    private void RestoreOccludedMarkerVisibility()
    {
        foreach (var occupants in _occupantsByGrid.Values)
        {
            foreach (var occupant in occupants)
            {
                if (occupant.Marker != null && IsBattlePiece(occupant))
                {
                    ApplyHiddenMarkerVisibility(occupant);
                }
            }
        }
    }

    private bool IsUnitOccludedByCastleVisual(BattleGridKey grid)
    {
        if (_mapData == null || !IsWithinMap(grid.Grid))
        {
            return false;
        }

        if (grid.Level != 0)
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        if (cell.Structure == BattleStructureType.Gate)
        {
            if (cell.IsBroken)
            {
                return false;
            }

            // A unit occupying a closed gate is stationed on its protected inner side.
            // Keep the normal sprite behind the gatehouse and show only the existing
            // translucent silhouette, rather than making it look as if it stands outside.
            if (!cell.IsGateOpen)
            {
                return true;
            }

            return cell.HideGroundOccupantWhenGateOpen;
        }

        return SideStairPeer(grid).HasValue || cell.HideGroundOccupantWithForeground;
    }

    private Vector2 GetOccludedUnitSilhouettePosition(BattleGridKey grid) => GetMarkerPosition(grid);

    private static Color GetOccludedUnitSilhouetteColor(BattleOccupantInfo occupant)
    {
        return IsAttackerPiece(occupant)
            ? new Color(1.0f, 0.18f, 0.10f, 0.42f)
            : new Color(0.25f, 0.62f, 1.0f, 0.42f);
    }
}
