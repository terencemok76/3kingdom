using Godot;
using System;

namespace ThreeKingdom.Battle;

internal partial class LuoyangRampart
{
    private Func<SiegeHeraldry> _resolve=null!;
    private readonly GateStandards _standards=new() { Name="GateStandards" };
    private readonly Label _hover=new() { Name="CityHint",MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };
    private double _clock;
    private readonly int[] _wear=new int[25];
    internal SiegeHeraldry Arms => _standards.Arms;
    internal int GateStage => Math.Max(Stage(_front[_first]),Stage(_front[_first+1]));
    internal static int Stage(BattleCellData cell)
    {
        if(!cell.HasStructureHealth) return 0;
        long hp=cell.StructureHealth*4L,max=cell.StructureMaxHealth;
        return hp<=0?4:hp<=max?3:hp<=2*max?2:hp<=3*max?1:0;
    }

    internal void Bind(Func<SiegeHeraldry> resolve)
    {
        _resolve=resolve;
        if(_standards.GetParent()!=null) { Sync(); return; }
        _standards.West=West;
        AddChild(_standards);
        _hover.AddThemeStyleboxOverride("normal",new StyleBoxFlat { BgColor=new Color("1b120cf0"),
            ContentMarginLeft=10,ContentMarginRight=10,ContentMarginTop=4,ContentMarginBottom=4 });
        _hover.AddThemeColorOverride("font_color",new Color("ffe2a1"));
        AddChild(_hover);
        Sync();
    }

    internal void Sync()
    {
        var arms=_resolve();
        bool changed=arms!=Arms;
        if(changed)
        {
            _standards.Arms=arms;
            _hover.Text=string.IsNullOrWhiteSpace(arms.English)?arms.City:$"{arms.English}（{arms.City}）";
            _hover.ResetSize();
        }
        for(int i=0;i<_front.Length;i++)
        {
            int wear=Stage(_front[i]);
            if(_wear[i]!=wear) changed=true;
            _wear[i]=wear;
        }
        if(!changed) return;
        _standards.Damage=GateStage;
        _standards.Dust.Clear();
        if(GateStage>=3)
            foreach(int side in new[]{-1,1}) _standards.Dust.Add(P(side*91,-5,19));
        for(int i=0;i<_front.Length;i++)
            if(_front[i].Structure==BattleStructureType.Wall && _wear[i]>=3)
                _standards.Dust.Add(P(FaceStart(i)+Step/2,-4,10));
        _standards.QueueRedraw();
        QueueRedraw();
    }

    private Transform2D Plaque()
    {
        bool fallen=GateStage==4;
        // Hang the plaque from the lintel, below the walkable deck.
        var origin=fallen?P(-77,-14,6):P(0,0,Deck-4);
        return new Transform2D(new Vector2(1,fallen?-.16f:(West?-.5f:.5f)+(GateStage==3?.24f:0)),
            new Vector2(0,fallen?.49f:1),origin);
    }

    public override void _Process(double delta)
    {
        _clock-=delta;
        if(_clock<=0) { _clock=.18; Sync(); }
        ShowHint(GetLocalMousePosition());
    }

    internal void ShowHint(Vector2 mouse)
    {
        _hover.Visible=new Rect2(-54,-18,108,36).HasPoint(Plaque().AffineInverse()*mouse);
        if(_hover.Visible) _hover.Position=mouse+new Vector2(12,-46);
    }

