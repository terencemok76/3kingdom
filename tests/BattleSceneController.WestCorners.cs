#if DEBUG
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private static Vector2I WestCell(Vector2I g) =>
        new(g.Y, BattleMapData.Width - 1 - g.X);

    private static Dictionary<string,Vector2I> WestFormationTargets(BattleScenarioDefinition east)
    {
        // Luoyang specifies only the two overrides. Other cities supply a full roster.
        var original=CreateKnownSceneUnitSpawnGrids(false);
        original.Remove("Ram");
        original.Remove("Ladder");
        foreach(var pair in east.UnitSpawnGrids) original[pair.Key]=pair.Value;
        return original.ToDictionary(p=>p.Key,p=>WestCell(p.Value));
    }

    // Offline authoring hook for tools/BakeWestFields.gd. Source layers are NE.
    public BattleScenarioDefinition BakeWestCorners(TileMapLayer deployment)
    {
        TileMapLayer Layer(string name)=>GetNode<TileMapLayer>("MapRoot/"+name+"Layer");
        var definition=(BattleScenarioDefinition)ScenarioDefinition!.Duplicate(true);
        var targets=WestFormationTargets(definition);
        // A valley head or the far bank of a canal may be cut off from the
        // corner. These maps author the exits on the playable side in NE.
        if(GetNodeOrNull<Node>("MapRoot/RegionalField")?.HasMeta("turn_exits")==true)
        {
            foreach(var (name,g) in targets) definition.UnitSpawnGrids[name]=g;
            definition.AttackerReinforcementEntranceGrids=new(definition.AttackerReinforcementEntranceGrids.Select(WestCell));
            definition.DefenderReinforcementEntranceGrids=new(definition.DefenderReinforcementEntranceGrids.Select(WestCell));
            definition.AttackerRetreatExitGrids=new(definition.AttackerRetreatExitGrids.Select(WestCell));
            definition.DefenderRetreatExitGrids=new(definition.DefenderRetreatExitGrids.Select(WestCell));
            var overlay=Layer("Overlay");
            foreach(var g in overlay.GetUsedCells())
                deployment.SetCell(WestCell(g),overlay.GetCellSourceId(g),overlay.GetCellAtlasCoords(g));
            return definition;
        }
        definition.UnitSpawnGrids=new();
        var map=BattleMapData.CreateFromTileMapLayers(Layer("Ground"),Layer("Moat"),Layer("Object"),
            Layer("Castle"),Layer("Overlay"),definition);
        // An infantry-only gap through trees cannot serve mounted reinforcements.
        var cells=map.Cells.Cast<BattleCellData>().Where(c=>!c.BlocksMovement && c.Terrain!=BattleTerrainType.Forest)
            .ToDictionary(c=>WestCell(c.Grid));
        var unseen=cells.Keys.ToHashSet();
        var main=new List<Vector2I>();
        while(unseen.Count>0)
        {
            var component=new List<Vector2I>{unseen.First()};
            unseen.Remove(component[0]);
            for(int i=0;i<component.Count;i++)
                foreach(var d in new[]{Vector2I.Up,Vector2I.Down,Vector2I.Left,Vector2I.Right})
                    if(unseen.Remove(component[i]+d)) component.Add(component[i]+d);
            if(component.Count>main.Count) main=component;
        }
        foreach(bool attack in new[]{true,false})
        {
            int Depth(Vector2I g)=>attack?48-g.X-g.Y:g.X+g.Y;
            var ranked=main.Where(g=>cells[g] is
                { Structure:BattleStructureType.None, IsDefenseOutpost:false, HasBridgeVisual:false,
                  Terrain:not (BattleTerrainType.Mountain or BattleTerrainType.Coast or BattleTerrainType.River or BattleTerrainType.Moat) })
                .OrderBy(Depth).ThenBy(g=>Math.Abs(g.X-g.Y)).ThenBy(g=>g.X).ToArray();
            if(ranked.Length<8) throw new Exception("Insufficient corner space: "+Name);
            var exits=new Godot.Collections.Array<Vector2I>(ranked.Take(8));
            if(attack)
            {
                definition.AttackerRetreatExitGrids=exits;
                definition.AttackerReinforcementEntranceGrids=new(exits);
            }
            else
            {
                definition.DefenderRetreatExitGrids=exits;
                definition.DefenderReinforcementEntranceGrids=new(exits);
            }
            // Transform each named NE position with its terrain. Keep valid anchors
            // before relocating any obstructed units so they cannot displace neighbours.
            int Distance(Vector2I a,Vector2I b)=>Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y);
            var pool=ranked.Where(g=>Depth(g)>=9 && (attack?g.X>=14:g.X<=10) &&
                exits.All(exit=>Distance(g,exit)>=4)).ToList();
            if(pool.Count<12) throw new Exception("Insufficient deployment space: "+Name);
            var slots=new List<Vector2I>();
            foreach(var (name,anchor) in targets
                .Where(p=>(p.Key.StartsWith("Defender",StringComparison.Ordinal) || p.Key=="Worker")!=attack)
                .OrderBy(p=>!pool.Contains(p.Value)).ThenBy(p=>p.Key,StringComparer.Ordinal).ToArray())
            {
                var grid=pool.OrderBy(g=>Distance(g,anchor)).ThenBy(g=>Math.Abs(g.X-anchor.X))
                    .ThenBy(g=>g.X).ThenBy(g=>g.Y).First();
                definition.UnitSpawnGrids[name]=grid;
                slots.Add(grid);
                pool.Remove(grid);
            }
            // Keep extra campaign slots close to the authored line, favouring NE deployment cells.
            var zone=attack?BattleDeploymentZone.Attacker:BattleDeploymentZone.Defender;
            var extras=pool.OrderBy(g=>slots.Min(p=>Distance(g,p)))
                .ThenBy(g=>cells[g].DeploymentZone!=zone).ThenBy(g=>g.X).ThenBy(g=>g.Y);
            foreach(var grid in slots.Concat(extras.Take(12-slots.Count)))
                deployment.SetCell(grid,0,new Vector2I(attack?0:1,0));
        }
        return definition;
    }
}
#endif
