using Godot;
using System;

namespace ThreeKingdom.Battle;

// Rotate the deck in map space about the inner bank, then project it onto the isometric grid.
internal partial class SiegeDrawbridge : Node2D
{
    private int _length, _health;
    private bool _rebuilding;
    private float _lift, _target;
    private Vector2 _axis, _cross;
    private Color _wood;
    internal float Lift => _lift;
    internal Texture2D? Planks {get;set;}

    internal void Configure(bool west,int length,string region)
    {
        _length=length;
        _axis=new(west?64:-64,32);
        _cross=new(-_axis.X,32);
        _wood=new Color(region switch {
            "jing" or "wu"=>"ad7041", "south"=>"986039", "pass" or "west"=>"db9f5c",
            "shu"=>"966044", "hebei"=>"bd8652", _=>"cd9054"
        });
    }

    internal void SetState(bool up,int health,bool rebuilding,bool animate)
    {
        _health=health;
        _rebuilding=rebuilding;
        _target=up?1:0;
        if(!animate) _lift=_target;
        UpdateDeckDepth();
        SetProcess(_target!=_lift);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _lift=Mathf.MoveToward(_lift,_target,(float)delta/1.15f);
        UpdateDeckDepth();
        QueueRedraw();
        if(_lift==_target) SetProcess(false);
    }

    // The hinge is outside the wall. Only the moving or raised deck projects over it.
    private void UpdateDeckDepth() => ZIndex = _lift>0 || _target>0 ? LuoyangRampart.WallZ+1 : 5;

    public override void _Draw()
    {
        float angle=1.39f*Mathf.SmoothStep(0,1,_lift);
        float run=Mathf.Cos(angle), rise=90*Mathf.Sin(angle);
        Vector2 Bank(float u,float w,float z=0)=>_axis*(u-.5f)+_cross*w+Vector2.Up*z;
        Vector2 Deck(float u,float w,float z=0)=>Bank(u*run,w,u*rise+z+6);
        var dark=new Color("392119");
        var iron=new Color("272322");
        var hemp=new Color("dfb878");
        void Beam(Vector2 a,Vector2 b,Color face,float width)
        {
            DrawLine(a,b,dark,width+2,true);
            DrawLine(a,b,face,width,true);
            DrawLine(a+Vector2.Up*width*.27f,b+Vector2.Up*width*.27f,face.Lightened(.25f),1,true);
        }
        void Post(float w)
        {
            var foot=Bank(-.07f,w);
            var head=foot+Vector2.Up*83;
            Beam(foot,head,_wood.Darkened(.28f),8);
            Beam(foot-_axis*.33f,head+Vector2.Down*29,_wood.Darkened(.3f),5);
            foreach(int z in new[]{8,64,79}) DrawLine(foot+new Vector2(-5,-z),foot+new Vector2(5,-z),iron,4,true);
            DrawCircle(head,6,iron);
            DrawCircle(head,3,hemp);
        }
        void Rope(float w)
        {
            var a=Bank(-.07f,w,83);
            var b=_health>0?Deck(_length*.88f,w):a+new Vector2(5,53);
            Vector2[] cable=[a,a.Lerp(b,.5f)+Vector2.Down*(3+6*(1-_lift)),b];
            DrawPolyline(cable,dark,4,true);
            DrawPolyline(cable,hemp,1.7f,true);
            if(Planks!=null)
            {
                foreach(var end in new[]{a,b})
                {
                    DrawCircle(end,3.6f,iron);
                    DrawCircle(end,2.1f,hemp);
                    DrawCircle(end-Vector2.One*.6f,1,dark);
                }
            }
        }

        Post(-.49f);
        if(_health>0)
            DrawColoredPolygon([Bank(0,-.5f),Bank(_length*run,-.5f),Bank(_length*run,.5f),Bank(0,.5f)],
                new Color("19121346"));
        if(_health==0)
        {
            for(int i=0;i<8;i++)
            {
                var p=Bank((i+.45f)*_length/8,(i%3-1)*.26f);
                var e=p+new Vector2(15+i%4*3,i%2==0?8:-4);
                Beam(p,e,_wood.Darkened(.45f),4);
                DrawLine(p+Vector2.Down*5,e+Vector2.Down*5,new Color("c7d5c575"),1,true);
            }
        }
        else
        {
            foreach(float w in new[]{-.35f,.35f})
                Beam(Deck(0,w,-4),Deck(_length,w,-4),_wood.Darkened(.44f),10);
            int count=_length*10;
            for(int i=0;i<count;i++)
            {
                if(_rebuilding && i>=count/2) continue;
                float u=(i+.5f)/10;
                bool split=_health<=450 && i%4==1;
                var a=Deck(u,-.43f);
                var b=Deck(u,split ? .16f : .43f);
                Beam(a,b,_wood.Darkened((i*7%5)*.042f+(_health<900 ? .14f : 0)),6);
                // The deck passes edge-on during rotation. Avoid a degenerate textured quad there.
                if(Planks!=null && Mathf.Abs(64*run-rise)>3)
                {
                    float wEnd=split ? .16f : .43f;
                    float v=.506f+(i%10)*.049f;
                    float xEnd=split ? .84f : .99f;
                    DrawPolygon([Deck(u-.049f,-.43f),Deck(u-.049f,wEnd),Deck(u+.049f,wEnd),Deck(u+.049f,-.43f)],
                        [Colors.White.Darkened((_health<900 ? .25f : 0)+_lift*.13f)],
                        [new(.51f,v),new(xEnd,v),new(xEnd,v+.04f),new(.51f,v+.04f)],Planks);
                }
                foreach(float w in new[]{-.32f,.32f})
                    if(!split || w<0) DrawCircle(Deck(u,w),1.45f,iron);
            }
            foreach(float w in new[]{-.42f,.42f})
            {
                Beam(Deck(0,w),Deck(_length,w),_wood.Darkened(.25f),4);
                if(!_rebuilding) Beam(Deck(.08f,w),Deck(_length-.08f,-w),iron,2);
            }
        }
        Beam(Bank(-.03f,-.55f,6),Bank(-.03f,.55f,6),iron,6);
        Post(.49f);
        Rope(-.49f);
        Rope(.49f);
    }
}
