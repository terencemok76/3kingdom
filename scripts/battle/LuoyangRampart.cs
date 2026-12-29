using Godot;
using System.Linq;

namespace ThreeKingdom.Battle;

// BF3 covers the two straight, 25-cell siege fronts only. Never guess a gate
// location in custom maps. The battle model owns movement, damage and repairs.
internal partial class LuoyangRampart : Node2D
{
    internal bool West { get; private set; }
    internal Texture2D Masonry { get; private set; } = null!;
    private Texture2D _hall = null!;
    private BattleCellData[] _front = null!;
    private int _first;
    private const int Step = BattlePresentationSettings.CellWidth / 2;
    private const int Deck = 128;

    internal static LuoyangRampart? Create(BattleMapData map, TileMapLayer ground, string folder)
    {
        var front = map.Cells.Cast<BattleCellData>()
            .Where(c => c.Structure is BattleStructureType.Wall or BattleStructureType.Gate)
            .OrderBy(c => c.Grid.X + c.Grid.Y).ToArray();
        if (front.Length != 25) return null;
        bool west = front[0].Grid.X == 7;
        int first = west ? 12 : 11;
        for (int i = 0; i < front.Length; i++)
        {
            if (front[i].Grid != (west ? new Vector2I(7,i) : new Vector2I(i,7)) ||
                (front[i].Structure == BattleStructureType.Gate) != (i == first || i == first+1)) return null;
        }
        var hall = GD.Load<Texture2D>(folder+"gatehouse.png");
        var wall = GD.Load<Texture2D>(folder+"rampart.png");
        if (hall == null || wall == null) return null;
        var centre = (ground.MapToLocal(front[first].Grid)+ground.MapToLocal(front[first+1].Grid))*.5f;
        return new LuoyangRampart
        {
            Name = "LuoyangRampart", ZIndex = 10, West = west, _front = front, _first = first,
            Masonry = wall, _hall = hall, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            Position = centre + new Vector2(west ? 32 : -32,16)
        };
    }

    // s runs along the outer face, d runs into the city, z is height above grade.
    private Vector2 P(float s,float d,float z) => new((West ? -1 : 1)*(s+d), (s-d)*.5f-z);

    private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint,int swatch = -1)
    {
        if (swatch < 0) { DrawColoredPolygon([a,b,c,d],tint); return; }
        var uv = new Vector2(swatch%2,swatch/2)*.5f + Vector2.One*.005f;
        float u = .49f, v = .49f;
        if (swatch == 1)
        {
            u *= Mathf.Min(1,a.DistanceTo(b)/114);
            v *= Mathf.Min(1,a.DistanceTo(d)/96);
        }
        DrawPolygon([a,b,c,d],[tint],[uv,uv+new Vector2(u,0),uv+new Vector2(u,v),uv+new Vector2(0,v)],Masonry);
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
        Cap(s,end,Deck,Step,new Color("ffeaca"),3);
        Face(s,end,0,Deck,light,0);
        // Paired traces left by cross-ties in the timber shuttering.
        for (int z=40;z<118;z+=30)
        for (int t=12;t<64;t+=32)
        {
            DrawCircle(P(s+t,0,z-1),1.5f,new Color("e3b17e"));
            DrawCircle(P(s+t,0,z),1.5f,new Color("614028"));
        }
        Face(s,end,0,24,light,1);
        Face(s,end,21,26,new Color("483125"));
        Face(s,end,25,27,new Color("d6b588"));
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
                DrawCircle(pin,2,new Color("ad7840"));
                DrawCircle(pin-Vector2.One*.6f,.9f,new Color("ffe093"));
            }
        }
        var lockPoint=P(side*14,0,53);
        DrawCircle(lockPoint,8,iron);
        DrawCircle(lockPoint,5,new Color("bd8546"));
        DrawArc(lockPoint+Vector2.Down*7,5,0,Mathf.Tau,18,new Color("ebbb65"),2,true);
    }

    public override void _Draw()
    {
        int left = -_first*Step, right = left+_front.Length*Step;
        var shade = new Color("23150666");
        foreach (var (a,b) in new[] { (left,-55), (55,right) })
        {
            Quad(P(a,0,0),P(b,0,0),P(b,-19,0),P(a,-19,0),new Color("25180942"));
            Quad(P(a,0,0),P(b,0,0),P(b,-6,0),P(a,-6,0),shade);
        }
        for (int s=left;s< -Step;s+=Step) Wall(s);
        // Recess and a single lintelled passage spanning the two simulation cells.
        Cap(-55,55,0,64,new Color("77695c"),3);
        Side(-55,0,128,64,new Color("664534"),1);
        Door(-1,_front[_first]);
        Door(1,_front[_first+1]);
        // The near wall hides the far end of the passage and the folded door.
        for (int s=Step;s<right;s+=Step) Wall(s);
        Side(right,0,Deck,Step,new Color("8d7360"),0);
        if (West)
            foreach (int s in new[] { -610,-300,245,555 }) Platform(s);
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
            DrawCircle(P(i,0,139),2.3f,new Color("e0af62"));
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
        var basisY = new Vector2(0,160);
        DrawSetTransformMatrix(new Transform2D(basisX,basisY,P(-89,0,178)-basisX*.08f-basisY*.57f));
        DrawTextureRect(_hall,new Rect2(0,0,1,1),false);
        DrawSetTransformMatrix(Transform2D.Identity);
    }
}
