#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    internal async Task CheckLuoSiege(bool west,bool classic,Func<string,float,int,Task> shot)
    {
        var gates = GetConnectedGateGroup(west ? new Vector2I(7,12) : new Vector2I(11,7));
        var saved = CreateBattleSaveData();
        string snapshot = JsonSerializer.Serialize(saved.Cells,BattleSaveJsonOptions);
        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("user://siege-cells.json"),snapshot);
        if (gates.Count != 2 || saved.Cells.Count != 625 || _castleDepthSpritesByGrid.Count != 25 ||
            !new[] { BattleUnitTypes.TroopRam,BattleUnitTypes.TroopLadder,BattleUnitTypes.TroopCatapult }
                .All(t => GetAllBattlePieces().Any(p => p.Occupant.TroopType == t)))
            throw new Exception("Missing siege cells or equipment");
        void Check(bool open,bool broken = false)
        {
            if ((_luoWall == null) != classic || _luoWall != null && _luoWall.West != west ||
                _castleDepthSpritesByGrid.Values.Any(s => s.Visible != classic) ||
                gates.Any(g => _mapData!.GetCell(g.X,g.Y).IsGateOpen != open ||
                    _mapData.GetCell(g.X,g.Y).IsBroken != broken ||
                    _mapData.GetCell(g.X,g.Y).IsBlockingStructure == open))
                throw new Exception($"Unexpected gate open={open}, broken={broken}");
        }
        Check(false);
        if (!classic && _occludedUnitSilhouettesByGrid.Any(pair =>
            GetAllBattlePieces().Any(p => p.Grid != pair.Key && p.Occupant.Marker is { Visible: true } marker &&
                marker.Position.DistanceTo(pair.Value.Position)<45)))
            throw new Exception("Overlapping stair silhouette and defending unit");
        await shot("closed",1,0);
        await shot("engines",.75f,5);
        await shot("city",.85f,-3);
        ToggleGateGroup(gates);
        Check(true);
        await shot("open",1.35f,0);
        ToggleGateGroup(gates);
        Check(false);
        ApplyGateGroupDamage(gates[0],BattleCellData.GateMaxHealth);
        Check(true,true);
        await shot("breach",1,0);
        if (RepairGate(gates[0],BattleCellData.GateMaxHealth) <= 0) throw new Exception("Gate repair failed");
        Check(false);
        ApplyBattleSaveData(saved);
        Check(false);
        if (JsonSerializer.Serialize(CreateBattleSaveData().Cells,BattleSaveJsonOptions) != snapshot)
            throw new Exception("Siege snapshot changed");
        await shot("restored",1,0);
    }
}
#endif
