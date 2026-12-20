using System;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

internal static class BattleMovementService
{
    internal static BattleGridKey? SideStairPeer(BattleScenarioType scenario, BattleStructureFacing facing, BattleGridKey grid)
    {
        if (scenario == BattleScenarioType.FieldBattle ||
            facing is not (BattleStructureFacing.NorthEast or BattleStructureFacing.NorthWest)) return null;
        var nw = facing == BattleStructureFacing.NorthWest;
        var along = nw ? grid.Y : grid.X;
        var depth = nw ? grid.X : grid.Y;
        if (along != 0 && along != (nw ? BattleMapData.Height : BattleMapData.Width) - 1) return null;
        if (depth != 7 || grid.Level is not (0 or 2)) return null;
        return grid with { Level = 2 - grid.Level };
    }

    internal static bool CanUseSideStair(BattleOccupantInfo unit) =>
        unit.Category == CategoryUnit && unit.TroopType != TroopCavalry;

    internal static bool IsBattlePiece(BattleOccupantInfo unit) =>
        unit.Category == CategoryUnit || unit.Category == CategorySiegeEngine;

    // TeamName is the battle side, including allied factions. An occupied L0
    // gate is a stair, never a shortcut through the gate along the ground.
    internal static bool CanPassFriendly(BattleOccupantInfo mover, BattleOccupantInfo occupant,
        bool wallTop, bool gateStair, bool ladder) =>
        !ladder && (wallTop || gateStair) && mover.Category == CategoryUnit &&
        occupant.Category == CategoryUnit && mover.TeamName == occupant.TeamName;

    internal static bool CanExitOccupiedGate(int startLevel, bool vertical) =>
        startLevel == 2 ? !vertical : vertical;

    internal static bool CanUseCarLadderBridge(BattleOccupantInfo unit) =>
        BattleTeamIdentity.IsAttacker(unit.TeamName) &&
        unit.Category == CategoryUnit &&
        unit.TroopType is TroopInfantry or TroopSpearman or TroopArcher;

    internal static int GetMoveCost(BattleCellData cell) =>
        Math.Max(
            BattleBridgeSystem.GetMoveCost(cell),
            Math.Max(cell.MovementCost, cell.Terrain switch
            {
                BattleTerrainType.Forest => 2,
                BattleTerrainType.Swamp => 2,
                BattleTerrainType.Hill => 2,
                _ => 1
            }));

    internal static int GetAvailableMoveEnergy(BattleOccupantInfo unit) =>
        unit.HasAttackedThisTurn ? 0 : unit.Energy;

    internal static int GetMoveEnergyCost(BattleCellData cell) =>
        cell.Terrain == BattleTerrainType.Road ? 1 : Math.Max(2, GetMoveCost(cell) + 1);

    internal static int GetMoveRangeCost(BattleCellData cell) =>
        BattleBridgeSystem.GetMoveRangeCost(cell);
}
