using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static ThreeKingdom.Battle.BattleUnitTypes;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleTerrainType;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private const int CrossingEnergy=5;
    private sealed class Crossing
    {
        public bool West {get;set;}
        public int Lane {get;set;}
        public int Start {get;set;}
        public int Length {get;set;}
        public bool Fill {get;set;}
        public bool FromOutside {get;set;}
        public string Team {get;set;}="";
        public int Steps {get;set;}
        public int Done {get;set;}
        public bool Complete => Done>=Steps;
        public Vector2I Grid(int i)=>West?new(Start+i,Lane):new(Lane,Start+i);
        public bool Contains(Vector2I g)=>(West?g.Y:g.X)==Lane && (West?g.X:g.Y)>=Start && (West?g.X:g.Y)<Start+Length;
        public Crossing Copy()=>(Crossing)MemberwiseClone();
    }

    private sealed class Materials
    {
        public int Wood {get;set;}=12;
        public int Stone {get;set;}=12;
        public Materials Copy()=>(Materials)MemberwiseClone();
    }

    private sealed class SiegeWorks
    {
        public Materials Attack {get;set;}=new();
        public Materials Defense {get;set;}=new();
        public List<Crossing> Sites {get;set;}=new();
        public SiegeWorks Copy()=>new(){Attack=Attack.Copy(),Defense=Defense.Copy(),Sites=Sites.Select(s=>s.Copy()).ToList()};
    }

    private SiegeWorks _works=new();
    private Materials StockFor(BattleOccupantInfo u)=>IsDefenderPiece(u)?_works.Defense:_works.Attack;
    private Crossing? CrossingAt(Vector2I g)=>_works.Sites.FirstOrDefault(s=>s.Contains(g));
    private BattleCellData WorkCell(Vector2I g)=>_mapData!.GetCell(g.X,g.Y);
    private static bool IsCrossingOrder(WorkerWorkAction w)=>w is WorkerWorkAction.Timber or WorkerWorkAction.Fill or WorkerWorkAction.ClearWorks;
    private sealed record WorkQuote(Crossing Site,int Wood,int Stone,string Reason)
    {
        public bool Allowed=>Reason.Length==0;
    }

    // Only a perpendicular bank-to-bank strip of the authored ditch can be worked.
    private WorkQuote? QuoteCrossing(BattleOccupantInfo unit,Vector2I g,WorkerWorkAction order)
    {
        if(_ditch is not {} plan || _mapData==null || !IsCrossingOrder(order) || unit.HitPoints<=0 ||
           unit.TroopType!=TroopWorker || _selectedUnitGrid is not { Level:0 } source ||
           !IsWithinMap(g) || WorkCell(g).Terrain!=Moat || OnDeck(g)) return null;
        bool west=IsNorthWestSceneVariant();
        int lane=west?g.Y:g.X;
        int v=west?g.X:g.Y;
        if(lane==12 || lane<plan.Start || lane>plan.End || v is <10 or >12) return null;
        var site=CrossingAt(g);
        bool clearing=order==WorkerWorkAction.ClearWorks;
        bool fill=order==WorkerWorkAction.Fill;
        int wood=0,stone=0;
        if(site==null)
        {
            if(clearing) return null;
            site=new(){West=west,Lane=lane,Start=v,Length=1,Fill=fill,Team=unit.TeamName};
            while(site.Start>10 && WorkCell(site.Grid(-1)).Terrain==Moat) site.Start--;
            while(site.Start+site.Length<=12 && WorkCell(site.Grid(site.Length)).Terrain==Moat) site.Length++;
            foreach(var bank in new[]{site.Grid(-1),site.Grid(site.Length)})
            {
                var c=WorkCell(bank);
                if(c.BlocksMovement || c.Terrain is Mountain or River or Moat or Bridge) return null;
            }
            site.FromOutside=source.Grid==site.Grid(site.Length);
            site.Steps=site.Length+(fill && !plan.IsDry?1:0);
            wood=site.Length*(fill?(plan.IsDry?0:1):2);
            stone=fill?site.Length*(plan.IsDry?1:2):0;
        }
        else if(site.Complete || (!clearing && (site.Fill!=fill || site.Team!=unit.TeamName))) return null;
        if(!((source.Grid==site.Grid(-1) && g==site.Grid(0)) ||
             (source.Grid==site.Grid(site.Length) && g==site.Grid(site.Length-1)))) return null;
        var stock=StockFor(unit);
        string reason=stock.Wood<wood || stock.Stone<stone ? "short" :
            HasUnitActed(unit) || unit.Energy<CrossingEnergy || IsMessed(unit) || !IsCurrentTurnPiece(unit) ? "spent" : "";
        return new(site,wood,stone,reason);
    }

    private bool AdvanceCrossing(BattleOccupantInfo unit,Vector2I g,WorkerWorkAction order)
    {
        if(QuoteCrossing(unit,g,order) is not { Allowed:true } q ||
            !TryGetCurrentOccupantAtGrid(_selectedUnitGrid!.Value,unit,out var current) || current!=unit) return false;
        var s=q.Site;
        if(order==WorkerWorkAction.ClearWorks)
        {
            // Abandon our own site, or dismantle an opponent's unfinished works from the far bank.
            if(!_works.Sites.Remove(s)) return false;
            AppendBattleLog(unit,"Action",$"{FormatLogUnit(unit)} {g} "+BattleText("ui.works.cleared","Site cleared. Materials lost."));
        }
        else
        {
            if(s.Done==0)
            {
                var stock=StockFor(unit);
                stock.Wood-=q.Wood;
                stock.Stone-=q.Stone;
                _works.Sites.Add(s);
            }
            s.Done++;
            if(s.Complete)
            {
                for(int i=0;i<s.Length;i++)
                {
                    var c=WorkCell(s.Grid(i));
                    c.BlocksMovement=false;
                    if(s.Fill)
                    {
                        c.Terrain=Road;
                        c.GroundAtlasCoords=new(1,0);
                    }
                    else
                    {
                        c.Terrain=Bridge;
                        c.IsWoodenBridge=c.HasBridgeVisual=true;
                        c.BridgeHealth=c.BridgeMaxHealth=BattleCellData.WoodenBridgeMaxDurability;
                        c.BridgeAtlasSourceId=8;
                        c.BridgeAtlasCoords=Vector2I.Zero;
                        c.BridgeFlipHorizontally=s.West;
                        c.BridgeRestoresToRiver=c.IsBridgeUnderConstruction=false;
                    }
                }
            }
            AppendBattleLog(unit,"Action",$"{FormatLogUnit(unit)} {g} "+SiteProgress(s)+" · "+StockText(unit));
        }
        RefreshWorkerObjectLayers();
        return true;
    }

    private int DamageTimber(Crossing s,int damage)
    {
        int hit=0;
        for(int i=0;i<s.Length;i++) hit=_mapData!.ApplyBridgeDamage(s.Grid(i),damage);
        if(hit>0 && !WorkCell(s.Grid(0)).HasBridgeHealth)
        {
            _works.Sites.Remove(s);
            RescueBridgeOccupants(s.Length,span:s);
            AppendBattleLog(GetCurrentTurnSideName(),"Destroy",BattleText("ui.works.lost","Timber crossing destroyed."));
        }
        return hit;
    }

    private bool RepairTimber(Crossing s,BattleOccupantInfo unit,Vector2I g)
    {
        if(HasUnitActed(unit) || _workerWorkAction!=WorkerWorkAction.General ||
            (unit.TroopType!=TroopWorker && !BattleBridgeSystem.CanEmergencyRepair(unit))) return false;
        int amount=unit.TroopType==TroopWorker?WorkerBridgeRepairAmount:BattleBridgeSystem.EmergencyRepairAmount;
        int hp=0;
        for(int i=0;i<s.Length;i++) hp=BattleBridgeSystem.ApplyRepair(WorkCell(s.Grid(i)),amount);
        if(hp>0) ShowRepairPopup(ToGroundGridKey(g),hp);
        return hp>0;
    }

    private string WorkName(WorkerWorkAction w)=>BattleText("ui.works."+w,w.ToString());
    private string StockText(BattleOccupantInfo u)=>BattleFormat("ui.works.stock","Wood {0} · Stone {1}",StockFor(u).Wood,StockFor(u).Stone);
    private string SiteProgress(Crossing s)=>BattleFormat("ui.works.progress","{0} {1}/{2}",
        WorkName(s.Fill?WorkerWorkAction.Fill:WorkerWorkAction.Timber),s.Done,s.Steps);
    private string WorkHint(WorkQuote q,WorkerWorkAction w,BattleOccupantInfo u)
    {
        var detail=w==WorkerWorkAction.ClearWorks ? BattleText("ui.works.remove","No refund") :
            BattleFormat("ui.works.cost","Wood {0} · Stone {1} · {2} energy per step",q.Wood,q.Stone,CrossingEnergy)+"\n"+
            BattleText(q.Site.Fill?"ui.works.heavy":"ui.works.light","Load limit");
        return SiteProgress(q.Site)+"\n"+detail+"\n"+StockText(u)+
            (q.Allowed?"":"\n"+BattleText("ui.works."+q.Reason,"Unavailable"));
    }

    private readonly Dictionary<WorkerWorkAction,Button> _crossingButtons=new();
    private void SetupCrossingButtons()
    {
        if(_crossingButtons.Count!=0) return;
        var parent=_workButton!.GetParent();
        foreach(var order in new[]{WorkerWorkAction.Timber,WorkerWorkAction.Fill,WorkerWorkAction.ClearWorks})
        {
            var button=new Button { Name=order+"Button",Visible=false,CustomMinimumSize=_workButton.CustomMinimumSize,Theme=_workButton.Theme };
            parent.AddChild(button);
            parent.MoveChild(button,1+_crossingButtons.Count);
            _crossingButtons.Add(order,button);
            button.Pressed+=()=>BeginWorkSelection(order);
        }
    }

    private void RefreshCrossingButtons(bool command)
    {
        foreach(var (order,button) in _crossingButtons)
        {
            button.Hide();
            if(!command || _ditch==null || _selectedUnit is not { TroopType:TroopWorker } unit ||
                _selectedUnitGrid is not {} grid) continue;
            var quote=GetOrthogonalNeighbors(grid.Grid).Select(g=>QuoteCrossing(unit,g,order)).FirstOrDefault(q=>q!=null);
            if(quote==null) continue;
            button.Disabled=!quote.Allowed;
            button.Text=WorkName(order)+" ("+CrossingEnergy+")"+
                (order==WorkerWorkAction.ClearWorks?"":$"  {quote.Site.Done}/{quote.Site.Steps}");
            button.TooltipText=WorkHint(quote,order,unit);
            button.Show();
        }
    }

    private void AppendCrossingInfo(StringBuilder builder,Vector2I grid)
    {
        if(_ditch==null) return;
        if(CrossingAt(grid) is {} s)
        {
            builder.AppendLine(SiteProgress(s)+" · "+FormatTeamName(s.Team));
            builder.AppendLine(BattleText(!s.Complete?"ui.works.blocked":s.Fill?"ui.works.heavy":"ui.works.light","Crossing"));
        }
        if(_selectedUnit is { TroopType:TroopWorker } u)
        {
            if(_commandMode==BattleCommandMode.WorkSelect && QuoteCrossing(u,grid,_workerWorkAction) is {} q)
                builder.AppendLine(WorkHint(q,_workerWorkAction,u));
            else builder.AppendLine(StockText(u));
        }
    }
}