    private void Nameboard()
    {
        InkSetTransformMatrix(Plaque());
        int rank=Arms.Tier;
        var wood=new Color(rank switch { 0=>"cd995a",1=>"58321b",4=>"911e14",_=>"211b19" });
        var gold=new Color(rank switch { 0=>"27160c",1=>"ffefc3",_=>"ffdc77" });
        if(GateStage>=3) wood=wood.Darkened(.68f);
        DrawRect(new Rect2(-55,-18,110,39),new Color("271509"));
        DrawRect(new Rect2(-52,-16,104,32),wood);
        DrawRect(new Rect2(-51,-15,102,30),gold,false,1.5f);
        foreach(int side in new[]{-1,1})
        {
            if(rank>=2)
                foreach(int y in new[]{-10,10}) InkCircle(new Vector2(side*46,y),2,new Color("c28b4c"));
            if(rank>=3)
                InkPolyline([new(side*41,-12),new(side*41,-4),new(side*47,0),new(side*41,4),new(side*41,12)],gold,2,true);
        }
        int size=Math.Clamp(78/Math.Max(1,Arms.City.Length),9,25);
        var font=ThemeDB.FallbackFont;
        float scale=Math.Min(1,78/Math.Max(1,font.GetStringSize(Arms.City,HorizontalAlignment.Left,-1,size).X));
        InkSetTransformMatrix(Plaque().ScaledLocal(new Vector2(scale,1)));
        DrawString(font,new Vector2(-39/scale,size*.35f),Arms.City,HorizontalAlignment.Center,78/scale,size,gold);
        InkSetTransformMatrix(Plaque());
        if(GateStage>0)
            InkPolyline([new(-31,-18),new(-26,-7),new(-32,0),new(-24,6),new(-25,17)],new Color("1b0f08"),GateStage+1,true);
        InkSetTransformMatrix(Transform2D.Identity);
    }

    private void Section(int s)
    {
        int index=_origin+s/Step;
        Part("Wall"+index,P(s,0,0));
        var cell=_front[index];
        int damage=Stage(cell);
        if(damage==4)
        {
            Side(s,0,Deck,Step,new Color("94735a"),1);
            Rubble(s+32,48);
            return;
        }
        Wall(s);
        // Standard maps have no wall HP. Only the returns of the gate show collateral wear.
        if(!cell.HasStructureHealth && (s==-128 || s==64)) damage=Math.Min(GateStage,3);
        if(damage>0) Scars(s+32,damage);
        if(s==-384 || s==320)
        {
            int c=s+32;
            Face(c-35,c+35,Deck+10,Deck+62,new Color("efceb0"),1);
            Side(c+35,Deck+10,Deck+62,48,new Color("896e59"),1);
            for(int i=-24;i<=24;i+=16)
            {
                Face(c+i-3,c+i+3,Deck+32,Deck+51,new Color("25160f"));
                Face(c+i-4,c+i+4,Deck+30,Deck+32,new Color("c99765"));
            }
            Face(c-39,c+39,Deck+56,Deck+64,new Color("552819"));
            var dx=new Vector2(West?-119:119,10);
            var dy=new Vector2(0,80);
            InkSetTransformMatrix(new Transform2D(dx,dy,P(c-40,0,Deck+64)-dx*.08f-dy*.57f));
            InkTextureRect(_hall,new Rect2(0,0,1,1),false,damage>=2?new Color("806957"):Colors.White);
            InkSetTransformMatrix(Transform2D.Identity);
        }
    }

    private void Scars(int center,int damage)
    {
        for(int i=0;i<damage;i++)
        {
            int x=center-13+i*13+(center%7);
            int z=116-i*23-Math.Abs(center%11);
            Vector2[] crack=[P(x,0,z),P(x+7,0,z-12),P(x-3,0,z-19),P(x+3,0,z-27),P(x-5,0,z-47)];
            InkPolyline(crack,new Color("371c12"),1+damage,true);
            InkPolyline([crack[2],P(x-11,0,z-16),P(x-15,0,z-19)],new Color("422719"),2,true);
            if(damage>=2)
            {
                InkColoredPolygon([crack[0],P(x+11,0,z-7),crack[3],P(x-8,0,z-14)],new Color("3a241ad0"));
                InkLine(crack[2],crack[3],new Color("bb8660"),2,true);
            }
        }
        Rubble(center,damage*6);
    }

    private void Rubble(int center,int count)
    {
        for(int i=0;i<count;i++)
        {
            var p=P(center+(i*37%53)-26,-(i*13%27),1);
            int r=3+i%6;
            InkColoredPolygon([p+new Vector2(-r,1),p+new Vector2(0,-r),p+new Vector2(r,0),p+new Vector2(1,r*.5f)],new Color("634029"));
            InkColoredPolygon([p+new Vector2(-r,0),p+new Vector2(0,-r),p+new Vector2(r,-1)],new Color(i%2==0?"ba936d":"92735a"));
            InkLine(p+new Vector2(-r,0),p+new Vector2(0,-r),new Color("e0c198"),1,true);
        }
    }
}
