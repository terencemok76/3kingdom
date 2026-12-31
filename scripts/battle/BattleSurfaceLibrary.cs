using Godot;
using System;
using System.Linq;
using static ThreeKingdom.Battle.BattleTerrainType;

namespace ThreeKingdom.Battle;

internal sealed record BattleSurface(string Key, int Ground, int Track, int Crop, string Water, int[] Cities);

internal static class BattleSurfaceLibrary
{
    // Ground 0..3 and 4..7 refer to the northern and southern atlases respectively.
    internal static readonly BattleSurface[] Regions =
    [
        new("plains", 0, 0, 0, "527a73", [7,8,9,11,12,13,14,15,16,17,18,20]),
        new("hebei", 1, 0, 1, "597e87", [1,2,3,4,5,6]),
        new("west", 2, 1, 0, "887555", [26,27,43]),
        new("pass", 3, 1, 1, "617f79", [10]),
        new("jing", 4, 3, 2, "38605b", [19,30,31,32,33,34,35]),
        new("wu", 5, 0, 2, "347e83", [21,22,23,24,25]),
        new("shu", 6, 2, 1, "3e6963", [28,29,36,37,42,44,45]),
        new("south", 7, 3, 3, "396550", [38,39,40,41,46,47,48])
    ];

    internal static BattleSurface? ForCity(int id) => Regions.FirstOrDefault(r => r.Cities.Contains(id));

