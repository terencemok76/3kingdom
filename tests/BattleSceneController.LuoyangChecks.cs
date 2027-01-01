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
        Vector2I Project(int x,int y) => FieldAtlas.IsWest(SceneFilePath) ? WestCell(new(x,y)) : new(x,y);
        if (state.Cells.Count != 625 || WorkCell(Project(10,13)).BlocksMovement ||
            !WorkCell(Project(6,22)).BlocksMovement || _buildingDepthSpritesByGrid.Count != 0)
            throw new Exception("Luoyang terrain changed");
        var river = WorkCell(Project(6,22));
        var worker = GetAllBattlePieces().First(p => p.Occupant.TroopType == BattleUnitTypes.TroopWorker).Occupant;
        if (!ApplyWorkerWork(worker,river.Grid,river,out _) ||
            !river.HasBridgeVisual || (!classic && _fieldLayer!.GetNode<TileMapLayer>("Engineering")
                .GetCellSourceId(river.Grid) != 8)) throw new Exception("Missing bridge");
        if (!classic)
        {
            var works = _fieldLayer!.GetNode<TileMapLayer>("Engineering");
            var fence = _mapData!.Cells.Cast<BattleCellData>().First(c => !c.BlocksMovement && CanInstallWoodFence(c.Grid,c));
            _workerWorkAction = WorkerWorkAction.WoodFence;
            if (!ApplyWorkerWork(worker,fence.Grid,fence,out _) || works.GetCellSourceId(fence.Grid) != 0 ||
                _workerFenceLayer!.Visible || !ApplyWorkerWork(worker,fence.Grid,fence,out _) ||
                works.GetCellSourceId(fence.Grid) != -1) throw new Exception("Fence placement or removal failed");
        }
        ApplyBattleSaveData(state);
        if (JsonSerializer.Serialize(CreateBattleSaveData().Cells,BattleSaveJsonOptions) != snapshot ||
            _mapRoot!.GetChildren().Count(n => n.Name == "RegionalField") != (classic ? 0 : 1))
            throw new Exception("Luoyang restore failed");
    }

}
#endif
