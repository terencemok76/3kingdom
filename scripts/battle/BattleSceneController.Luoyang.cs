using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using static ThreeKingdom.Battle.BattlePresentationSettings;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private const string LuoArt = "res://assets/battle/cities/09_Luoyang/";
    private const string SharedWalls = "res://assets/battle/shared/walls/";
    private const string SharedBuildings = "res://assets/battle/shared/buildings/";
    private Node2D? _luoLandscape;
    private LuoyangRampart? _luoWall;

    // The campaign also uses this scene as a fallback for cities without a bespoke field.
    private bool UsesLuoyangArt() =>
        ((ScenarioType == BattleScenarioType.FieldBattle &&
          FieldAtlas.SceneCity(SceneFilePath) == 9) ||
         (ScenarioType == BattleScenarioType.SiegeAssault && UseEditorAuthoredLayout &&
          (FieldAtlas.IsCapital(SceneFilePath) || SceneFilePath is
              "res://scenes/battle/BattleScene.tscn" or "res://scenes/battle/BattleSceneNorthWest.tscn"))) &&
        (_activeCampaign == null || string.Equals(CampaignRuntimeContext.World?.GetCity(_activeCampaign.TargetCityId)?.NameEn.Trim(),
            "Luoyang", StringComparison.OrdinalIgnoreCase)) &&
        !OS.GetCmdlineUserArgs().Contains("--classic-luoyang");

    private void RefreshLuoyangLandscape()
    {
        if (_mapRoot == null || _mapData == null || _groundLayer == null || _objectLayer == null) return;
        if (ShowStaticMap()) return;
        if (ScenarioType==BattleScenarioType.FieldBattle)
        {
            if (OS.GetCmdlineUserArgs().Contains("--classic-fields")) return;
            if (RefreshRegionalField()) return;
        }
        if (!OS.GetCmdlineUserArgs().Contains("--classic-luoyang") && RefreshSiegeRegion()) return;
        if (!UsesLuoyangArt())
        {
            if (ScenarioType is BattleScenarioType.SiegeAssault or BattleScenarioType.MoatSiegeBattle &&
                !OS.GetCmdlineUserArgs().Contains("--classic-luoyang") &&
                LuoyangRampart.Create(_mapData,_groundLayer,SharedWalls) is { } shared)
            {
                _luoWall?.Free();
                _luoWall=shared;
                _mapRoot.AddChild(shared);
                shared.Bind(GetSiegeHeraldry);
                foreach(var sprite in _castleDepthSpritesByGrid.Values) sprite.Hide();
            }
            return;
        }
        var soil = GD.Load<Texture2D>(LuoArt + "soil.png");
        var atlas = GD.Load<Texture2D>(LuoArt + "settlements.png");
        var plain = GD.Load<Shader>(LuoArt + "plain.gdshader");
        var foliage = GD.Load<Shader>("res://assets/battle/shared/shaders/foliage.gdshader");
        if (soil == null || atlas == null || plain == null || foliage == null) return;
        bool siege = ScenarioType == BattleScenarioType.SiegeAssault;
        var wall = siege ? LuoyangRampart.Create(_mapData, _groundLayer, SharedWalls) : null;
        if (siege && wall == null) return;
        _luoLandscape?.Free();
        _luoWall = wall;
        var root = _luoLandscape = new Node2D { Name = "LuoyangPlain" };
        _mapRoot.AddChild(root);
        var works = FieldEngineeringLayer(root);
        var cutout = new ShaderMaterial { Shader = foliage };
        var shadow = new GradientTexture2D
        {
            Width = 96, Height = 48, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new(.5f,.5f), FillTo = new(1,.5f),
            Gradient = new Gradient { Colors = [new Color("251709a0"), new Color("25170900")] }
        };
        const int w = BattleMapData.Width, h = BattleMapData.Height;
        using var mask = Image.CreateEmpty(w,h,false,Image.Format.Rgba8);
        var extent = new Vector2((w+h)*CellWidth, (w+h)*CellHeight);
        var material = new ShaderMaterial { Shader = plain };
        material.SetShaderParameter("soil", soil);
        if (wall != null)
        {
            root.AddChild(wall);
            wall.Bind(GetSiegeHeraldry);
            material.SetShaderParameter("siege", true);
            material.SetShaderParameter("west", wall.West);
            material.SetShaderParameter("masonry", wall.Masonry);
            foreach (var sprite in _castleDepthSpritesByGrid.Values) sprite.Hide();
        }
        material.SetShaderParameter("dimensions", new Vector2(w,h));
        material.SetShaderParameter("cell", new Vector2(CellWidth,CellHeight));
        material.SetShaderParameter("extent", extent);
        root.AddChild(new ColorRect { Name = "LuoValley", Size = extent, Material = material,
            Position = _groundLayer.MapToLocal(new Vector2I(w/2,h/2))-extent/2,
            MouseFilter = Control.MouseFilterEnum.Ignore });

        void Paint(Vector2I grid, int index, float size, Vector2 shift = default, Sprite2D? building = null)
        {
            var sprite = building ?? new Sprite2D { ZIndex = 4 };
            if (building == null) root.AddChild(sprite);
            var frame = atlas.GetSize()/3;
            sprite.Texture = atlas;
            sprite.RegionEnabled = true;
            sprite.RegionFilterClipEnabled = true;
            sprite.RegionRect = new Rect2(new Vector2(index%3,index/3)*frame + Vector2.One*2, frame-Vector2.One*4);
            sprite.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
            sprite.Material = cutout;
            sprite.Centered = true;
            sprite.Offset = Vector2.Zero;
            sprite.Scale = Vector2.One * (size/frame.X);
            var foot = _groundLayer.MapToLocal(grid) + shift;
            sprite.Position = foot - new Vector2(0,size*(index is 3 or 4 or 5 or 8 ? .23f : .33f));
            root.AddChild(new Sprite2D { Texture = shadow, ZIndex = 2, Position = foot + new Vector2(size*.12f,0),
                Scale = new Vector2(size/83,size/102) });
        }

        for (int sum = 0; sum < w+h-1; sum++)
        for (int x = Math.Max(0,sum-h+1); x <= Math.Min(w-1,sum); x++)
        {
            int y = sum-x;
            var c = _mapData.GetCell(x,y);
            var grid = c.Grid;
            var terrain = c.Terrain;
            int variant = (x*37 + y*17 + x*y*5) % 19;
            float road = terrain == BattleTerrainType.Road ? 1 : c.Structure == BattleStructureType.Building ? .83f : 0;
            float water = terrain is BattleTerrainType.River or BattleTerrainType.Bridge or BattleTerrainType.Moat ? 1 :
                terrain == BattleTerrainType.Coast ? .46f : terrain == BattleTerrainType.Swamp ? .33f : 0;
            mask.SetPixel(x,y,new Color(road,water,terrain == BattleTerrainType.Farm ? 1 : 0,
                terrain is BattleTerrainType.Forest or BattleTerrainType.Mountain or BattleTerrainType.Hill ? 1 : 0));
            if (siege && (OnDeck(grid) || IsPermanentSpan(c) || CrossingAt(grid)!=null)) continue;
            if (c.HasBridgeVisual || c.IsDefenseOutpost || c.Structure is BattleStructureType.WoodenFence or BattleStructureType.Trap)
            {
                works.SetCell(grid,_objectLayer.GetCellSourceId(grid),_objectLayer.GetCellAtlasCoords(grid),
                    _objectLayer.GetCellAlternativeTile(grid));
                continue;
            }
            if (_buildingDepthSpritesByGrid.TryGetValue(grid,out var house))
                Paint(grid,!siege && y < 15 ? 4 : 3,y < 15 ? 145 : 128,building:house);
            else if (c.Structure == BattleStructureType.Tree) Paint(grid,!siege && y >= 10 ? 2 : variant%2,84+variant);
            else if (c.Structure is BattleStructureType.RockBig or BattleStructureType.RockSmall)
                Paint(grid,8,c.Structure == BattleStructureType.RockBig ? 98 : 65);
            else if (terrain == BattleTerrainType.Mountain && siege)
            {
                Paint(grid,7,142+variant*3,new(0,-variant*1.5f));
                if (variant%3 == 0) Paint(grid,variant%2,86,new(-28,-18));
                if (variant%4 == 1) Paint(grid,8,106,new(23,0));
            }
            else if (terrain == BattleTerrainType.Hill) Paint(grid,7,78+variant);
            else if (terrain == BattleTerrainType.Forest && c.ForestAtlasCoords.X >= 0) Paint(grid,variant%2,90+variant);
            else if (terrain == BattleTerrainType.Swamp) Paint(grid,variant%3 == 0 ? 8 : 2,46+variant*2);
        }
        material.SetShaderParameter("land",ImageTexture.CreateFromImage(mask));
        if (wall != null)
        {
            var bridges=new BattleLandscape { Position=_groundLayer.MapToLocal(new(12,12)),ZIndex=3 };
            AddDrawbridge(root);
            DrawCrossings(root);
            root.AddChild(bridges);
            bridges.Populate(BattleSurfaceLibrary.ForCity(9)!,(_,_)=>BattleTerrainType.Grass,BridgeSpans(_mapData));
            // Keep the urban backdrop beyond the playable boundary. No decorative
            // building occupies a free deployment or movement cell.
            var wards = GD.Load<Texture2D>(SharedBuildings+"wards.png");
            if (wards == null) return;
            var block = wards.GetSize()/2;
            int[] types = [1,2,0,3,0,1,2,3];
            for (int i=0;i<types.Length;i++)
            {
                int along = (wall.West ? 13 : 12) + (i < 4 ? i*3-15 : i*3-7);
                var pos = wall.West ? new Vector2I(-2,along) : new Vector2I(along,-2);
                int type = types[i];
                root.AddChild(new Sprite2D
                {
                    Texture = wards, RegionEnabled = true, RegionFilterClipEnabled = true,
                    TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                    RegionRect = new Rect2(new Vector2(type%2,type/2)*block+Vector2.One*4,block-Vector2.One*8),
                    Position = _groundLayer.MapToLocal(pos) + new Vector2(0,-12),
                    Scale = new Vector2(368,265)/block, Modulate = new Color("cabbac"), ZIndex = 1
                });
            }
            return;
        }
        // Paired earthen que mark the capital approach. Stay off the ford and the road.
        var ridge=new BattleLandscape { Position=_groundLayer.MapToLocal(new(12,12)),ZIndex=3 };
        root.AddChild(ridge);
        ridge.Populate(BattleSurfaceLibrary.ForCity(9)!,(x,y)=>_mapData.GetCell(x,y).Terrain==BattleTerrainType.Mountain
            ? BattleTerrainType.Mountain : BattleTerrainType.Grass,[]);
        PlaceFieldLandmark(root,new(6,14),1,100,new(-5,-4));
        PlaceFieldLandmark(root,new(18,14),1,92,new(0,-5));
        Paint(new(9,11),6,91,new(75,-19));
        Paint(new(15,11),6,91,new(-75,19));
        Paint(new(7,19),5,83,new(-66,13));
        Paint(new(17,20),5,83,new(68,12));
    }
}
