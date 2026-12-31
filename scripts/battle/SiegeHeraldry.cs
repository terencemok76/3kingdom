using Godot;
using System;
using System.Globalization;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.Battle;

internal readonly record struct SiegeHeraldry(string City,string English,int Tier,string Glyph,Color Dye)
{
    internal static SiegeHeraldry Resolve(CityData? city,FactionData? faction,OfficerData? ruler,bool court)
    {
        if(city==null) return new("洛陽","Luoyang",4,"董",new Color("204c93"));
        string zh=city.NameZhHant.Trim();
        if(zh.Length==0) zh=city.Name.Trim();
        if(zh.Length==0) zh=city.NameEn.Trim();
        string name=ruler?.NameZhHant.Trim() ?? "";
        if(name.Length==0) name=ruler?.Name.Trim() ?? "";
        if(name.Length==0) name=faction?.NameZhHant.Trim() ?? "";
        if(name.Length==0) name=faction?.NameEn.Trim() ?? "";
        string surname=new[]{"司馬","諸葛","夏侯","公孫","皇甫","太史","歐陽","上官","慕容","令狐","宇文","尉遲"}
            .FirstOrDefault(s=>name.StartsWith(s,StringComparison.Ordinal)) ??
            (name.Length==0 ? "守" : StringInfo.GetNextTextElement(name));
        var fallback=faction==null ? new Color("385a79") : new Color(ThreeKingdom.Map.MapController.DefaultFactionColor(faction.Id));
        var color=string.IsNullOrWhiteSpace(faction?.MapColorHex) ? fallback : Color.FromString(faction.MapColorHex,fallback);
        if(ruler?.IsCustomRuler!=true)
        {
            if(faction?.NameZhHant.Contains("黃巾")==true || name is "張角" or "張寶" or "張梁")
                (surname,color)=("黃",new Color("ebbb32"));
            else color=surname switch {
                "曹"=>new Color("214f9a"), "劉"=>new Color("176541"),
                "孫"=>new Color("a6281f"), "袁"=>new Color("683782"), _=>color };
        }
        // The campaign has no administrative rank field. Population bands affect art only.
        int tier=court || zh=="洛陽" ? 4 : city.Population switch { >=80000=>3, >=45000=>2, >=25000=>1, _=>0 };
        return new(zh,city.NameEn.Trim(),tier,surname,color);
    }
}

public partial class BattleSceneController
{
    private SiegeHeraldry GetSiegeHeraldry()
    {
        if(_activeCampaign!=null && CampaignRuntimeContext.World is { } world && world.GetCity(_activeCampaign.TargetCityId) is { } city)
        {
            var owner=world.GetFaction(city.OwnerFactionId>0 ? city.OwnerFactionId : _activeCampaign.DefenderFactionId);
            var ruler=owner==null ? null : world.GetOfficer(owner.RulerOfficerId);
            var arms=SiegeHeraldry.Resolve(city,owner,ruler,world.ImperialCourt?.SeatCityId==city.Id);
            if(owner!=null && ruler?.IsCustomRuler!=true && world.StoryId=="yellow_turban_rebellion" &&
                world.StoryId==StoryContent.Current.Scenario && owner.Id==StoryContent.Current.Rules.RebelFaction)
                return arms with { Glyph="黃", Dye=new Color("ebbb32") };
            return arms;
        }
        var drill=SiegeHeraldry.Resolve(null,null,null,false);
        if(_drillCity is >0 and <=48 and not 9)
        {
            if(_drillArms is {} cached) return cached;
            var location=WorldRepository.HistoricalLocations().Single(c=>c.Id==_drillCity);
            drill=drill with { City=location.Zh, English=location.En, Tier=_drillTier };
            _drillArms=drill;
        }
        return drill;
    }
}

// Redraw only the small cloth and smoke layer while the wall itself is stationary.
internal partial class GateStandards : Sprite2D
{
    internal SiegeHeraldry Arms;
    internal int Damage;
    internal bool West;
    internal readonly System.Collections.Generic.List<Vector2> Dust=[];
    private float _time;
    private float _next;

    public override void _Process(double delta)
    {
        _time+=(float)delta;
        if(_time<_next) return;
        _next=_time+.042f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach(int side in new[]{-1,1})
        {
            bool fallen=Damage==4;
            float slope=West?-.5f:.5f;
            var root=new Vector2(side*103,side*103*slope-(fallen?3:141));
            float lean=fallen ? side*1.33f : side*Damage*.054f;
            DrawSetTransform(root,lean);
            float h=fallen?69:(side*slope>0?223:124);
            var tip=Vector2.Up*h;
            DrawLine(Vector2.Zero,tip,new Color("412615"),5,true);
            DrawLine(new(1,0),tip+Vector2.Right,new Color("ce9253"),1.7f,true);
            DrawColoredPolygon([tip+new Vector2(-5,2),tip+new Vector2(0,-12),tip+new Vector2(5,2)],new Color("f5c35c"));
            float phase=fallen?0:_time*4+side*.6f;
            Vector2 Cloth(int i,float y)
            {
                float x=i/12f;
                float wave=Mathf.Sin(phase-5*x)*x;
                float tear=Damage>0 && i>=9 ? ((i*7)%5)*Damage*1.55f : 0;
                return tip+new Vector2(side*(2+x*53+wave*2),6+x*6+wave*5+y*(55-tear));
            }
            for(int i=0;i<12;i++)
            {
                var dye=Arms.Dye.Darkened(.12f+.13f*Mathf.Sin(phase-i*.55f)+.09f*Damage);
                DrawColoredPolygon([Cloth(i,0),Cloth(i+1,0),Cloth(i+1,1),Cloth(i,1)],dye);
                foreach(float y in new[]{.06f,.92f})
                    DrawLine(Cloth(i,y),Cloth(i+1,y),new Color("f2c571"),1.6f,true);
            }
            int size=Arms.Glyph.Length>1?19:30;
            var ink=Arms.Dye.Luminance>.52f?new Color("331e0d"):new Color("ffe59b");
            var p=Cloth(6,.5f)+new Vector2(-23,size*.34f);
            DrawStringOutline(ThemeDB.FallbackFont,p,Arms.Glyph,HorizontalAlignment.Center,46,size,3,new Color("221711"));
            DrawString(ThemeDB.FallbackFont,p,Arms.Glyph,HorizontalAlignment.Center,46,size,ink);
            DrawSetTransformMatrix(Transform2D.Identity);
        }
        foreach(var origin in Dust)
        {
            for(int j=0;j<14;j++)
            {
                float t=(_time*.41f+j/14f)%1;
                var pt=origin+new Vector2(Mathf.Sin(j*17+t*4)*10+t*25,-t*125);
                DrawCircle(pt,10+t*18,new Color(.20f,.17f,.14f,.44f*(1-t)),true,-1,true);
            }
        }
    }
}
