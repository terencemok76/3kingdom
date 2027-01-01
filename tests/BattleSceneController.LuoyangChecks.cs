#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Text.Json;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    internal void CheckLuoCrossing(bool classic)
    {
        var state = CreateBattleSaveData();
        var snapshot = JsonSerializer.Serialize(state.Cells,BattleSaveJsonOptions);
        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("user://luo-cells.json"),snapshot);
        if (state.Cells.Count != 625 || _mapData!.GetCell(12,14).BlocksMovement ||
            !_mapData.GetCell(6,14).BlocksMovement || _buildingDepthSpritesByGrid.Count != 4)
            throw new Exception("Luoyang terrain changed");
        var river = _mapData.GetCell(6,14);
        var worker = GetAllBattlePieces().First(p => p.Occupant.TroopType == BattleUnitTypes.TroopWorker).Occupant;
        if (!ApplyWorkerWork(worker,river.Grid,river,out _) ||
            !river.HasBridgeVisual || (!classic && _luoLandscape!.GetNode<TileMapLayer>("Engineering")
                .GetCellSourceId(river.Grid) != 8)) throw new Exception("Missing bridge");
        if (!classic)
        {
            var works = _luoLandscape!.GetNode<TileMapLayer>("Engineering");
            var fence = _mapData.Cells.Cast<BattleCellData>().First(c => !c.BlocksMovement && CanInstallWoodFence(c.Grid,c));
            _workerWorkAction = WorkerWorkAction.WoodFence;
            if (!ApplyWorkerWork(worker,fence.Grid,fence,out _) || works.GetCellSourceId(fence.Grid) != 0 ||
                _workerFenceLayer!.Visible || !ApplyWorkerWork(worker,fence.Grid,fence,out _) ||
                works.GetCellSourceId(fence.Grid) != -1) throw new Exception("Fence placement or removal failed");
        }
        ApplyBattleSaveData(state);
        if (JsonSerializer.Serialize(CreateBattleSaveData().Cells,BattleSaveJsonOptions) != snapshot ||
            _mapRoot!.GetChildren().Count(n => n.Name == "LuoyangPlain") != (classic ? 0 : 1))
            throw new Exception("Luoyang restore failed");
    }

}
#endif
