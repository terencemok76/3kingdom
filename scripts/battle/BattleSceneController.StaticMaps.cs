using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private Node2D? _staticMap;
    private List<Vector3>? _recordApproach,_recordDitch;
    private const string MapsFolder="res://scenes/battle/maps/";
    private string StaticMapPath()
    {
        if(ScenarioType==BattleScenarioType.FieldBattle)
        {
            string original=FieldAtlas.Original(SceneFilePath);
            int city=Enumerable.Range(1,48).FirstOrDefault(id=>FieldAtlas.PathFor(id)==original);
            return city==0?"":MapsFolder+"field/"+(FieldAtlas.IsWest(SceneFilePath)?"west/":"")+FieldAtlas.Key(city)+".tscn";
        }
        if(!UsesCityDitch) return "";
        int id=MoatCity;
        if(id==9) return MapsFolder+"siege/Luoyang"+(IsNorthWestSceneVariant()?"West":"")+".tscn";
        int tier=GetSiegeHeraldry().Tier;
        string folder=IsNorthWestSceneVariant()!=(id%2==0)?"reverse/":"";
        return MapsFolder+"siege/"+folder+(tier==2?"":$"sizes/{tier}/")+FieldAtlas.Key(id)+".tscn";
    }

    private void SelectStaticMap()
    {
        _staticMap=null;
        var path=StaticMapPath();
        var args=OS.GetCmdlineUserArgs();
        if(path=="" || args.Contains("--classic-luoyang") || args.Contains("--classic-fields")) return;
#if DEBUG
        if(args.Contains("--bake-maps"))
        {
            _recordApproach=[];
            _recordDitch=[];
            return;
        }
        if(args.Contains("--reference-maps")) return;
#endif
        if(!ResourceLoader.Exists(path)) return;
        var root=GD.Load<PackedScene>(path).Instantiate<Node2D>();
        bool west=FieldAtlas.IsWest(SceneFilePath) || IsNorthWestSceneVariant();
        if(root.GetMeta("west",false).AsBool()!=west) { root.Free(); return; }
        _staticMap=root;
    }

    private bool ShowStaticMap()
    {
        if(_staticMap is not {} root || _mapData==null || _groundLayer==null || _mapRoot==null || _objectLayer==null) return false;
        bool siege=ScenarioType==BattleScenarioType.SiegeAssault;
        bool luo=root.Name=="LuoyangPlain";
        if(siege && _ditch==null)
        {
            // Old campaigns saved before the moat conversion must show their original banks.
            if(!root.IsInsideTree()) root.Free();
            _staticMap=null;
            return false;
        }
        if(!root.IsInsideTree())
        {
            _fieldLayer?.Free();
            _luoLandscape?.Free();
            _fieldLayer=_luoLandscape=null;
            _mapRoot.AddChild(root);
            if(luo) _luoLandscape=root;
            else _fieldLayer=root;
            if(!siege && !luo)
            {
                int city=FieldAtlas.IdFromScene(SceneFilePath);
                _fieldArt=Fields.FirstOrDefault(f=>FieldAtlas.PathFor(f.City)==FieldAtlas.Original(SceneFilePath));
                if(city!=0 && BattleSurfaceLibrary.ForCity(city) is {} surface)
                    _fieldArt=new FieldArt(FieldAtlas.Key(city),city,surface.Key,surface.Track,surface.Crop,surface.Water);
            }
        }
        _groundLayer.Hide();
        _objectLayer.Hide();
        foreach(string name in new[]{"RiverObjectLayer","FarmObjectLayer","ForestEdgeObjectLayer","RiverEffectLayer"})
            _mapRoot.GetNodeOrNull<TileMapLayer>(name)?.Hide();
        var engineering=root.GetNode<TileMapLayer>("Engineering");
        engineering.Clear();
        foreach(var c in _mapData.Cells)
        {
            var g=c.Grid;
            if(OnDeck(g) || CrossingAt(g)!=null || (!luo || siege) && IsPermanentSpan(c)) continue;
            if(c.HasBridgeVisual || c.Structure is BattleStructureType.Trap or BattleStructureType.WoodenFence ||
                (luo?c.IsDefenseOutpost:c.Structure is BattleStructureType.RockBig or BattleStructureType.RockSmall))
                engineering.SetCell(g,_objectLayer.GetCellSourceId(g),_objectLayer.GetCellAtlasCoords(g),_objectLayer.GetCellAlternativeTile(g));
        }
        // Inherited artwork retains the source grid metadata. Live objects use tactical coordinates.
        bool westField=FieldAtlas.IsWest(SceneFilePath);
        Vector2I Tactical(Vector2I g)=>westField?new(g.Y,g.X):g;
        foreach(var child in root.GetChildren().OfType<Node2D>())
        {
            if(child.HasMeta("jetty")) child.Visible=WorkCell(Tactical(child.GetMeta("jetty").AsVector2I())).Terrain==BattleTerrainType.River;
            if(child.HasMeta("building") && child is Sprite2D house)
            {
                var grid=Tactical(child.GetMeta("building").AsVector2I());
                house.Hide();
                if(!_buildingDepthSpritesByGrid.TryGetValue(grid,out var live)) continue;
                live.Texture=house.Texture;
                live.Material=house.Material;
                live.Centered=house.Centered;
                live.Transform=root.Transform*house.Transform;
                live.Offset=house.Offset;
                live.RegionEnabled=house.RegionEnabled;
                live.RegionFilterClipEnabled=house.RegionFilterClipEnabled;
                live.RegionRect=house.RegionRect;
                live.TextureFilter=house.TextureFilter;
                live.Modulate=house.Modulate;
                live.FlipH=house.FlipH;
            }
        }
        if(root.GetNodeOrNull<Node2D>("Relief") is {} relief)
        foreach(var span in relief.GetChildren().OfType<Node2D>().Where(n=>n.HasMeta("span")))
        {
            var cells=span.GetMeta("span").AsVector2Array();
            span.Visible=cells.All(g=>IsPermanentSpan(WorkCell(Tactical((Vector2I)g))));
        }
        if(siege)
        {
            root.GetNodeOrNull<Node2D>("Changes")?.Free();
            var changes=new Node2D{Name="Changes"};
            root.AddChild(changes);
            _luoWall=LuoyangRampart.Create(_mapData,_groundLayer,LuoArt)!;
            var front=root.GetNode<Node2D>("Rampart");
            _luoWall.AttachFront(front);
            _luoWall.Transform=front.Transform;
            if(!luo) _luoWall.Region=BattleSurfaceLibrary.ForCity(MoatCity)!.Key;
            changes.AddChild(_luoWall);
            _luoWall.Bind(GetSiegeHeraldry);
            foreach(var sprite in _castleDepthSpritesByGrid.Values) sprite.Hide();
            AddDrawbridge(changes);
            DrawCrossings(changes);
        }
        return true;
    }
}
