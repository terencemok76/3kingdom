using Godot;
using System.Linq;

namespace ThreeKingdom.Battle;

// Shared straight siege fronts. Preserve authored layers on incompatible layouts.
internal partial class LuoyangRampart : BattleCanvas
{
    internal const int WallZ = 10;
    internal bool West { get; private set; }
    internal Texture2D Masonry { get; private set; } = null!;
    private Texture2D _hall = null!;
    private BattleCellData[] _front = null!;
    private int _first;
    // The gate is centred on the seam between its two cells. Its first
    // leaf spans [-Step, 0), and the second spans [0, Step).
    private int _origin;
    private int FaceStart(int index) => (index - _origin) * Step;
    private const int Step = BattlePresentationSettings.CellWidth / 2;
    private const int Deck = BattlePresentationSettings.WallDeckHeight;
    internal string? Region { get; set; }

    internal static LuoyangRampart? Create(BattleMapData map, TileMapLayer ground, string folder)
    {
        var front = map.Cells.Cast<BattleCellData>()
            .Where(c => c.Structure is BattleStructureType.Wall or BattleStructureType.Gate)
            .OrderBy(c => c.Grid.X + c.Grid.Y).ToArray();
        if (front.Length != 25) return null;
        bool west = front[0].Grid.X == front[1].Grid.X;
        int first = System.Array.FindIndex(front,c=>c.Structure==BattleStructureType.Gate);
        if(first<2 || first>front.Length-4) return null;
        for (int i = 0; i < front.Length; i++)
        {
            if (front[i].Grid != (west ? new Vector2I(front[0].Grid.X,i) : new Vector2I(i,front[0].Grid.Y)) ||
                (front[i].Structure == BattleStructureType.Gate) != (i == first || i == first+1)) return null;
        }
        var hall = GD.Load<Texture2D>(folder+"gatehouse.png");
        var wall = GD.Load<Texture2D>(folder+"rampart.png");
        if (hall == null || wall == null) return null;
        var centre = (ground.MapToLocal(front[first].Grid)+ground.MapToLocal(front[first+1].Grid))*.5f;
        return new LuoyangRampart
        {
            Name = "LuoyangRampart", ZIndex = WallZ, West = west, _front = front, _first = first, _origin = first + 1,
            Masonry = wall, _hall = hall, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            Position = centre + new Vector2(west ? 32 : -32,16)
        };
    }

    // s runs along the outer face, d runs into the city, z is height above grade.
    private Vector2 P(float s,float d,float z) => new((West ? -1 : 1)*(s+d), (s-d)*.5f-z);

