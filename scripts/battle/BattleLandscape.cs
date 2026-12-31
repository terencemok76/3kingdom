using Godot;
using System;
using System.Collections.Generic;
using static ThreeKingdom.Battle.BattleTerrainType;

namespace ThreeKingdom.Battle;

// Visual features are independent of AI, occupancy and bridge durability.
internal enum LandscapeSite { Village, Camp, Beacon, Ford, Bridge }
internal readonly record struct LandscapeMark(LandscapeSite Site, Vector2I Cell, int Span=1, bool AlongY=false);

internal partial class BattleLandscape : BattleCanvas
{
    private const string PathRoot="res://assets/battle/remake/regions/";
    private readonly List<LandscapeMark> _crossings=[];
    private static Vector2 Project(Vector2I cell) => new(
        (cell.X-cell.Y)*BattlePresentationSettings.CellWidth*.5f,
        (cell.X+cell.Y-24)*BattlePresentationSettings.CellHeight*.5f);

    internal void Populate(BattleSurface region, Func<int,int,BattleTerrainType> terrain, IEnumerable<LandscapeMark> marks,
        bool field=false)
    {
        YSortEnabled=true;
        TextureFilter=TextureFilterEnum.LinearWithMipmaps;
        var forest=GD.Load<Texture2D>(PathRoot+"groves.png");
        var ridges=GD.Load<Texture2D>(PathRoot+"peaks.png");
        var sites=GD.Load<Texture2D>(PathRoot+"sites.png");
        int trees=region.Key switch { "west" or "pass"=>1, "shu"=>2, "jing" or "wu" or "south"=>3, _=>0 };
        int peak=region.Key switch { "west"=>1, "pass"=>2, "shu" or "south"=>3, _=>0 };
        void Place(Texture2D sheet,int tile,Vector2 pos,float width,bool flip=false)
        {
            var size=sheet.GetSize()*.5f;
            var sprite=new Sprite2D { Texture=sheet,RegionEnabled=true,RegionFilterClipEnabled=true,
                RegionRect=new Rect2(new Vector2(tile%2,tile/2)*size,size),Position=pos,
                Offset=new Vector2(0,-size.Y*.29f),Scale=Vector2.One*(width/size.X),FlipH=flip };
            AddChild(sprite);
        }
        for(int y=0;y<BattleMapData.Height;y++)
        for(int x=0;x<BattleMapData.Width;x++)
        {
            var pos=Project(new(x,y));
            int seed=(x*37+y*13+x*y*7)%31;
            switch(terrain(x,y))
            {
                case Forest:
                    int grove=seed<7 ? trees switch { 0=>1, 1=>0, 2=>3, _=>2 } : trees;
                    Place(forest,grove,pos+new Vector2(seed-15,seed%17-6),field?73+seed:89+seed*1.6f,seed%2==0);
                    break;
                case Hill when field:
                    if(seed%4!=0) break;
                    Place(ridges,0,pos+new Vector2(seed-15,10),91+seed,seed%3==0);
                    var hill=GetChild<Sprite2D>(-1);
                    hill.Scale*=new Vector2(1,.64f);
                    hill.Modulate=new Color("d3d9b5c4");
                    break;
                case Mountain:
                    bool Connected(int a,int b) => a>=0 && b>=0 && a<BattleMapData.Width && b<BattleMapData.Height && terrain(a,b)==Mountain;
                    bool alongX=Connected(x+1,y)||Connected(x-1,y);
                    bool alongY=Connected(x,y+1)||Connected(x,y-1);
                    int rock=seed<8 ? peak switch { 0=>3, 1=>0, 2=>1, _=>2 } : peak;
                    Place(ridges,rock,pos+new Vector2(seed-15,seed%17-8),(alongX||alongY?128:102)+seed*2,
                        alongX && (!alongY||seed%2==0));
                    if(seed%4==0) Place(forest,trees,pos+new Vector2(22,12),68+seed,seed%8==0);
                    break;
            }
        }
        foreach(var m in marks)
        {
            var pos=Project(m.Cell);
            switch(m.Site)
            {
                case LandscapeSite.Village: Place(sites,trees==3?1:0,pos,193); break;
                case LandscapeSite.Camp: Place(sites,2,pos,189); break;
                case LandscapeSite.Beacon: Place(sites,3,pos,126); break;
                default: _crossings.Add(m); break;
            }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach(var mark in _crossings)
        {
            var start=Project(mark.Cell);
            Part($"Span_{mark.Cell.X}_{mark.Cell.Y}_{mark.Span}_{(mark.AlongY?1:0)}",start);
            var axis=new Vector2(mark.AlongY?-64:64,32);
            var side=new Vector2(-axis.X,axis.Y);
            Vector2 P(float u,float v,float elevation=0) => start+axis*u+side*v-Vector2.Down*elevation;
            if(mark.Site==LandscapeSite.Ford)
            {
                for(int i=0;i<mark.Span*13;i++)
                {
                    var p=P(i/13f-.45f,(i*7%17-8)*.043f);
                    float radius=2+i%4;
                    InkLine(p-new Vector2(radius+3,0),p+new Vector2(radius+4,0),new Color("ccede5a0"),2,true);
                    var a=p-Vector2.Right*radius*.55f;
                    var b=p+Vector2.Right*radius*.55f;
                    InkLine(a,b,new Color("554f40"),radius*1.36f,true);
                    InkLine(a-Vector2.Down,b-Vector2.Down*1.5f,new Color(i%2==0?"c6b69a":"948773"),radius,true);
                }
                continue;
            }
            // Lashed pontoons, transverse planks, rope handrails and landing ramps.
            for(int i=0;i<mark.Span;i++)
            {
                Vector2[] hull=[P(i,-.79f,5),P(i+.17f,-.49f),P(i+.17f,.49f),P(i,.79f,5),
                    P(i-.17f,.49f),P(i-.17f,-.49f)];
                InkColoredPolygon(hull,new Color("422a1a"));
                InkPolyline(hull,new Color("aa7643"),2,true);
                InkLine(P(i,-.68f,3),P(i,.68f,3),new Color("855531"),5,true);
            }
            float Height(float u)=>Mathf.Clamp(Math.Min(u+.85f,mark.Span-.15f-u)*22,0,8);
            Vector2 Deck(float u,float v)=>P(u,v,Height(u));
            int count=mark.Span*9+6;
            for(int i=0;i<count;i++)
            {
                float u=(i-3)/9f-.5f;
                float w=.40f+i%3*.012f;
                InkLine(Deck(u,-w),Deck(u,w),new Color("49301c"),8,true);
                InkLine(Deck(u,-w),Deck(u,w),new Color(i%3==0?"b78046":"d3a66a"),5.6f,true);
                InkLine(Deck(u,-w)-Vector2.Down,Deck(u,w)-Vector2.Down,new Color("efc486"),1,true);
            }
            foreach(float v in new[]{-.37f,.37f})
            {
                Vector2? last=null;
                for(int i=0;i<=mark.Span;i++)
                {
                    var foot=Deck(i-.5f,v);
                    var top=foot-Vector2.Down*15;
                    InkLine(foot,top,new Color("54341e"),5,true);
                    InkCircle(top,2.6f,new Color("e8be87"));
                    if(last is Vector2 a)
                    {
                        Vector2[] rope=[a,a.Lerp(top,.5f)+Vector2.Down*4,top];
                        InkPolyline(rope,new Color("4b301e"),3,true);
                        InkPolyline(rope,new Color("e4ba7b"),1,true);
                    }
                    last=top;
                }
            }
        }
    }
}
