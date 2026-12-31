using Godot;
using System.Linq;

namespace ThreeKingdom.Battle;

// The same geometry supplies the offline vector scene and the live damaged state.
internal abstract partial class BattleCanvas : Node2D
{
    private Node2D? _sheet, _part;
    private Transform2D _basis=Transform2D.Identity;
    protected bool Recording=>_sheet!=null;

    internal void CaptureInto(Node2D sheet,System.Action? paint=null)
    {
        _part=_sheet=sheet;
        try { if(paint!=null) paint(); else _Draw(); }
        finally { _part=_sheet=null; }
    }

    protected void Part(string name,Vector2 pivot)
    {
        if(_sheet==null) return;
        _part=new Node2D {Name=name,Position=pivot};
        _sheet.AddChild(_part,true);
    }

    private void Emit(Node2D n)
    {
        if(_part!=_sheet) n.Position-=_part!.Position;
        _part!.AddChild(n,true);
    }

    protected void InkColoredPolygon(Vector2[] points,Color tint)
    {
        if(!Recording) DrawColoredPolygon(points,tint);
        else Emit(new Polygon2D{Polygon=points,Color=tint});
    }
    protected void InkPolygon(Vector2[] points,Color[] colors,Vector2[] uv,Texture2D texture)
    {
        if(!Recording) DrawPolygon(points,colors,uv,texture);
        else
        {
            var surface=new Polygon2D{Polygon=points,Color=colors[0],Texture=texture};
            surface.Set("uv",uv.Select(p=>p*texture.GetSize()).ToArray());
            Emit(surface);
        }
    }
    protected void InkCircle(Vector2 point,float radius,Color color)
    {
        if(!Recording) DrawCircle(point,radius,color);
        else InkColoredPolygon(Enumerable.Range(0,16).Select(i=>point+Vector2.FromAngle(i*Mathf.Tau/16)*radius).ToArray(),color);
    }
    protected void InkLine(Vector2 a,Vector2 b,Color color,float width,bool aa)
    {
        if(!Recording) DrawLine(a,b,color,width,aa);
        else InkPolyline([a,b],color,width,aa);
    }
    protected void InkPolyline(Vector2[] points,Color color,float width,bool aa)
    {
        if(!Recording) DrawPolyline(points,color,width,aa);
        else Emit(new Line2D{Points=points,DefaultColor=color,Width=width,Antialiased=aa});
    }
    protected void InkArc(Vector2 center,float radius,float start,float end,int count,Color color,float width,bool aa)
    {
        if(!Recording) DrawArc(center,radius,start,end,count,color,width,aa);
        else InkPolyline(Enumerable.Range(0,count).Select(i=>center+Vector2.FromAngle(Mathf.Lerp(start,end,i/(count-1f)))*radius).ToArray(),color,width,aa);
    }
    protected void InkSetTransformMatrix(Transform2D t)
    {
        if(!Recording) DrawSetTransformMatrix(t);
        else _basis=t;
    }
    protected void InkTextureRect(Texture2D texture,Rect2 rect,bool tile,Color tint)
    {
        if(!Recording) DrawTextureRect(texture,rect,tile,tint);
        else Emit(new Sprite2D {Name="Tower",Texture=texture,Centered=false,Modulate=tint,
            Transform=new Transform2D(_basis.X/texture.GetWidth(),_basis.Y/texture.GetHeight(),_basis.Origin)});
    }
}