    private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint,int swatch = -1)
    {
        if (swatch < 0) { InkColoredPolygon([a,b,c,d],tint); return; }
        var uv = new Vector2(swatch%2,swatch/2)*.5f + Vector2.One*.005f;
        float u = .49f, v = .49f;
        if (swatch == 1)
        {
            u *= Mathf.Min(1,a.DistanceTo(b)/114);
            v *= Mathf.Min(1,a.DistanceTo(d)/96);
        }
        InkPolygon([a,b,c,d],[tint],[uv,uv+new Vector2(u,0),uv+new Vector2(u,v),uv+new Vector2(0,v)],Masonry);
    }

    private void Face(float a,float b,float bottom,float top,Color tint,int surface = -1,float depth = 0) =>
        Quad(P(a,depth,top),P(b,depth,top),P(b,depth,bottom),P(a,depth,bottom),tint,surface);

    private void Cap(float a,float b,float z,float depth,Color tint,int surface = -1) =>
        Quad(P(a,depth,z),P(b,depth,z),P(b,0,z),P(a,0,z),tint,surface);

    private void Side(float s,float bottom,float top,float depth,Color tint,int surface = -1) =>
        Quad(P(s,0,top),P(s,depth,top),P(s,depth,bottom),P(s,0,bottom),tint,surface);

    private void Wall(int s)
    {
        int end = s+Step;
        var light = West ? new Color("d4c6b4") : new Color("f7eedb");
        light *= Region switch {
            "west" or "pass"=>new Color("ffcd90"),
            "wu" or "jing"=>new Color("b8cece"),
            "shu" or "south"=>new Color("b7b89e"),
            "hebei"=>new Color("d7d6ce"),
            _=>Colors.White
        };
        int footing=Region==null?24:12+Arms.Tier*6+(Region is "wu" or "jing" or "shu"?12:0);
        Cap(s,end,Deck,Step,new Color("ffeaca"),3);
        Face(s,end,0,Deck,light,0);
        // Paired traces left by cross-ties in the timber shuttering.
        for (int z=40;z<118;z+=30)
        for (int t=12;t<64;t+=32)
        {
            InkCircle(P(s+t,0,z-1),1.5f,new Color("e3b17e"));
            InkCircle(P(s+t,0,z),1.5f,new Color("614028"));
        }
        Face(s,end,0,footing,light,1);
        Face(s,end,footing-3,footing+2,new Color("483125"));
        Face(s,end,footing+1,footing+3,new Color("d6b588"));
        Face(s,end,Deck-9,Deck,new Color("5d4738"));
        Face(s,end,Deck-6,Deck-3,new Color("c09a70"));
        Face(s,end,Deck,Deck+11,light,1);
        Cap(s,end,Deck+11,9,new Color("e1be92"));
        for (int i = s+3; i < end; i+=32)
        {
            Side(i+19,Deck+11,Deck+25,9,new Color("705240"));
            Face(i,i+19,Deck+11,Deck+25,new Color("f3e5ca"),1);
            Face(i,i+19,Deck+22,Deck+25,new Color("695449"));
            Cap(i,i+19,Deck+25,9,new Color("dfc7a0"));
        }
    }

    // Projecting platforms on the western front stay inside the wall's visual band.
    private void Platform(int s)
    {
        const int d = -26;
        Part("Platform"+(s+900),P(s,0,0));
        int end = s+86;
        Face(s,end,0,Deck,new Color("dbd0c2"),0,d);
        Face(s,end,0,23,new Color("ead8c8"),1,d);
        Quad(P(end,d,Deck),P(end,0,Deck),P(end,0,0),P(end,d,0),new Color("937d6a"),0);
        Cap(s,end,Deck,d,new Color("f0d8b6"),3);
        Face(s,end,Deck-8,Deck+11,new Color("dcc6ac"),1,d);
        for (int t=s;t<end;t+=32)
        {
            Face(t,t+21,Deck+11,Deck+25,new Color("efd9c2"),1,d);
            Quad(P(t,d,153),P(t+21,d,153),P(t+21,d+10,153),P(t,d+10,153),new Color("eac99d"));
        }
    }

    private void Door(int side, BattleCellData gate)
    {
        float a = side < 0 ? -55 : 0, b = a+55;
        if (gate.IsGateOpen || gate.IsBroken)
        {
            if (!gate.IsBroken) Side(side*54,0,124,48,new Color("603329"),2);
            return;
        }
        Face(a,b,0,126,West ? new Color("c4afa4") : Colors.White,2);
        var iron = new Color("39251f");
        Face(a,a+3,0,126,iron);
        Face(b-3,b,0,126,iron);
        for (int row=0;row<5;row++)
        {
            int z=11+row*26;
            Face(a,b,z-3,z+3,iron);
            for (int j=0;j<5;j++)
            {
                var pin=P(a+7+j*10,0,z);
                InkCircle(pin,2,new Color("ad7840"));
                InkCircle(pin-Vector2.One*.6f,.9f,new Color("ffe093"));
            }
        }
        var lockPoint=P(side*14,0,53);
        InkCircle(lockPoint,8,iron);
        InkCircle(lockPoint,5,new Color("bd8546"));
        InkArc(lockPoint+Vector2.Down*7,5,0,Mathf.Tau,18,new Color("ebbb65"),2,true);
    }

    private Node2D? StaticFront;
    internal const string Finishes = "res://assets/battle/shared/walls/fortress-m.png";
    private bool _detailedFront;

    internal void FinishFront(Node2D front)
    {
        _detailedFront=true;
        if(front.HasMeta("finished_front")) return;
        // The authored panels batch the deck and wall in one polygon. Their atlas
        // quadrants identify the material, including the folded leaves in Opened.
        var finish=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/battle/shared/walls/fortress.gdshader") };
        finish.SetShaderParameter("finishes",GD.Load<Texture2D>(Finishes));
        foreach(var part in front.GetChildren().OfType<Node2D>())
        foreach(var surface in part.GetChildren().OfType<Node2D>())
        {
            if(surface is Sprite2D tower && tower.Texture==_hall)
            {
                tower.Material=finish;
                tower.SetInstanceShaderParameter("gallery",true);
            }
            else if(surface is Polygon2D panel && panel.Texture==Masonry)
            {
                panel.Material=finish;
                panel.SetInstanceShaderParameter("origin_x",part.Position.X+panel.Position.X);
            }
        }
        front.SetMeta("finished_front",true);
    }

    // Wrap the footing and alternating stone quoins around the projecting NW bastions.
    private void PlatformTrim()
    {
        const int end=86, d=-26;
        void ReturnCourse(float bottom,float top,float width,Color tint,int surface=-1) =>
            Quad(P(end,d,top),P(end,d+width,top),P(end,d+width,bottom),P(end,d,bottom),tint,surface);
        ReturnCourse(0,23,26,new Color("907969"),1);
        foreach(int z in new[]{23,117})
        {
            Face(0,end,z-2,z+1,new Color("493126"),-1,d);
            Face(0,end,z+1,z+2,new Color("cfac80"),-1,d);
            ReturnCourse(z-2,z+2,26,new Color("402a20"));
        }
        for(int i=0;i<8;i++)
        {
            int z=25+i*11, w=i%2==0?13:8;
            Face(end-w,end,z,z+11,new Color("c2a27e"),1,d);
            Face(end-w,end,z,z+1,new Color("563b2c99"),-1,d);
            ReturnCourse(z,z+11,21-w,new Color("94745b"),1);
            ReturnCourse(z,z+1,21-w,new Color("34231d99"));
        }
        Quad(P(end,0,0),P(end+12,0,0),P(end+12,0,Deck),P(end,0,Deck),new Color("26130339"));
        Quad(P(0,d,0),P(end,d,0),P(end,d-8,0),P(0,d-8,0),new Color("27180855"));
    }

    private void GateFittings(bool open)
    {
        foreach(int side in new[]{-1,1})
        {
            int post=side*65;
            Face(post-4,post-2,20,123,new Color("ffc27066"));
            Face(post+3,post+5,20,123,new Color("2d120b88"));
            foreach(int z in new[]{23,105,120})
            {
                Face(post-7,post+7,z-3,z+3,new Color("382821"));
                Face(post-7,post+7,z+2,z+3,new Color("b88a50"));
                InkCircle(P(post,0,z),1.6f,new Color("daab69"));
            }
            if(open) continue;
            for(int z=11;z<120;z+=26)
            {
                int a=side<0?-54:1;
                Face(a,a+53,z+2,z+3,new Color("e9b36c80"));
                Face(a,a+53,z-5,z-3,new Color("1e0c098c"));
            }
            var boss=P(side*14,0,53);
            var bronze=new Color("b68140");
            var glint=new Color("ffdc88");
            for(int i=0;i<8;i++)
                InkCircle(boss+Vector2.FromAngle(i*Mathf.Tau/8)*6,2,bronze);
            InkCircle(boss,5,new Color("5d3921"));
            InkCircle(boss-Vector2.One,3,glint);
            var ring=boss+Vector2.Down*7;
            InkArc(ring+Vector2.Down,5,0,Mathf.Tau,24,new Color("28160e"),4,true);
            InkArc(ring,5,0,Mathf.Tau,24,bronze,2.5f,true);
            InkArc(ring,5,2.9f,4.8f,12,glint,1.3f,true);
        }
    }
    private Node2D? _opened;
    internal void AttachFront(Node2D front)
    {
        StaticFront=front;
        // Older regional kits begin one cell late. Reuse the surplus end panel
        // at the far end, preserving the gate, towers and the two wall runs.
        if(!front.HasNode("Wall"+(_first-1)))
        {
            var step=P(Step,0,0);
            var last=front.GetNode<Node2D>("Wall24");
            last.Name="FarEnd";
            for(int i=23;i>=0;i--)
                if(front.GetNodeOrNull<Node2D>("Wall"+i) is {} panel)
                    panel.Name="Wall"+(i+1);
            last.Name="Wall0";
            last.Position=P(FaceStart(0),0,0);
            front.MoveChild(last,front.GetNode("Wall1").GetIndex());
            front.GetNode<Node2D>("Return").Position-=step;
            foreach(var shadow in front.GetNode("Shadow").GetChildren().OfType<Polygon2D>())
            {
                var points=shadow.Polygon;
                for(int i=0;i<points.Length;i++)
                    if(Mathf.Abs(points[i].X)>Step*2) points[i]-=step;
                shadow.Polygon=points;
            }
        }
        var passage=front.GetNode<Node2D>("Passage");
        // The folded doors sit between the two wall runs, below the near jamb.
        _opened=front.GetNodeOrNull<Node2D>("Opened");
        if(_opened!=null) return;
        _opened=new Node2D{Name="Opened",Visible=false,Transform=passage.Transform};
        front.AddChild(_opened);
        front.MoveChild(_opened,passage.GetIndex()+1);
        CaptureInto(_opened,()=>
        {
            Cap(-55,55,0,64,new Color("77695c"),3);
            Side(-55,0,128,64,new Color("664534"),1);
            foreach(int side in new[]{-1,1}) Side(side*54,0,124,48,new Color("603329"),2);
        });
    }
    private void DrawChanges(Node2D front)
    {
        // Keep the authored wall, towers and streets in place even during a sortie.
        var passage=front.GetNode<Node2D>("Passage");
        var arch=front.GetNode<Node2D>("Gatehouse");
        bool open=_front[_first].IsGateOpen || _front[_first+1].IsGateOpen || GateStage==4;
        passage.Visible=!open;
        arch.Visible=GateStage!=4;
        _opened!.Visible=open;
        _opened.GetChild<Node2D>(2).Visible=!_front[_first].IsBroken;
        _opened.GetChild<Node2D>(3).Visible=!_front[_first+1].IsBroken;
        for(int i=0;i<_front.Length;i++)
        {
            if(i==_origin-1 || i==_origin) continue;
            int s=FaceStart(i);
            var cell=_front[i];
            var panel=front.GetNode<Node2D>("Wall"+i);
            panel.Visible=!cell.IsBroken;
            int wear=Stage(cell);
            if(!cell.HasStructureHealth && (s==-128 || s==64)) wear=System.Math.Min(GateStage,3);
            if(cell.IsBroken) Section(s);
            else if(wear>0) Scars(s+32,wear);
        }
        foreach(var part in front.GetChildren().OfType<Node2D>())
        {
            string label=part.Name;
            if(!label.StartsWith("Platform") || !int.TryParse(label[8..],out int pos)) continue;
            int start=pos-900-FaceStart(0);
            part.Visible=!_front.Skip(start/Step).Take((start+85)/Step-start/Step+1).Any(c=>c.IsBroken);
            if(_detailedFront && part.Visible)
            {
                InkSetTransformMatrix(part.Transform);
                PlatformTrim();
            }
        }
        InkSetTransformMatrix(arch.Transform);
        if(_detailedFront && GateStage<4) GateFittings(open);
        if(GateStage==4) RuinedGate();
        else if(GateStage>0 && !open)
            foreach(int side in new[]{-1,1}) Scars(side*30,GateStage);
        Nameboard();
    }

    private void RuinedGate()
    {
        Face(-66,66,123,141,new Color("665145"),1);
        Cap(-66,66,141,Step,new Color("b99d85"),3);
        Face(-66,66,136,141,new Color("473127"));
        for(int i=-60;i<64;i+=18) Face(i,i+9,141,149,new Color("705744"),1);
        Rubble(-72,32);
        Rubble(72,32);
    }

    public override void _Draw()
    {
        if(StaticFront!=null && !Recording)
        {
            DrawChanges(StaticFront);
            return;
        }
        Part("Shadow",Vector2.Zero);
        int left = FaceStart(0), right = FaceStart(_front.Length);
        var shade = new Color("23150666");
        foreach (var (a,b) in new[] { (left,-55), (55,right) })
        {
            Quad(P(a,0,0),P(b,0,0),P(b,-19,0),P(a,-19,0),new Color("25180942"));
            Quad(P(a,0,0),P(b,0,0),P(b,-6,0),P(a,-6,0),shade);
        }
        for (int s=left;s< -Step;s+=Step) Section(s);
        // Recess and a single lintelled passage spanning the two simulation cells.
        Part("Passage",Vector2.Zero);
        Cap(-55,55,0,64,new Color("77695c"),3);
        Side(-55,0,128,64,new Color("664534"),1);
        Door(-1,_front[_first]);
        Door(1,_front[_first+1]);
        // The near wall hides the far end of the passage and the folded door.
        for (int s=Step;s<right;s+=Step) Section(s);
        Part("Return",P(right,0,0));
        Side(right,0,Deck,Step,new Color("8d7360"),0);
        int[] platforms=Region==null ? (West ? [-610,-300,245,555] : []) : Arms.Tier switch
        {
            0 => [],
            1 => [-410,330],
            2 => [-300,245],
            3 => [-610,-300,245,555],
            _ => [-650,-445,-240,160,365,570]
        };
        foreach (int s in platforms)
            if(s>=left && s+86<=right && !_front.Skip((s-left)/Step).Take((s+85-left)/Step-(s-left)/Step+1).Any(c=>c.IsBroken))
                Platform(s);
        Part("Gatehouse",Vector2.Zero);
        if(GateStage==4)
        {
            // The wall walk remains usable above the breached passage.
            RuinedGate();
            if(!Recording) Nameboard();
            return;
        }
        foreach (int jamb in new[] { -76,55 })
        {
            Face(jamb,jamb+21,0,150,new Color("e3c8ab"),1);
            Face(jamb+4,jamb+17,0,148,new Color("502818"));
            Face(jamb+6,jamb+15,0,148,new Color("943d29"));
            Face(jamb,jamb+21,0,19,new Color("ab957a"),1);
        }
        Face(-74,74,124,153,new Color("523327"));
        Face(-78,78,128,149,new Color("b05c40"),2);
        Face(-83,83,146,154,new Color("41261b"));
        Face(-83,83,150,152,new Color("d49e5e"));
        for (int i=-70;i<=70;i+=20)
        {
            Face(i-4,i+4,133,145,new Color("422119"));
            InkCircle(P(i,0,139),2.3f,new Color("e0af62"));
        }
        // Raise the gallery floor to the projected feet of the wall sentry.
        // The combat anchor and the walkable deck remain unchanged.
        Face(-83,83,154,175,new Color("b19983"),1);
        Side(83,154,175,48,new Color("7c6151"),1);
        for (int i=-72;i<=72;i+=24)
        {
            Face(i-4,i+4,154,165,new Color("54281c"));
            Face(i-8,i+8,163,172,new Color("8c422c"));
            Face(i-7,i+7,169,171,new Color("c7914f"));
        }
        Face(-89,89,172,179,new Color("4a281d"));
        Face(-89,89,177,179,new Color("be8c55"));
        Cap(-89,89,179,48,new Color("ad937b"),3);
        // The painted sill spans x=.08..80 at y=.57..1. Align it with the
        // 2:1 wall while leaving the pillars vertical in both viewing directions.
        float sign = West ? -1 : 1;
        var basisX = new Vector2(sign*250,21);
        var basisY = new Vector2(0,Region==null?160:110+Arms.Tier*15);
        InkSetTransformMatrix(new Transform2D(basisX,basisY,P(-89,0,178)-basisX*.08f-basisY*.57f));
        InkTextureRect(_hall,new Rect2(0,0,1,1),false,Region switch {
            "wu" or "jing"=>new Color("d1eeff"), "west" or "pass"=>new Color("ffdfa8"),
            "shu" or "south"=>new Color("cce6c4"), _=>Colors.White
        });
        InkSetTransformMatrix(Transform2D.Identity);
        if(GateStage>0 && !_front[_first].IsGateOpen)
            foreach(int side in new[]{-1,1}) Scars(side*30,GateStage);
        if(!Recording) Nameboard();
    }
}
