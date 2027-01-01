using Godot;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private void DrawCrossings(Node2D root)
    {
        foreach(var site in _works.Sites)
        {
            var node=new Node2D {Name="Crossing"+site.Lane,ZIndex=5,Position=_groundLayer!.MapToLocal(site.Grid(0))};
            root.AddChild(node);
            bool capital = SceneFilePath is FieldAtlas.CapitalEast or FieldAtlas.CapitalWest;
            node.Draw+=()=>PaintCrossing(node,site,capital);
        }
    }

    private static void PaintCrossing(Node2D node,Crossing s,bool capital)
    {
        var axis=new Vector2(s.West?64:-64,32);
        var cross=new Vector2(-axis.X,32);
        Vector2 P(float u,float w)=>axis*((s.FromOutside?s.Length-u:u)-.5f)+cross*w;
        var edge=new Color("49331e");
        var sand=new Color("c3a06b");
        float end=s.Length*s.Done/(float)s.Steps;
        bool timber=capital && !s.Fill;
        var iron=new Color("382720");
        if(timber)
        {
            var shade=new Vector2(4,7);
            node.DrawColoredPolygon([P(0,-.44f)+shade,P(end,-.44f)+shade,P(end,.44f)+shade,P(0,.44f)+shade],
                new Color("14130f66"));
            foreach(float side in new[]{-.39f,.39f})
                node.DrawLine(P(0,side),P(end,side),edge,9,true);
        }
        void Beam(Vector2 a,Vector2 b,float width,Color color)
        {
            node.DrawLine(a,b,edge,width+2,true);
            node.DrawLine(a+Vector2.Up*2,b+Vector2.Up*2,color,width,true);
        }
        node.DrawColoredPolygon([P(0,-.44f),P(end,-.44f),P(end,.44f),P(0,.44f)],s.Fill?sand:edge);
        for(int i=0;i<end*10;i++)
        {
            float u=(i+.5f)*.1f;
            if(s.Fill)
            {
                for(int j=-3;j<=3;j++)
                {
                    var pos=P(u,j*.115f+(i%2)*.035f);
                    node.DrawCircle(pos,4+(i+j+3)%3,sand.Darkened(.026f*((i*7+j*3+12)%8)));
                }
            }
            else if(timber)
            {
                // Keep the grain fixed to each plank during construction and reload.
                var wood=new Color("c18b53").Darkened((i*7%11)*.018f);
                Vector2 Board(float w,float lift=0)=>P(u,w)+Vector2.Up*(2+lift);
                Beam(P(u,-.43f),P(u,.43f),5,wood);
                node.DrawLine(Board(-.42f,2),Board(.42f,2),wood.Lightened(.29f),1,true);
                float start=-.31f+.04f*(i*3%7);
                node.DrawLine(Board(start),Board(start+.26f+.03f*(i%3),.5f),wood.Darkened(.22f),.8f,true);
                node.DrawCircle(Board(-.33f),1.2f,iron);
                node.DrawCircle(Board(.33f),1.2f,iron);
            }
            else Beam(P(u,-.43f),P(u,.43f),5,sand.Darkened(.07f*(i%4)));
        }
        foreach(float side in new[]{-.43f,.43f})
        {
            Beam(P(0,side),P(end,side),s.Fill?5:3,s.Fill?new Color("85705b"):sand);
            for(int j=0;j<=end;j++)
            {
                var foot=P(j,side);
                if(s.Fill) node.DrawCircle(foot,6,new Color("88745c"));
                else if(timber)
                {
                    Beam(foot,foot+Vector2.Up*16,6,new Color("875836"));
                    node.DrawLine(foot+new Vector2(-3,-12),foot+new Vector2(3,-12),iron,3,true);
                    node.DrawCircle(foot+Vector2.Up*18,3,sand);
                }
                else Beam(foot,foot+Vector2.Up*16,5,sand);
            }
        }
        if(!s.Complete)
        {
            var tip=P(end,0);
            Beam(tip,tip+Vector2.Up*36,3,sand);
            node.DrawColoredPolygon([tip+new Vector2(0,-36),tip+new Vector2(21,-30),tip+new Vector2(0,-22)],new Color("f4bf41"));
            var pos=tip+new Vector2(-27,-48);
            node.DrawRect(new Rect2(pos,new Vector2(54,8)),edge);
            node.DrawRect(new Rect2(pos+Vector2.One*2,new Vector2(50f*s.Done/s.Steps,4)),new Color("f4bf41"));
        }
    }
}
