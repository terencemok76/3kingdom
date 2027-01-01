using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleResourcePaths;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private const int WinchEnergy=5;
    private sealed class DrawbridgeState
    {
        public int Length { get; set; }
        public int Health { get; set; }
        public bool Raised { get; set; }
        public bool Rebuilding { get; set; }
        public int LastTurn { get; set; }=-1;
        public DrawbridgeState Copy() => (DrawbridgeState)MemberwiseClone();
    }

    private DrawbridgeState? _drawbridge;
    private SiegeDrawbridge? _deck;
    private Button? _winchButton;
    private bool _deckWest;
    private Vector2I DeckGrid(int offset) => _deckWest ? new(10+offset,12) : new(12,10+offset);
    private bool OnDeck(Vector2I g) => _drawbridge is {} b &&
        (_deckWest ? g.Y : g.X)==12 && (_deckWest ? g.X : g.Y)-10 is >=0 and var i && i<b.Length;

    private void BindDrawbridge(DrawbridgeState? saved)
    {
        _deck=null;
        _drawbridge=null;
        if(_ditch is not { IsDry:false } || _mapData==null) return;
        _deckWest=IsNorthWestSceneVariant();
        // The original gate crossing occupies consecutive cells at depth 10..12.
        // Older BF9A saves can have independent damage or gaps in that line.
        var line=Enumerable.Range(0,3).Select(DeckGrid).Select(g=>_mapData.GetCell(g.X,g.Y))
            .TakeWhile(c=>c.Terrain is BattleTerrainType.Moat or BattleTerrainType.Bridge).ToArray();
        if(line.Length==0) return;
        var bridge=saved?.Length==line.Length ? saved.Copy() : new DrawbridgeState {
            Length=line.Length,Health=line.Min(c=>c.BridgeHealth),
            Rebuilding=line.Any(c=>c.IsBridgeUnderConstruction)
        };
        bridge.Health=Math.Clamp(bridge.Health,0,BattleCellData.BridgeMaxDurability);
        if(bridge.Health==0) { bridge.Raised=false; bridge.Rebuilding=false; }
        _drawbridge=bridge;
        SyncDrawbridge();
    }

    private void SyncDrawbridge(bool animate=false)
    {
        if(_drawbridge is not {} b || _mapData==null) return;
        bool intact=b.Health>0;
        for(int i=0;i<b.Length;i++)
        {
            var g=DeckGrid(i);
            var c=_mapData.GetCell(g.X,g.Y);
            c.Terrain=intact?BattleTerrainType.Bridge:BattleTerrainType.Moat;
            c.BridgeHealth=b.Health;
            c.BridgeMaxHealth=intact?BattleCellData.BridgeMaxDurability:0;
            c.HasBridgeVisual=intact;
            c.BridgeFlipHorizontally=intact && _deckWest;
            c.BridgeAtlasSourceId=intact?8:-1;
            c.BridgeAtlasCoords=intact?Vector2I.Zero:new(-1,-1);
            c.IsBridgeUnderConstruction=b.Rebuilding;
            c.IsDrawbridgeRaised=b.Raised;
            c.IsWoodenBridge=c.BridgeRestoresToRiver=false;
            c.BlocksMovement=!intact || b.Raised || b.Rebuilding;
        }
        _deck?.SetState(b.Raised,b.Health,b.Rebuilding,animate);
    }

    private void AddDrawbridge(Node2D root)
    {
        _deck=null;
        if(_drawbridge is not {} b) return;
        var art=BattleSurfaceLibrary.ForCity(MoatCity)!;
        _deck=new SiegeDrawbridge {Name="Drawbridge",ZIndex=5,Position=_groundLayer!.MapToLocal(DeckGrid(0))};
        root.AddChild(_deck);
        _deck.Configure(_deckWest,b.Length,art.Key);
        if(MoatCity is >=1 and <=48)
        {
            _deck.Planks=GD.Load<Texture2D>(LuoyangRampart.Finishes);
            _deck.TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        }
        _deck.SetState(b.Raised,b.Health,b.Rebuilding,false);
    }

    private bool AtWinch(BattleGridKey g,BattleOccupantInfo unit) =>
        _drawbridge!=null && unit.Category==CategoryUnit && IsDefenderPiece(unit) &&
        g.Level is 0 or 2 && (_deckWest?g.X:g.Y)==7 && Math.Abs((_deckWest?g.Y:g.X)-12)<=1;

    private string WinchBlock(BattleGridKey g,BattleOccupantInfo unit)
    {
        if(!AtWinch(g,unit) || _drawbridge is not {} b || !IsCurrentTurnPiece(unit) ||
            unit.HitPoints<=0 || IsMessed(unit) || !TryGetCurrentOccupantAtGrid(g,unit,out var current) ||
            current!=unit) return "guard";
        if(b.Health<=0 || b.Rebuilding) return "repair";
        if(b.LastTurn==_turnNumber) return "used";
        if(HasUnitActed(unit) || unit.Energy<WinchEnergy) return "spent";
        if(!b.Raised && GetAllBattlePieces().Any(p=>p.Grid.Level==0 && OnDeck(p.Grid.Grid))) return "occupied";
        return "";
    }

    private void SetupWinchButton()
    {
        if(_openGateButton==null || _winchButton!=null) return;
        var parent=_openGateButton.GetParent();
        _winchButton=new Button { Name="DrawbridgeButton", Visible=false,
            CustomMinimumSize=_openGateButton.CustomMinimumSize, Theme=_openGateButton.Theme };
        parent.AddChild(_winchButton);
        // Keep the bridge control in the four visible command rows at the gate.
        parent.MoveChild(_winchButton,1);
        _winchButton.Pressed+=()=>TryExecuteSelectedBattleAction(BattleActionKind.ToggleDrawbridge);
    }

    private void RefreshWinchButton(bool canCommand)
    {
        if(_winchButton==null) return;
        _winchButton.Hide();
        if(!canCommand || _selectedUnitGrid is not {} grid || _selectedUnit==null ||
            !AtWinch(grid,_selectedUnit)) return;
        var reason=WinchBlock(grid,_selectedUnit);
        _winchButton.Text=BattleText(_drawbridge!.Raised?"ui.deck.lower":"ui.deck.raise","Drawbridge");
        _winchButton.Disabled=reason.Length!=0;
        _winchButton.TooltipText=BattleText("ui.deck."+(reason.Length==0?"control":reason),"Drawbridge");
        _winchButton.Show();
    }

    private bool ToggleDrawbridge(BattleActionIntent intent,BattleOccupantInfo unit,Action? _)
    {
        var g=intent.SourceGrid;
        if(_drawbridge is not {} b || WinchBlock(g,unit)!="") return false;
        var operatorUnit=unit with { Energy=unit.Energy-WinchEnergy };
        ReplaceOccupantAtGrid(g,unit,operatorUnit);
        _selectedUnit=operatorUnit;
        // LastTurn locks the winch, not the guard's remaining commands.
        if(operatorUnit.Energy==0) MarkUnitActed(operatorUnit);
        else _patrolDirty=true;
        b.LastTurn=_turnNumber;
        b.Raised=!b.Raised;
        SyncDrawbridge(true);
        GameAudioController.Instance?.PlayGameplaySfx(b.Raised?[GateCloseSfxPath]:GateOpenSfxPaths);
        AppendBattleLog(operatorUnit,"Action",BattleFormat(b.Raised?"ui.deck.upLog":"ui.deck.downLog",
            "{0} operates the drawbridge.",FormatLogUnit(operatorUnit)));
        _commandMode=BattleCommandMode.None;
        _movableGrids.Clear();
        _attackableGrids.Clear();
        if(operatorUnit.Energy>0 && _commandMenu is { Visible:true } &&
           IsPlayerControllableCurrentTurnPiece(operatorUnit))
            ShowUnitMenu(g);
        else HideCommandMenu();
        RefreshInfoPanel();
        RefreshHighlights();
        return true;
    }

    private int DamageBridge(Vector2I g,int damage)
    {
        if(CrossingAt(g) is { Complete:true, Fill:false } span) return DamageTimber(span,damage);
        if(!OnDeck(g) || _drawbridge is not {} b) return _mapData!.ApplyBridgeDamage(g,damage);
        int hit=Math.Clamp(damage,0,b.Health);
        if(hit==0) return 0;
        b.Health-=hit;
        if(b.Health==0)
        {
            b.Raised=b.Rebuilding=false;
            AppendBattleLog(GetCurrentTurnSideName(),"Destroy",BattleText("ui.deck.collapse","Drawbridge destroyed."));
        }
        SyncDrawbridge();
        if(b.Health==0) RescueBridgeOccupants(b.Length);
        return hit;
    }

    private bool CanRestoreDeck(BattleOccupantInfo unit,Vector2I g)
    {
        if(!OnDeck(g) || _drawbridge is not {} b || b.Health>=BattleCellData.BridgeMaxDurability) return false;
        if(b.Raised && g!=DeckGrid(0)) return false;
        if(HasUnitActed(unit)) return false;
        return unit.TroopType==TroopWorker ||
            (b.Health>0 && !b.Rebuilding && BattleBridgeSystem.CanEmergencyRepair(unit));
    }

    private bool RestoreDeck(BattleOccupantInfo unit,Vector2I g)
    {
        if(!CanRestoreDeck(unit,g) || _drawbridge is not {} b) return false;
        int before=b.Health;
        int amount=unit.TroopType==TroopWorker ? WorkerBridgeRepairAmount : BattleBridgeSystem.EmergencyRepairAmount;
        b.Health=Math.Min(BattleCellData.BridgeMaxDurability,b.Health+amount);
        b.Rebuilding=(before==0 || b.Rebuilding) && b.Health<BattleCellData.BridgeMaxDurability;
        SyncDrawbridge();
        ShowRepairPopup(ToGroundGridKey(g),b.Health-before);
        AppendBattleLog(unit,"Action",BattleFormat("ui.deck.repairLog","Drawbridge +{0} HP",b.Health-before));
        return true;
    }

    private void RescueBridgeOccupants(int length,bool migrating=false, Crossing? span=null)
    {
        foreach(var (grid,unit) in GetAllBattlePieces().Where(p=>p.Grid.Level==0 &&
            (span==null ? OnDeck(p.Grid.Grid) : span.Contains(p.Grid.Grid)) &&
            p.Occupant.HitPoints>0).ToArray())
        {
            // Return survivors to their own bank. Never teleport attackers past the moat.
            int index=IsDefenderPiece(unit)?-1:length;
            var bank=span?.Grid(index) ?? DeckGrid(index);
            var along=(span?.West ?? _deckWest)?Vector2I.Down:Vector2I.Right;
            BattleGridKey? refuge=null;
            foreach(int offset in new[]{0,-1,1,-2,2})
            {
                var pos=bank+along*offset;
                if(!IsWithinMap(pos)) continue;
                var dest=ToGroundGridKey(pos);
                var c=_mapData!.GetCell(pos.X,pos.Y);
                if(c.BlocksMovement || c.HasBridgeHealth || c.Structure!=BattleStructureType.None || HasBlockingOccupant(dest)) continue;
                refuge=dest;
                break;
            }
            var survivor=unit;
            int lost=0;
            if(!migrating)
            {
                int damage=refuge==null?unit.HitPoints:Math.Max(1,unit.HitPoints/4);
                var loss=ApplyUnitCasualties(grid,unit,damage,NormalDamageKilledRatio,ignoresBuildingCover:true);
                survivor=loss.UpdatedTarget;
                lost=loss.ActualDamage;
            }
            else refuge??=ToGroundGridKey(bank);
            bool rescued=survivor.HitPoints>0 && refuge is {} destGrid &&
                _occupantsByGrid.Move(grid,survivor,destGrid,survivor);
            if(!migrating) AppendBattleLog(unit,"Hurt",BattleFormat(rescued?"ui.deck.rescued":"ui.deck.lost",
                "{0} lost {1} on the bridge.",FormatLogUnit(unit),lost));
            if(!rescued)
            {
                DestroyOccupantAfterDelay(grid,survivor,0.0,captureOfficer:true);
                continue;
            }
            var landed=refuge!.Value;
            if(survivor.Marker is {} marker)
            {
                marker.Position=GetMarkerPosition(landed);
                RegisterBattleDepthEntry(marker,landed,survivor.Category==CategorySiegeEngine?
                    BattleDepthRenderKind.SiegeEngine:BattleDepthRenderKind.Unit);
            }
            if(_selectedUnit==survivor) { _selectedUnitGrid=landed; _selectedGridKey=landed; _selectedGrid=landed.Grid; }
        }
        RefreshBattleDepthLayerOrder();
        RefreshOccludedUnitSilhouettes();
    }
}
