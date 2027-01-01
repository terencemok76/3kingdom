using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using static ThreeKingdom.Battle.BattleTerrainType;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private int _drillCity;
    private int _drillTier;
    private SiegeHeraldry? _drillArms;
    private int SiegeCity => _activeCampaign?.TargetCityId ?? _drillCity;
    private bool HasRegionalSiege => ScenarioType==BattleScenarioType.SiegeAssault && UseEditorAuthoredLayout &&
        SiegeCity is >=1 and <=48 and not 9 && (IsNorthWestSceneVariant() || IsNorthEastSceneVariant());

    // Coordinates are measured along the wall and out from the city, before rotation.
    private readonly record struct Strip(BattleTerrainType Terrain,int U,int V,int EndU,int EndV);
    private static Strip[] Approaches(int id) => id switch
    {
        1 => [new(Hill,2,10,8,14), new(Forest,15,15,22,11)], // 薊
        2 => [new(Swamp,1,12,7,16), new(Hill,17,10,23,13)], // 襄平
        3 => [new(Mountain,0,10,3,12), new(Hill,4,12,8,15), new(Forest,16,11,21,15)], // 北平
        4 => [new(Mountain,1,11,5,14), new(Mountain,23,10,20,15), new(Hill,18,13,22,16)], // 晉陽
        5 => [new(Farm,2,10,8,15), new(Swamp,16,11,22,11), new(Farm,17,14,21,16)], // 鄴
        6 => [new(Farm,3,15,8,11), new(Farm,16,10,21,14), new(Swamp,23,12,23,16)], // 南皮
        7 => [new(Swamp,2,11,7,12), new(Farm,5,15,9,15), new(Farm,15,14,22,11)], // 平原
        8 => [new(Hill,1,10,7,13), new(Farm,6,14,9,16), new(Forest,16,14,22,10)], // 北海
        // 9 uses the original Luoyang gates.
        10 => [new(Mountain,1,10,6,13), new(Hill,4,14,8,15), new(Swamp,16,14,23,12)], // 長安
        11 => [new(Farm,2,12,9,12), new(Farm,5,15,8,15), new(Farm,15,10,20,15)], // 許昌
        12 => [new(Forest,1,11,8,13), new(Forest,16,13,22,10), new(Farm,17,16,22,15)], // 陳留
        13 => [new(Swamp,2,10,8,11), new(Forest,3,14,8,16), new(Swamp,17,15,23,12)], // 濮陽
        14 => [new(Forest,3,11,7,14), new(Farm,6,16,9,15), new(Farm,16,12,22,15)], // 譙
        15 => [new(River,0,12,5,13), new(Swamp,5,14,8,15), new(Forest,16,11,21,14)], // 汝南
        16 => [new(Swamp,1,14,8,12), new(Forest,16,15,22,12), new(Hill,17,11,20,10)], // 宛城
        17 => [new(River,0,10,6,11), new(Swamp,5,13,9,13), new(Swamp,16,11,23,14)], // 下邳
        18 => [new(Farm,3,12,8,16), new(Hill,17,11,22,15), new(Forest,21,11,23,10)], // 徐州
        19 => [new(Forest,2,11,7,15), new(River,24,10,20,16), new(Swamp,17,12,19,15)], // 江夏
        20 => [new(Swamp,2,12,9,14), new(Farm,16,10,22,10), new(Swamp,17,15,23,13)], // 壽春
        21 => [new(Farm,1,10,7,14), new(Forest,16,14,19,11), new(Hill,20,11,23,15)], // 廬江
        22 => [new(River,0,10,2,16), new(Hill,4,11,8,12), new(Forest,16,11,22,16)], // 建業
        23 => [new(Farm,2,13,8,15), new(Swamp,4,10,9,10), new(River,24,12,17,12)], // 吳
        24 => [new(Mountain,1,11,6,14), new(Forest,17,10,22,15), new(Swamp,15,15,19,15)], // 會稽
        25 => [new(River,0,11,5,15), new(Forest,6,11,8,14), new(Hill,17,10,22,13)], // 柴桑
        26 => [new(Hill,2,10,8,15), new(Mountain,20,10,23,14), new(Hill,16,15,20,12)], // 天水
        27 => [new(Hill,1,13,6,10), new(Hill,19,16,23,10), new(Mountain,0,15,2,16)], // 西涼
        28 => [new(Mountain,0,11,5,16), new(Forest,6,10,8,14), new(Mountain,18,10,23,13)], // 武都
        29 => [new(Mountain,0,13,6,10), new(Hill,6,12,8,16), new(Forest,17,14,22,11)], // 漢中
        30 => [new(Swamp,2,14,8,11), new(River,24,10,19,13), new(Hill,16,15,19,14)], // 襄陽
        31 => [new(Swamp,2,11,8,14), new(Farm,16,14,21,11), new(Swamp,17,16,23,16)], // 江陵
        32 => [new(Forest,1,10,7,15), new(Swamp,16,11,23,13), new(Forest,17,14,21,16)], // 武陵
        33 => [new(River,0,11,2,16), new(Farm,5,15,8,12), new(Hill,16,14,22,10)], // 長沙
        34 => [new(Swamp,1,10,7,14), new(Farm,6,15,9,16), new(River,24,14,18,12)], // 零陵
        35 => [new(Mountain,1,11,4,15), new(Forest,5,12,9,15), new(Hill,17,10,22,15)], // 桂陽
        36 => [new(Farm,2,10,8,14), new(Swamp,3,15,9,16), new(Farm,16,12,22,12)], // 成都
        37 => [new(River,0,10,3,16), new(River,3,13,7,11), new(Hill,16,12,21,15)], // 江州
        38 => [new(Hill,2,10,8,14), new(Forest,4,16,9,15), new(Mountain,19,11,23,14)], // 雲南
        39 => [new(Forest,2,10,7,15), new(River,24,11,21,16), new(Swamp,16,14,20,13)], // 南海
        40 => [new(River,0,12,6,14), new(Swamp,5,12,9,11), new(Forest,16,11,21,15)], // 交趾
        41 => [new(River,0,10,1,16), new(Forest,4,11,8,14), new(Hill,17,15,22,11)], // 北夷城
        42 => [new(Mountain,0,12,7,11), new(Mountain,17,15,24,13), new(Forest,16,10,20,11)], // 梓潼
        43 => [new(Mountain,0,14,6,11), new(Hill,6,14,9,15), new(Farm,16,14,22,11)], // 安定
        44 => [new(Mountain,0,10,6,15), new(River,24,11,18,14), new(Hill,16,10,20,11)], // 永安
        45 => [new(River,0,11,5,12), new(Mountain,19,15,23,10), new(Forest,6,12,8,15)], // 上庸
        46 => [new(Forest,1,10,8,14), new(Mountain,18,10,21,15), new(Forest,15,15,18,14)], // 建寧
        47 => [new(Forest,1,14,8,10), new(Forest,16,11,22,16), new(Mountain,20,10,24,11)], // 山越
        48 => [new(Mountain,0,10,4,15), new(Forest,5,11,8,15), new(River,24,10,21,16)], // 南夷城
        _ => []
    };

    private void PrepareSiegeRegion()
    {
        if(!HasRegionalSiege) return;
        bool west=IsNorthWestSceneVariant();
        var map=_mapData!;
        int tier=GetSiegeHeraldry().Tier;
        BattleCellData At(int u,int v) => west ? map.GetCell(v,u) : map.GetCell(u,v);
        void Paint(int u,int v,BattleTerrainType terrain)
        {
            var c=At(u,v);
            if(c.Structure!=BattleStructureType.None || c.DeploymentZone!=BattleDeploymentZone.None ||
                c.HasBridgeVisual || map.ScenarioDefinition.UnitSpawnGrids.Values.Contains(c.Grid)) return;
            _recordApproach?.Add(new Vector3I(u,v,(int)terrain));
            c.Terrain=terrain;
            c.BlocksMovement=terrain is River or Mountain;
            c.GroundAtlasCoords=terrain switch { Road=>new(1,0),River=>new(6,0),Courtyard=>new(2,0),_=>new(0,0) };
            Vector2I tile=new((u+v*3)%4,0),none=new(-1,-1);
            c.ForestAtlasSourceId=terrain==Forest?2:-1;
            c.ForestAtlasCoords=terrain==Forest?tile:none;
            c.HillAtlasCoords=terrain==Hill?tile:none;
            c.MountainAtlasCoords=terrain==Mountain?tile:none;
            c.SwampAtlasCoords=terrain==Swamp?tile:none;
            c.FarmAtlasCoords=terrain==Farm?tile:none;
        }

        if(_staticMap!=null)
        {
            foreach(var p in _staticMap.GetMeta("approach").AsVector3Array()) Paint((int)p.X,(int)p.Y,(BattleTerrainType)(int)p.Z);
            return;
        }
        // Preserve the two rows below the wall, deployment, stairways and central engine lane.
        for(int u=0;u<25;u++)
        {
            for(int v=0;v<6;v++)
            {
                bool street=Math.Abs(u-12)<=1 || v==4 || (tier>=2 && u is 5 or 19);
                Paint(u,v,street?Road:Math.Abs(u-12)<=4+2*tier?Courtyard:Grass);
            }
            for(int v=10;v<=16;v++)
                if(u is <10 or >14) Paint(u,v,Grass);
        }
        foreach(var strip in Approaches(SiegeCity))
        {
            int length=Math.Max(Math.Abs(strip.EndU-strip.U),Math.Abs(strip.EndV-strip.V));
            for(int i=0;i<=length;i++)
            {
                int x=strip.U+Mathf.RoundToInt((strip.EndU-strip.U)*i/(float)length);
                int y=strip.V+Mathf.RoundToInt((strip.EndV-strip.V)*i/(float)length);
                for(int du=-1;du<=1;du++)
                for(int dv=-1;dv<=1;dv++)
                    if(x+du is >=0 and <25 and (<10 or >14) && y+dv is >=10 and <=16)
                        Paint(x+du,y+dv,strip.Terrain);
            }
        }
        // The service roads lead to the flanks, without bridging a river or cutting a cliff.
        foreach(int side in new[]{-1,1})
        {
            int flank=12+side*(7-tier);
            int turn=13+(SiegeCity+(side>0?2:0))%4;
            for(int u=12;u!=flank;u+=side) Paint(u,9,Road);
            for(int v=9;v<=turn;v++)
            {
                if(At(flank,v).Terrain is River or Mountain) break;
                Paint(flank,v,Road);
                if(v!=turn) continue;
                for(int u=flank;u!=12;u-=side)
                {
                    if(At(u,v).Terrain is River or Mountain) break;
                    Paint(u,v,Road);
                }
            }
        }
    }

    private void FinishRegionalStreets(Node2D root,bool west,int tier,string region)
    {
        if(root.HasMeta("regional_streets")) return;
        var land=root.GetNode<ColorRect>("Land");
        // Never mutate the material shared by cached scenes or another battle.
        var surface=(ShaderMaterial)land.Material.Duplicate();
        land.Material=surface;
        surface.SetShaderParameter("streets",GD.Load<Texture2D>("res://assets/battle/shared/terrain/streets-n.png"));
        surface.SetShaderParameter("town_tier",tier);
        var (localTile,tint)=region switch {
            "hebei"=>(0,"d1cfca"), "west"=>(1,"efc491"), "pass"=>(1,"dfc4a4"),
            "jing"=>(2,"b7ccbd"), "wu"=>(2,"c2d5da"),
            "shu"=>(3,"c4c5a1"), "south"=>(3,"b9ca9f"), _=>(0,"dfd3be")
        };
        var local=GD.Load<Texture2D>("res://assets/battle/regions/quarters.png");
        var homes=GD.Load<Texture2D>(SharedBuildings+"wards-n.png");
        var courts=GD.Load<Texture2D>(SharedBuildings+"district-n.png");
        var paint=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/battle/shared/shaders/foliage.gdshader") };
        void Place(Sprite2D house,Texture2D atlas,int tile,bool rear)
        {
            var size=atlas.GetSize()/2;
            house.Texture=atlas;
            house.Material=paint;
            house.RegionEnabled=house.RegionFilterClipEnabled=true;
            house.TextureFilter=TextureFilterEnum.LinearWithMipmaps;
            house.RegionRect=new Rect2(new Vector2(tile%2,tile/2)*size+Vector2.One*5,size-Vector2.One*10);
            house.Scale=new Vector2(272+13*tier,187+10*tier)/size;
            house.Modulate=new Color(tint).Darkened(rear ? .19f : 0);
            house.ZIndex=1;
        }
        var row=root.GetChildren().OfType<Sprite2D>().Where(s=>s.Name.ToString().StartsWith("wards")).ToArray();
        for(int i=0;i<row.Length;i++)
        {
            int pair=i/2;
            bool native=(i+pair+SiegeCity)%2==0;
            Place(row[i],native?local:homes,native?localTile:(SiegeCity+pair)%4,false);
        }
        // A second street behind the walls of larger settlements. Leave the
        // gate axis clear and keep all building footprints beyond deployment.
        for(int i=0;i<2*(tier-1);i++)
        {
            int along=12+(i%2==0?-1:1)*(3+3*(i/2));
            var grid=west ? new Vector2I(-5,along) : new Vector2I(along,-5);
            var house=new Sprite2D {Name="District"+i,Position=_groundLayer!.MapToLocal(grid)};
            Place(house,courts,(i+SiegeCity)%4,true);
            root.AddChild(house);
            root.MoveChild(house,row[0].GetIndex());
        }
        root.SetMeta("regional_streets",true);
    }

    private bool RefreshSiegeRegion()
    {
        if(!HasRegionalSiege || BattleSurfaceLibrary.ForCity(SiegeCity) is not {} surface ||
            LuoyangRampart.Create(_mapData!,_groundLayer!,SharedWalls) is not {} wall) return false;
        var art=new FieldArt("Siege",SiegeCity,surface.Key,surface.Track,surface.Crop,surface.Water);
        var root=DrawRegionalTerrain(art,SiegeCity);
        AddDrawbridge(root);
        DrawCrossings(root);
        var paving=(ShaderMaterial)root.GetNode<ColorRect>("Land").Material;
        paving.SetShaderParameter("urban",true);
        paving.SetShaderParameter("west",wall.West);
        paving.SetShaderParameter("masonry",wall.Masonry);
        _luoWall=wall;
        wall.Region=surface.Key;
        root.AddChild(wall);
        wall.Bind(GetSiegeHeraldry);
        foreach(var sprite in _castleDepthSpritesByGrid.Values) sprite.Hide();
        int tier=wall.Arms.Tier;
        var wards=GD.Load<Texture2D>(SharedBuildings+"wards.png");
        var block=wards.GetSize()/2;
        for(int i=0;i<2+tier*2;i++)
        {
            int along=12+(i%2==0?-1:1)*(3+i/2*3);
            int tile=tier<2?i%2:(i+SiegeCity)%4;
            var pos=wall.West?new Vector2I(-2,along):new Vector2I(along,-2);
            root.AddChild(new Sprite2D {
                Texture=wards, RegionEnabled=true, RegionFilterClipEnabled=true,
                RegionRect=new Rect2(new Vector2(tile%2,tile/2)*block+Vector2.One*4,block-Vector2.One*8),
                TextureFilter=TextureFilterEnum.LinearWithMipmaps, Position=_groundLayer!.MapToLocal(pos),
                Scale=new Vector2(292+18*tier,188+19*tier)/block, Modulate=new Color("cabbac"), ZIndex=1
            });
        }
        return true;
    }
}