    // Attach to the map's full projected rectangle, centred on cell (12,12).
    // Structures, bridges and tactical markers stay on their own layers.
    internal static ShaderMaterial Create(BattleSurface region, Func<int,int,BattleTerrainType> terrain,
        LandscapeMark[]? marks=null, bool field=false, bool dryDitch=false)
    {
        const string path = "res://assets/battle/remake/regions/";
        const int w = BattleMapData.Width, h = BattleMapData.Height;
        using var mask = Image.CreateEmpty(w,h,false,Image.Format.Rgba8);
        for (int y=0; y<h; y++)
        for (int x=0; x<w; x++)
            mask.SetPixel(x,y,terrain(x,y) switch
            {
                Road or Courtyard or WallWalk => new Color(1,0,0,0),
                Coast when field => new Color(0,1,0,1),
                Moat when dryDitch => new Color(0,1,1,0),
                Moat or River or Coast or Bridge => new Color(0,1,0,0),
                Swamp => new Color(0,.46f,0,.45f),
                Farm => new Color(0,0,1,0),
                Hill when field => new Color(0,0,.25f,1),
                Hill or Mountain or Forest => new Color(0,0,0,1),
                _ => new Color(0,0,0,0)
            });
        if (marks != null)
        foreach(var mark in marks.Where(m=>m.Site==LandscapeSite.Ford))
        for(int i=0;i<mark.Span;i++)
        {
            var cell=mark.Cell+(mark.AlongY?Vector2I.Down:Vector2I.Right)*i;
            mask.SetPixel(cell.X,cell.Y,new Color(0,1,0,1));
        }
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(path+"surface.gdshader") };
        material.SetShaderParameter("land", GD.Load<Texture2D>(path+(region.Ground < 4 ? "north" : "south")+".png"));
        material.SetShaderParameter("trail", GD.Load<Texture2D>(path+"track.png"));
        material.SetShaderParameter("field", GD.Load<Texture2D>(path+"crop.png"));
        material.SetShaderParameter("tiles", new Vector3(region.Ground % 4,region.Track,region.Crop));
        material.SetShaderParameter("water", new Color(region.Water));
        material.SetShaderParameter("landscape",marks!=null);
        material.SetShaderParameter("battlefield",field);
        if(field)
        {
            material.SetShaderParameter("marsh",GD.Load<Texture2D>(path+"south.png"));
            material.SetShaderParameter("upland",GD.Load<Texture2D>(path+"north.png"));
            material.SetShaderParameter("valley",region.Key is "jing" or "shu");
        }
        material.SetShaderParameter("layout_mask", ImageTexture.CreateFromImage(mask));
        material.SetShaderParameter("size_cells", new Vector2(w,h));
        return material;
    }

    // Keep crossings at the same coordinates for comparisons across regions.
    internal static LandscapeMark[] Landmarks(BattleSurface region)
    {
        int span=RiverWidth(region);
        return [
            new(LandscapeSite.Village,new(9,14)),
            new(LandscapeSite.Camp,new(15,10)),
            new(LandscapeSite.Beacon,new(10,10)),
            new(LandscapeSite.Bridge,new(12,12),span),
            new(LandscapeSite.Ford,new(12,16),span)
        ];
    }

    private static int RiverWidth(BattleSurface region) => region.Key is "west" or "hebei" or "shu" ? 1 : 2;

    internal static BattleTerrainType LandscapeSample(BattleSurface region,int x,int y)
    {
        int u=x-12,v=y-12;
        bool wet=region.Key is "jing" or "wu" or "south";
        bool rugged=region.Key is "shu" or "pass" or "west";
        int bend=v<=-4 ? -1 : v>=6 ? 1 : 0;
        if(u>=bend && u<bend+RiverWidth(region) || (v==-4 && u==0) || (v==6 && u==0))
            return v==0 ? Bridge : River;
        if(v==0 || (v==4 && u is >=-4 and <=3) || (u==-4 && v is >=1 and <=4)
            || (u==3 && v is >=-2 and <=4) || (u==-2 && v is >=-2 and <0)) return Road;
        if(u==-3 && v==2) return Plain;
        // Keep the downslope verge clear so tall foreground crowns do not cover the road.
        if(u>=5 && v is 1 or 2) return Grass;
        if((v<=-4 && u>=2 && (rugged || (u+v<=1 && u+v>=-2 && u>=4))) || (u<=-3 && v<=-2 && (rugged||v<=-3)) ||
            (rugged && u>=6 && v<=-2 && u+v<=5)) return Mountain;
        if((u<=-5 && v>=1 && (wet||rugged||u+v>=-3)) || (u>=5 && v>=3 && (region.Key!="west"||u%3==0)) ||
            (v<=-2 && u<=-3) || (wet && v<=-2 && u>=2 && u!=3)) return Forest;
        if(region.Key=="jing" && (u==-1||u==2)) return Swamp;
        if(region.Key is "plains" or "wu" or "south" && (v>0||u< -4)) return Farm;
        return Grass;
    }

    internal static BattleTerrainType Sample(BattleSurface region,int x,int y)
    {
        int u=x-12, v=y-12;
        static int Bend(int n) => Math.Sign(n)*Math.Clamp(Math.Abs(n)-3,0,2);
        int bend = Bend(u);
        // Join both ends of each turn so the road never meets only at a corner.
        if (region.Key is "hebei" or "west" or "shu" or "south" && v==Bend(u-Math.Sign(u))) return Road;
        return region.Key switch
        {
            "plains" => v==0 || u==4 ? Road : Math.Abs(v)<=5 && u<4 ? Farm : Grass,
            "hebei" => v==bend ? Road : u>5 ? Farm : v>4 ? Hill : Grass,
            "west" => v==bend ? Road : Math.Abs(v-bend)>2 ? Hill : Plain,
            "pass" => v<=-3+bend ? River : v==0 ? Road : v>=2+bend ? Mountain : Plain,
            "jing" => v==0 ? Road : v>=4+bend || u>=5 ? River : v<=-2 || u< -4 ? Swamp : Grass,
            "wu" => v==0 || u==4 ? Road : v==3 || v==4 || u== -4 ? River : u> -4 && v<3 ? Farm : Grass,
            "shu" => v==bend ? Road : Math.Abs(v-bend)>1 ? Mountain : Grass,
            _ => v==bend ? Road : u>4 && v<0 ? Farm : Math.Abs(v-bend)>2 ? Forest : Grass
        };
    }
}
