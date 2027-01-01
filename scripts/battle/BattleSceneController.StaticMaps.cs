using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private Node2D? _staticMap;
    // Reloads instantiate fresh nodes but can retain the same immutable scene
    // resource for the lifetime of this battle.
    private PackedScene? _regionalMapScene;
    private Sprite2D[]? _fieldAnnexes;
    private Node2D? EmbeddedField => ScenarioType == BattleScenarioType.FieldBattle ? EmbeddedArt : null;
    private Node2D? EmbeddedArt => (_mapRoot?.GetNodeOrNull<Node2D>("LuoyangPlain") ??
        _mapRoot?.GetNodeOrNull<Node2D>("RegionalField")) is {} art && art.Owner == this ? art : null;
    private List<Vector3>? _recordApproach,_recordDitch;
    private const string MapsFolder="res://scenes/battle/maps/";
    private string StaticMapPath()
    {
        if(ScenarioType==BattleScenarioType.FieldBattle)
        {
            return EmbeddedField == null ? "" : SceneFilePath;
        }
        if(!UsesCityDitch) return "";
        int id=MoatCity;
        if(id==9) return EmbeddedArt == null ? "" : SceneFilePath;
        int tier=GetSiegeHeraldry().Tier;
        return FieldAtlas.SiegeMap(id,tier,IsNorthWestSceneVariant());
    }

    private void SelectStaticMap()
    {
        _staticMap=null;
        var args=OS.GetCmdlineUserArgs();
        if(EmbeddedArt is {} art)
        {
            if(args.Contains("--classic-luoyang") || args.Contains("--classic-fields") ||
               (EmbeddedField == null && (!UsesCityDitch || MoatCity != 9)))
            {
                art.Free();
                _groundLayer!.Show();
                _objectLayer!.Show();
                return;
            }
            _staticMap=art;
            if (art.Name=="LuoyangPlain") _luoLandscape=art;
            else
            {
                _fieldLayer=art;
                int city=FieldAtlas.IdFromScene(SceneFilePath);
                _fieldArt=Fields.FirstOrDefault(f=>f.City==FieldAtlas.SceneCity(SceneFilePath));
                if(city!=0 && BattleSurfaceLibrary.ForCity(city) is {} surface)
                    _fieldArt=new FieldArt(FieldAtlas.Key(city),city,surface.Key,surface.Track,surface.Crop,surface.Water);
            }
            return;
        }
        var path=StaticMapPath();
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
        if(_regionalMapScene?.ResourcePath!=path)
            _regionalMapScene=GD.Load<PackedScene>(path);
        var root=_regionalMapScene.Instantiate<Node2D>();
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
            if(root == EmbeddedArt) _luoLandscape = null;
            root.Free();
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
        }
        _groundLayer.Hide();
        _objectLayer.Hide();
        foreach(string name in new[]{"RiverObjectLayer","FarmObjectLayer","ForestEdgeObjectLayer","RiverEffectLayer"})
            _mapRoot.GetNodeOrNull<TileMapLayer>(name)?.Hide();
        var engineering=root.GetNode<TileMapLayer>("Engineering");
        engineering.Clear();
        bool embedded = root == EmbeddedField;
        if (embedded && _battleDepthLayer != null)
        {
            // Use the authored sprites themselves. Loading a save clears the depth
            // entries, but the reparented sprites are still in BattleDepthLayer.
            _fieldAnnexes ??= root.GetChildren().OfType<Sprite2D>()
                .Where(s => s.HasMeta("annex_foot")).ToArray();
            foreach (var annex in _fieldAnnexes)
            {
                if (_battleDepthEntries.ContainsKey(annex)) continue;
                var foot = annex.Position + annex.GetMeta("annex_foot").AsVector2();
                RegisterBattleDepthEntry(annex, ToGroundGridKey(_groundLayer.LocalToMap(foot)),
                    BattleDepthRenderKind.BuildingVisual);
                if (annex.HasMeta("outpost"))
                    _battleDepthEntries[annex] = _battleDepthEntries[annex] with { LocalOrder = -1 };
            }
        }
        foreach(var c in _mapData.Cells)
        {
            var g=c.Grid;
            // Old mirrored Xiapi saves can still have a second northern crossing.
            bool oldCrossing = embedded && g.X == 5 && g.Y is 16 or 17 &&
                SceneFilePath == FieldAtlas.DrillPath(17,true);
            if(OnDeck(g) || CrossingAt(g)!=null || (!luo || siege) && IsPermanentSpan(c) && !oldCrossing) continue;
            if (embedded && (c.HasBridgeVisual || c.Structure == BattleStructureType.WoodenFence))
            {
                bool flip = c.HasBridgeVisual ? c.BridgeFlipHorizontally : c.WoodenFenceFlipHorizontally;
                engineering.SetCell(g,c.HasBridgeVisual ? 8 : 0,Vector2I.Zero,flip ? (int)TileSetAtlasSource.TransformFlipH : 0);
                continue;
            }
            if(!embedded && (c.HasBridgeVisual || c.Structure is BattleStructureType.Trap or BattleStructureType.WoodenFence ||
                (luo?c.IsDefenseOutpost:c.Structure is BattleStructureType.RockBig or BattleStructureType.RockSmall)))
                engineering.SetCell(g,_objectLayer.GetCellSourceId(g),_objectLayer.GetCellAtlasCoords(g),_objectLayer.GetCellAlternativeTile(g));
        }
        foreach(var child in root.GetChildren().OfType<Node2D>())
        {
            if(child.HasMeta("rock"))
                child.Visible=WorkCell(child.GetMeta("rock").AsVector2I()).Structure is BattleStructureType.RockBig or BattleStructureType.RockSmall;
            if(child.HasMeta("jetty")) child.Visible=WorkCell(child.GetMeta("jetty").AsVector2I()).Terrain==BattleTerrainType.River;
            if(child.HasMeta("building") && child is Sprite2D house)
            {
                var grid=child.GetMeta("building").AsVector2I();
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
            span.Visible=cells.All(g=>IsPermanentSpan(WorkCell((Vector2I)g)));
        }
        if(siege)
        {
            root.GetNodeOrNull<Node2D>("Changes")?.Free();
            var changes=new Node2D{Name="Changes"};
            root.AddChild(changes);
            _luoWall=LuoyangRampart.Create(_mapData,_groundLayer,SharedWalls)!;
            var front=root.GetNode<Node2D>("Rampart");
            _luoWall.AttachFront(front);
            _luoWall.FinishFront(front);
            _luoWall.Transform=front.Transform;
            if(!luo)
            {
                _luoWall.Region=BattleSurfaceLibrary.ForCity(MoatCity)!.Key;
                FinishRegionalStreets(root,_luoWall.West,GetSiegeHeraldry().Tier,_luoWall.Region);
            }
            changes.AddChild(_luoWall);
            _luoWall.Bind(GetSiegeHeraldry);
            foreach(var sprite in _castleDepthSpritesByGrid.Values) sprite.Hide();
            AddDrawbridge(changes);
            DrawCrossings(changes);
        }
        return true;
    }
}
