using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using static ThreeKingdom.Battle.BattleTerrainType;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private const string FieldArtPath="res://assets/battle/remake/regions/";
    private sealed record FieldArt(string Key,int City,string Palette,int Track,int Crop,string Water);
    private static readonly FieldArt[] Fields=
    [
        new("Hanzhong",29,"shu",2,1,"427878"),
        new("Ye",5,"plains",0,1,"587376"),
        new("Jinyang",4,"hebei",1,0,"5d747d"),
        new("Xiapi",17,"plains",3,0,"617a66"),
        new("Jianye",22,"wu",0,2,"2f7885"),
        new("Xiangyang",30,"jing",0,2,"3b717a"),
        new("Jiangling",31,"wu",3,2,"486d57")
    ];
    private FieldArt? _fieldArt;
    private Node2D? _fieldLayer;

    private TileMapLayer FieldEngineeringLayer(Node2D root)
    {
        _groundLayer!.Hide();
        _objectLayer!.Hide();
        foreach(string name in new[]{"RiverObjectLayer","FarmObjectLayer","ForestEdgeObjectLayer","RiverEffectLayer"})
            _mapRoot!.GetNodeOrNull<TileMapLayer>(name)?.Hide();
        var works=new TileMapLayer { Name="Engineering",TileSet=_objectLayer.TileSet,ZIndex=_objectLayer.ZIndex };
        root.AddChild(works);
        return works;
    }

    private static void SetFieldSprite(Sprite2D sprite,string atlas,int tile,float width)
    {
        var sheet=GD.Load<Texture2D>(FieldArtPath+atlas+".png");
        var size=sheet.GetSize()*.5f;
        sprite.Texture=sheet;
        sprite.RegionEnabled=true;
        sprite.RegionFilterClipEnabled=true;
        sprite.RegionRect=new Rect2(new Vector2(tile%2,tile/2)*size,size);
        sprite.TextureFilter=TextureFilterEnum.LinearWithMipmaps;
        sprite.Centered=true;
        sprite.Offset=new Vector2(0,-size.Y*.25f);
        sprite.Scale=Vector2.One*(width/size.X);
    }

    private void PlaceFieldLandmark(Node2D root,Vector2I grid,int tile,float width,Vector2 shift)
    {
        // A jetty must give way when engineers build on its water cell.
        if(tile==1 && _mapData!.GetCell(grid.X,grid.Y).Terrain!=River) return;
        var prop=new Sprite2D { Position=_groundLayer!.MapToLocal(grid)+shift,ZIndex=3 };
        if(tile==1) prop.SetMeta("jetty",grid);
        SetFieldSprite(prop,"landmarks",tile,width);
        if(tile==1) prop.Offset=Vector2.Zero;
        root.AddChild(prop);
    }

    private bool RefreshRegionalField()
    {
        var art=Fields.FirstOrDefault(f=>FieldAtlas.Original(SceneFilePath)==FieldAtlas.PathFor(f.City));
        int city=FieldAtlas.IdFromScene(SceneFilePath);
        if(city!=0 && BattleSurfaceLibrary.ForCity(city) is {} surface)
            art=new FieldArt(FieldAtlas.Key(city),city,surface.Key,surface.Track,surface.Crop,surface.Water);
        if(art==null || (_activeCampaign!=null && _activeCampaign.TargetCityId!=art.City)) return false;
        _fieldArt=art;
        DrawRegionalTerrain(art,city);
        return true;
    }

    private Node2D DrawRegionalTerrain(FieldArt art,int city)
    {
        var map=_mapData!;
        var ground=_groundLayer!;
        var layer=_objectLayer!;
        _fieldLayer?.Free();
        var root=_fieldLayer=new Node2D { Name=art.Key=="Siege"?"RegionalSiege":"RegionalField" };
        _mapRoot!.AddChild(root);
        var works=FieldEngineeringLayer(root);
        var center=ground.MapToLocal(new(12,12));
        var region=BattleSurfaceLibrary.Regions.Single(r=>r.Key==art.Palette)
            with { Track=art.Track,Crop=art.Crop,Water=art.Water };
        var marks=BridgeSpans(map);
        foreach(var c in map.Cells)
        {
            var g=c.Grid;
            if(OnDeck(g) || IsPermanentSpan(c) || CrossingAt(g)!=null) continue;
            if(c.HasBridgeVisual || c.Structure is BattleStructureType.Trap or BattleStructureType.WoodenFence
                or BattleStructureType.RockBig or BattleStructureType.RockSmall)
                works.SetCell(g,layer.GetCellSourceId(g),layer.GetCellAtlasCoords(g),layer.GetCellAlternativeTile(g));
            else if(c.IsDefenseOutpost)
            {
                // The existing flag host remains in the depth layer for capture and reload.
                bool store=art.Key=="Ye" || (art.Key=="Jianye" && g.X==16) ||
                    (city is 6 or 11 or 21 or 36 && g.X is >=10 and <=17);
                PlaceFieldLandmark(root,g,store?2:3,store?134:148,Vector2.Zero);
            }
            else if(_buildingDepthSpritesByGrid.TryGetValue(g,out var house))
            {
                // Reuse the depth-sorted building, including its tactical grid anchor.
                house.Position=ground.MapToLocal(g);
                switch(art.Key)
                {
                    case "Ye":
                    case "Xiapi" when g.X==13:
                    case "Hanzhong" when g.Y>15:
                        SetFieldSprite(house,"landmarks",0,108); break;
                    case "Jiangling" when g.Y==2:
                        SetFieldSprite(house,"landmarks",2,136); break;
                    default:
                        SetFieldSprite(house,"sites",art.Palette is "wu" or "jing" or "south" || art.Key=="Xiapi"?1:0,113);
                        break;
                }
            }
        }
        var extent=new Vector2(BattleMapData.Width*2*BattlePresentationSettings.CellWidth,
            BattleMapData.Height*2*BattlePresentationSettings.CellHeight);
        root.AddChild(new ColorRect { Name="Land",Size=extent,Position=center-extent*.5f,
            MouseFilter=Control.MouseFilterEnum.Ignore,
            Material=BattleSurfaceLibrary.Create(region,(x,y)=>map.GetCell(x,y).Terrain,marks,field:true,
                dryDitch:_ditch is { IsDry:true }) });
        var relief=new BattleLandscape { Name="Relief",Position=center,ZIndex=3 };
        root.AddChild(relief);
        relief.Populate(region,(x,y)=>
        {
            var c=map.GetCell(x,y);
            if(c.Structure==BattleStructureType.Tree) return Forest;
            return c.Structure==BattleStructureType.None ? c.Terrain : Grass;
        },marks,field:true);
        switch(art.Key)
        {
            case "City19": case "City39": case "City48":
                PlaceFieldLandmark(root,new(21,8),1,118,Vector2.Zero); break;
            case "City25": case "City33": case "City37":
                PlaceFieldLandmark(root,new(2,8),1,118,Vector2.Zero); break;
            case "Jianye":
                PlaceFieldLandmark(root,new(1,7),1,144,new(6,0));
                PlaceFieldLandmark(root,new(1,15),1,118,Vector2.Zero); break;
            case "Xiangyang":
                PlaceFieldLandmark(root,new(6,11),1,123,Vector2.Zero);
                PlaceFieldLandmark(root,new(19,11),1,118,Vector2.Zero); break;
            case "Xiapi":
                PlaceFieldLandmark(root,new(8,8),1,111,Vector2.Zero); break;
        }
        return root;
    }

    private static bool IsPermanentSpan(BattleCellData c) =>
        c.HasBridgeVisual && !c.IsWoodenBridge && !c.IsBridgeUnderConstruction;

    private LandscapeMark[] BridgeSpans(BattleMapData map)
    {
        var spans=new List<LandscapeMark>();
        foreach(var c in map.Cells)
        {
            if(OnDeck(c.Grid) || !IsPermanentSpan(c)) continue;
            var step=c.BridgeFlipHorizontally ? Vector2I.Right : Vector2I.Down;
            bool SameBridge(Vector2I grid)
            {
                if(!IsWithinMap(grid)) return false;
                var part=map.GetCell(grid.X,grid.Y);
                return IsPermanentSpan(part) && part.BridgeFlipHorizontally==c.BridgeFlipHorizontally;
            }
            if(SameBridge(c.Grid-step)) continue;
            int length=1;
            while(SameBridge(c.Grid+step*length)) length++;
            spans.Add(new(LandscapeSite.Bridge,c.Grid,length,!c.BridgeFlipHorizontally));
        }
        return spans.ToArray();
    }
}
