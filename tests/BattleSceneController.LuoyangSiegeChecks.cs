#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ThreeKingdom.Data;
using ThreeKingdom.Core;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    internal async Task CheckWorks(int id,Func<string,Task> shot)
    {
        void Assert(bool ok,string why) { if(!ok) throw new Exception($"BF9C {id} {why}"); }
        bool west=IsNorthWestSceneVariant();
        Vector2I At(int u,int v)=>west?new(v,u):new(u,v);
        var original=CreateBattleSaveData();
        var worker=GetAllBattlePieces().First(p=>p.Occupant.TroopType==BattleUnitTypes.TroopWorker).Occupant;
        _currentTurnSide=IsDefenderPiece(worker)?BattleTurnSide.TeamB:BattleTurnSide.TeamA;
        _isFieldAiRoundStarted=true;
        _isTurnBannerActionLocked=false;
        int possible=0;
        for(int u=0;u<25;u++)
        for(int v=10;v<=12;v++)
        {
            var g=At(u,v);
            _selectedUnitGrid=ToGroundGridKey(At(u,v+1));
            var q=QuoteCrossing(worker,g,WorkerWorkAction.Fill);
            if(q==null) continue;
            Assert(u!=12 && WorkCell(g).Terrain==BattleTerrainType.Moat && q.Allowed,"terrain");
            possible++;
        }
        Assert(possible>0,"no crossing");
        _selectedUnitGrid=null;
        if(id is not (1 or 9 or 17 or 29 or 30)) return;
        var line=Enumerable.Range(10,3).Select(v=>At(10,v)).Where(g=>WorkCell(g).Terrain==BattleTerrainType.Moat).ToArray();
        var outer=ToGroundGridKey(At(10,10+line.Length));
        var inner=ToGroundGridKey(At(10,9));
        var target=ToGroundGridKey(line.Last());
        void ReadyWorker(bool enemy=false)
        {
            _isTurnBannerActionLocked=false;
            _isFieldAiRoundStarted=true;
            _currentTurnSide=enemy?BattleTurnSide.TeamB:BattleTurnSide.TeamA;
            _actedByMarkerThisRound.Clear();
            var p=GetAllBattlePieces().First(p=>p.Occupant.TroopType==BattleUnitTypes.TroopWorker);
            worker=p.Occupant with { Energy=10,TeamName=GetCurrentTurnSideName() };
            var bank=enemy?inner:outer;
            Assert(_occupantsByGrid.Move(p.Grid,p.Occupant,bank,worker),"place");
            worker.Marker!.Position=GetMarkerPosition(bank);
            _selectedUnitGrid=_selectedGridKey=bank;
            _selectedGrid=bank.Grid;
            _selectedUnit=worker;
        }
        bool Act(WorkerWorkAction w,bool enemy=false)=>TryExecuteBattleActionIntent(
            new BattleActionIntent(BattleActionKind.Work,enemy?inner:outer,enemy?ToGroundGridKey(line.First()):target,WorkOrder:w),worker);
        void Reload()=>ApplyBattleSaveData(JsonSerializer.Deserialize<BattleSaveData>(CreateCampaignBattleSnapshot(),BattleSaveJsonOptions)!);
        ReadyWorker();
        ShowCommandMenu(new Vector2(32,190));
        var button=_crossingButtons[WorkerWorkAction.Fill];
        Assert(button.Visible && !button.Disabled && button.TooltipText.Length>12,"preview");
        if(id is 9 or 30) await shot("Orders");
        button.EmitSignal(Button.SignalName.Pressed);
        Assert(_workableGrids.Contains(target),"highlight");
        _selectedGrid=target.Grid;
        _selectedGridKey=target;
        Assert(TryExecuteSelectedBattleAction(BattleActionKind.Work),"fill");
        Assert(!Act(WorkerWorkAction.Fill) && _selectedUnit!.Energy==5,"duplicate");
        int paid=_works.Attack.Stone;
        Assert(paid==12-line.Length*(_ditch!.Value.IsDry?1:2),"price");
        if(!_works.Sites.Single().Complete)
        {
            Assert(line.All(g=>WorkCell(g).BlocksMovement),"unfinished");
            await shot("Works");
            Reload();
            Assert(_works.Attack.Stone==paid && _works.Sites.Single().Done==1,"resume");
            var saved=CreateBattleSaveData();
            ReadyWorker();
            Assert(Act(WorkerWorkAction.ClearWorks) && _works.Sites.Count==0 && _works.Attack.Stone==paid,"cancel");
            ApplyBattleSaveData(saved);
            ReadyWorker(true);
            Assert(!Act(WorkerWorkAction.Fill,true) && Act(WorkerWorkAction.ClearWorks,true) &&
                _works.Sites.Count==0 && _works.Attack.Stone==paid,"contest");
            ApplyBattleSaveData(saved);
            for(int i=0;i<4 && !_works.Sites.Single().Complete;i++)
            {
                ReadyWorker();
                Assert(Act(WorkerWorkAction.Fill),"continue");
            }
        }
        Reload();
        Assert(line.All(g=>WorkCell(g).Terrain==BattleTerrainType.Road && !WorkCell(g).BlocksMovement) &&
            _works.Attack.Stone==paid,"road");
        await shot("Road");
        void Loads(bool heavy)
        {
            foreach(var troop in new[]{BattleUnitTypes.TroopInfantry,BattleUnitTypes.TroopCavalry,BattleUnitTypes.TroopSupplyCart,
                BattleUnitTypes.TroopRam,BattleUnitTypes.TroopLadder,BattleUnitTypes.TroopCatapult})
            {
                bool light=troop is BattleUnitTypes.TroopInfantry or BattleUnitTypes.TroopCavalry;
                _selectedUnit=worker with { TroopType=troop,Category=light?BattleUnitTypes.CategoryUnit:BattleUnitTypes.CategorySiegeEngine };
                Assert(CanEnterCell(outer,target,WorkCell(target.Grid))==(heavy || light),"load "+troop);
            }
        }
        Loads(true);
        ApplyBattleSaveData(original);
        ReadyWorker();
        _works.Attack.Wood=0;
        Assert(!Act(WorkerWorkAction.Timber) && _works.Sites.Count==0,"short");
        _works.Attack.Wood=12;
        for(int i=0;i<line.Length;i++)
        {
            ReadyWorker();
            Assert(Act(WorkerWorkAction.Timber),"timber");
        }
        Reload();
        Assert(line.All(g=>WorkCell(g).IsWoodenBridge) && _works.Attack.Wood==12-line.Length*2,"wood");
        await shot("Timber");
        Loads(false);
        Assert(DamageBridge(line[0],200)==200 && line.All(g=>WorkCell(g).BridgeHealth==400),"damage");
        ReadyWorker();
        Assert(Act(WorkerWorkAction.General) && line.All(g=>WorkCell(g).BridgeHealth==600),"repair");
        Assert(DamageBridge(line[0],600)==600 && line.All(g=>WorkCell(g).BlocksMovement) && _works.Sites.Count==0,"break");
        ReadyWorker();
        Assert(Act(WorkerWorkAction.Timber),"rebuild");
        ApplyBattleSaveData(original);
        GD.Print($"BF9C PASS {id} width {line.Length}");
    }

    internal async Task CheckDrawbridge(int id,Func<string,Task> shot)
    {
        void Check(bool ok,string step) { if(!ok) throw new Exception($"Drawbridge {id} {step}"); }
        Check((_drawbridge==null)==DitchFor(id).IsDry,"classification");
        if(_drawbridge==null) return;
        var original=CreateBattleSaveData();
        var hinge=DeckGrid(0);
        var length=_drawbridge.Length;
        var cells=Enumerable.Range(0,length).Select(DeckGrid).ToArray();
        BattleCellData Cell(Vector2I g)=>_mapData!.GetCell(g.X,g.Y);
        void Reload()=>ApplyBattleSaveData(JsonSerializer.Deserialize<BattleSaveData>(CreateCampaignBattleSnapshot(),BattleSaveJsonOptions)!);
        void SelectGuard()
        {
            _isTurnBannerActionLocked=false;
            _isFieldAiRoundStarted=true;
            _currentTurnSide=BattleTurnSide.TeamB;
            var guards=GetAllBattlePieces().Where(p=>AtWinch(p.Grid,p.Occupant)).ToArray();
            Check(guards.Length>0,"guard");
            _selectedUnitGrid=_selectedGridKey=guards[0].Grid;
            _selectedGrid=guards[0].Grid.Grid;
            _selectedUnit=guards[0].Occupant;
        }
        SelectGuard();
        var energy=_selectedUnit!.Energy;
        ShowCommandMenu(new Vector2(40,160));
        Check(_winchButton is {Visible:true,Disabled:false},"button "+WinchBlock(_selectedUnitGrid!.Value,_selectedUnit));
        if(id==13) await shot("Controls");
        _winchButton!.EmitSignal(Button.SignalName.Pressed);
        Check(_deck!.ZIndex>_luoWall!.ZIndex,"raised deck behind wall");
        Check(_drawbridge.Raised && cells.All(g=>Cell(g).BlocksMovement) && _selectedUnit!.Energy==energy-5,"raise");
        if(id==9)
        {
            Check(_commandMenu!.Visible && _moveButton is {Visible:true,Disabled:false} &&
                _winchButton.Disabled && !HasUnitActed(_selectedUnit!),"follow-up menu");
            await shot("WinchCommands");
            HideCommandMenu();
        }
        Check(!TryExecuteSelectedBattleAction(BattleActionKind.ToggleDrawbridge),"repeat");
        bool detailed=id is 9 or 13 or 18 or 30;
        if(detailed)
        {
            async Task WaitLift(float goal,bool up)
            {
                for(int i=0;i<300 && (up?_deck!.Lift<goal:_deck!.Lift>goal);i++)
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                Check(up?_deck!.Lift>=goal:_deck!.Lift<=goal,"animation");
            }
            await WaitLift(.43f,true);
            await shot("Lift");
            await WaitLift(1,true);
            await shot("Raised");
            Reload();
            SelectGuard();
            Check(_drawbridge!.Raised && _deck!.Lift==1 && _drawbridge.LastTurn==_turnNumber,"save raised");
            if(id==9)
            {
                var raised=CreateBattleSaveData();
                var guard=_selectedUnit!;
                var source=_selectedUnitGrid!.Value;
                Check(guard.Energy==energy-5 && IsPlayerControllableCurrentTurnPiece(guard) &&
                    !TryExecuteSelectedBattleAction(BattleActionKind.ToggleDrawbridge),"reload commands");
                ShowUnitMenu(source);
                _moveButton!.EmitSignal(Button.SignalName.Pressed);
                var target=_movableGrids.First(g=>g.Level==2 && GetManhattanDistance(g.Grid,source.Grid)==1);
                bool finished=false;
                Check(TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move,source,target),
                    guard,()=>finished=true),"move after raise");
                for(int frame=0;frame<180 && !finished;frame++)
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                Check(finished && GetAllBattlePieces().Any(p=>p.Grid==target && p.Occupant.Marker==guard.Marker &&
                    p.Occupant.Energy<guard.Energy) && _drawbridge.Raised,"move cost and destination");
                Check(_commandTargetLevel==null && _inspectionLevel==0 &&
                    _moveLevelButton is {Visible:true,Disabled:false} &&
                    _moveLevelButton.Text==BattleText("ui.battle.pick_ground","Ground L0   |   Switch to Wall L2"),
                    "restore ground inspector after movement");
                await shot("WinchMove");
                ApplyBattleSaveData(raised);
                SelectGuard();
            }
            _turnNumber++;
            _actedByMarkerThisRound.Clear();
            Check(TryExecuteSelectedBattleAction(BattleActionKind.ToggleDrawbridge),"lower");
            if(id==9) Check(_selectedUnit!.Energy==0 && HasUnitActed(_selectedUnit),"exhausted after lowering");
            await WaitLift(0,false);
            Check(_deck!.ZIndex<_luoWall!.ZIndex,"lowered deck depth");
            await shot("Lowered");
            Check(cells.All(g=>!Cell(g).BlocksMovement),"open");
            ApplyBattleSaveData(original);
            var ram=GetAllBattlePieces().First(p=>p.Occupant.TroopType==BattleUnitTypes.TroopRam);
            Check(_occupantsByGrid.Move(ram.Grid,ram.Occupant,ToGroundGridKey(hinge),ram.Occupant),"place");
            SelectGuard();
            var reason=WinchBlock(_selectedUnitGrid!.Value,_selectedUnit!);
            Check(reason=="occupied","occupied "+reason+" energy "+_selectedUnit!.Energy);
            DamageBridge(hinge,900);
            Check(GetAllBattlePieces().Any(p=>p.Occupant.Marker==ram.Occupant.Marker && !OnDeck(p.Grid.Grid)
                && p.Occupant.HitPoints<ram.Occupant.HitPoints),"rescue");
            ApplyBattleSaveData(original);
            SelectGuard();
            Check(TryExecuteSelectedBattleAction(BattleActionKind.ToggleDrawbridge),"raise again");
        }
        var cat=GetAllBattlePieces().First(p=>p.Occupant.TroopType==BattleUnitTypes.TroopCatapult).Occupant;
        var targets=CalculateAttackableGrids(ToGroundGridKey(DeckGrid(3)),cat).ToArray();
        Check(targets.Contains(ToGroundGridKey(hinge)) && !cells.Skip(1).Any(g=>targets.Contains(ToGroundGridKey(g))),"aim");
        ApplyStructureAttackDamage(cat,ToGroundGridKey(hinge),0,HitCue.Strike);
        Check(cells.All(g=>Cell(g).BridgeHealth==200),"damage "+Cell(hinge).BridgeHealth);
        ApplyStructureAttackDamage(cat,ToGroundGridKey(hinge),0,HitCue.Strike);
        Check(cells.All(g=>Cell(g).BlocksMovement && Cell(g).Terrain==BattleTerrainType.Moat),"collapse");
        if(id is 13 or 30) await shot("Broken");
        BattleOccupantInfo Worker()=>GetAllBattlePieces().First(p=>p.Occupant.TroopType==BattleUnitTypes.TroopWorker).Occupant;
        if(detailed)
        {
            var worker=Worker();
            var source=GetAllBattlePieces().First(p=>p.Occupant==worker).Grid;
            var bank=ToGroundGridKey(DeckGrid(length));
            Check(_occupantsByGrid.Move(source,worker,bank,worker),"worker placement");
            _currentTurnSide=IsDefenderPiece(worker)?BattleTurnSide.TeamB:BattleTurnSide.TeamA;
            _selectedUnit=worker;
            _selectedUnitGrid=bank;
            BeginWorkSelection(WorkerWorkAction.General);
            _selectedGrid=cells.Last();
            _selectedGridKey=ToGroundGridKey(cells.Last());
            Check(_workableGrids.Contains(_selectedGridKey.Value) && TryExecuteSelectedBattleAction(BattleActionKind.Work),"worker action");
            Check(!CanRestoreDeck(Worker(),cells.Last()),"repeat repair");
            Reload();
            _actedByMarkerThisRound.Clear();
        }
        else Check(ApplyWorkerWork(Worker(),cells.Last(),Cell(cells.Last()),out _),"start rebuild");
        Check(cells.All(g=>Cell(g).BlocksMovement && Cell(g).BridgeHealth==450),"save repair");
        if(id is 13 or 30) await shot("Repair");
        Check(ApplyWorkerWork(Worker(),hinge,Cell(hinge),out _) && cells.All(g=>!Cell(g).BlocksMovement),"reopen");
        if(detailed)
        {
            original.Drawbridge=null;
            ApplyBattleSaveData(original);
        }
        Check(_drawbridge is {Health:900,Raised:false},"migration");
        GD.Print($"BF9B PASS {id} length {length}");
    }

    internal string CheckRegion(int city,int tier,bool west,Action? verifyReload=null)
    {
        var map=_mapData!;
        var gate=GetConnectedGateGroup(west?new(7,12):new(11,7));
        var save=CreateBattleSaveData();
        var snapshot=JsonSerializer.Serialize(save.Cells,BattleSaveJsonOptions);
        var wall=_luoWall!;
        var label=GetNode<Label>("UiLayer/TopBar/TopBorder/TopHeaderRow/BattlePlaceLabel");
        if(gate.Count!=2 || save.Cells.Count!=625 || wall.West!=west || wall.Arms.Tier!=tier ||
            string.IsNullOrWhiteSpace(label.TooltipText) || label.Text.StartsWith("ui.") ||
            wall.Arms.City!=ThreeKingdom.Core.WorldRepository.HistoricalLocations().Single(c=>c.Id==city).Zh ||
            (city!=9 && (_fieldLayer?.Name!="RegionalSiege" || wall.Region!=BattleSurfaceLibrary.ForCity(city)!.Key)))
            throw new Exception($"Profile {city}, {tier}, {label.Text}, {wall.Arms}");
        ToggleGateGroup(gate);
        var plan=DitchFor(city);
        var cuts=save.Cells.Where(c=>c.Terrain==BattleTerrainType.Moat).ToArray();
        var spans=save.Cells.Where(c=>c.HasBridgeVisual).ToArray();
        if(_ditch!=plan || cuts.Length<5 || cuts.Any(c=>!c.BlocksMovement || c.DeploymentZone!=BattleDeploymentZone.None)
            || plan.IsDry!=(spans.Length==0) || spans.Any(c=>c.BridgeHealth<=0 || c.BlocksMovement || c.BridgeFlipHorizontally!=west))
            throw new Exception($"Invalid ditch {city} cuts={cuts.Length} spans={spans.Length}");
        Vector2I At(int u,int v)=>west ? new(v,u) : new(u,v);
        for(int v=10;v<=12;v++)
            if(map.GetCell(At(12,v).X,At(12,v).Y).BlocksMovement) throw new Exception($"Blocked {city} 12,{v}");
        for(int u=plan.Start;u<=plan.End;u++)
            if(u!=12 && !Enumerable.Range(10,3).Any(v=>map.GetCell(At(u,v).X,At(u,v).Y).BlocksMovement))
                throw new Exception($"Open ditch {city} at {u}");
        foreach(bool closeCenter in new[]{false,true})
        {
            var seen=new System.Collections.Generic.HashSet<Vector2I>();
            var queue=new System.Collections.Generic.Queue<Vector2I>();
            queue.Enqueue(gate.First());
            while(queue.TryDequeue(out var g))
            {
                if(closeCenter)
                {
                    int u=west?g.Y:g.X;
                    // Isolate the defended front. Natural paths beyond a short ditch are allowed.
                    if(u<plan.Start || u>plan.End || (u==12 && (west?g.X:g.Y) is >=10 and <=12)) continue;
                }
                if(!IsWithinMap(g) || map.GetCell(g.X,g.Y).IsBlockingStructure || !seen.Add(g)) continue;
                foreach(var d in new[]{Vector2I.Up,Vector2I.Down,Vector2I.Left,Vector2I.Right}) queue.Enqueue(g+d);
            }
            if(closeCenter)
            {
                if(seen.Any(p=>(west?p.X:p.Y)>=13)) throw new Exception("Unexpected flank crossing "+city);
                continue;
            }
            foreach(var engine in new[]{BattleUnitTypes.TroopRam,BattleUnitTypes.TroopCatapult,BattleUnitTypes.TroopLadder})
                if(!GetAllBattlePieces().Any(p=>p.Occupant.TroopType==engine && seen.Contains(new(p.Grid.X,p.Grid.Y))))
                    throw new Exception("Unreachable "+engine+" "+city);
            if(!seen.Any(p=>(west?p.X:p.Y)<4) || !seen.Any(p=>(west?p.X:p.Y)>21))
                throw new Exception("No gate route "+city);
        }
        ToggleGateGroup(gate);
        if(spans.Length>0)
        {
            var span=At(12,10);
            var c=map.GetCell(span.X,span.Y);
            foreach(var piece in GetAllBattlePieces())
                if(!BattleBridgeSystem.CanUnitTraverse(piece.Occupant,c)) throw new Exception("Bridge access "+city);
            DamageBridge(span,c.BridgeHealth);
            RefreshWorkerObjectLayers();
            if(!c.BlocksMovement || c.Terrain!=BattleTerrainType.Moat || c.HasBridgeVisual)
                throw new Exception("Bridge bed "+city);
            ApplyBattleSaveData(CreateBattleSaveData());
            if(_mapData!.GetCell(span.X,span.Y).Terrain!=BattleTerrainType.Moat)
                throw new Exception("Bridge bed reload "+city);
        }
        ApplyBattleSaveData(save);
        if(snapshot!=JsonSerializer.Serialize(CreateBattleSaveData().Cells,BattleSaveJsonOptions) ||
            _mapRoot!.GetChildren().Count(n=>n.Name=="RegionalSiege" || n.Name=="LuoyangPlain")!=1 ||
            _luoWall!.Arms.Tier!=tier)
            throw new Exception("Reload "+city);
        verifyReload?.Invoke();
        if(city!=9)
        {
            // Rebuild from a campaign city, independent of the drill selection.
            int[] populations=[20000,25000,45000,80000,12000];
            var place=WorldRepository.HistoricalLocations().Single(c=>c.Id==city);
            var world=new WorldState { Cities=[new CityData { Id=city,NameEn=place.En,NameZhHant=place.Zh,
                Population=populations[tier] }], ImperialCourt=tier==4?new ImperialCourtData { SeatCityId=city }:null };
            world.ActiveBattleCampaigns.Add(new ActiveBattleCampaignData { Id=1,TargetCityId=city,Stage=CampaignStage.CityBattle });
            CampaignRuntimeContext.Launch(world,1);
            try
            {
                _drillCity=0;
                _activeCampaign=CampaignRuntimeContext.GetActiveCampaign();
                // Rendering removes depth-sorted building tiles from ObjectLayer.
                // A campaign starts with the unmodified PackedScene layers.
                var fresh=GD.Load<PackedScene>(SceneFilePath).Instantiate<BattleSceneController>();
                try
                {
                    TileMapLayer Layer(string name)=>fresh.GetNode<TileMapLayer>("MapRoot/"+name+"Layer");
                    _mapData=BattleMapData.CreateFromTileMapLayers(Layer("Ground"),Layer("Moat"),Layer("Object"),
                        Layer("Castle"),Layer("Overlay"),ResolveScenarioDefinition());
                    PrepareSiegeRegion();
                    if(city==1)
                    {
                        var old=CreateBattleSaveData();
                        ApplyBattleSaveData(old);
                        if(_ditch!=null || _mapData!.Cells.Cast<BattleCellData>().Any(c=>c.Terrain==BattleTerrainType.Moat))
                            throw new Exception("Legacy siege changed");
                    }
                    PrepareCityDitch();
                    var mismatch=save.Cells.FirstOrDefault(c=>_mapData.GetCell(c.X,c.Y).Terrain!=c.Terrain);
                    if(GetSiegeHeraldry().Tier!=tier || GetSiegeHeraldry().City!=place.Zh || mismatch!=null)
                        throw new Exception($"Campaign {city} {GetSiegeHeraldry()} grid {mismatch?.X},{mismatch?.Y}");
                }
                finally { fresh.Free(); }
            }
            finally
            {
                _activeCampaign=null;
                CampaignRuntimeContext.Clear();
            }
        }
        return string.Join(",",save.Cells.Select(c=>c.Terrain));
    }

    private void CheckDeckAnchors(bool west)
    {
        for(int i=0;i<25;i++)
        {
            var g=west ? new Vector2I(7,i) : new Vector2I(i,7);
            var foot=ToGroundGridKey(g);
            var top=ToWallWalkGridKey(g);
            var ground=_groundLayer!.MapToLocal(g);
            var center=ground+Vector2.Up*128;
            if(GetMarkerPosition(top)!=GetMarkerPosition(foot)+Vector2.Up*128 || GetHighlightPosition(top)!=center ||
               GetHighlightPosition(foot)!=ground || PickLevel(center,2)!=top ||
               PickLevel(center+new Vector2(34,0),2)!=top || PickLevel(ground,0)!=foot)
                throw new Exception($"L2 anchor {top}");
            if(SideStairPeer(foot)==top && (PickLevel(center+Vector2.Down*10,2)!=top ||
               PickLevel(ground+Vector2.Down*10,0)!=foot))
                throw new Exception($"Stair icons {foot}");
        }
        var guards=GetAllBattlePieces().Where(p=>p.Grid.Level==2).ToArray();
        if(guards.Length==0 || guards.Any(p=>p.Occupant.Marker?.Position!=GetMarkerPosition(p.Grid) ||
            ResolvePointerGridKey(GetMarkerPosition(p.Grid))!=p.Grid))
            throw new Exception("L2 defender placement");
        foreach(var (key,silhouette) in _occludedUnitSilhouettesByGrid)
            if(silhouette.Position!=GetMarkerPosition(key) || silhouette.GetChildren().Any(c=>c is Line2D) ||
               ResolvePointerGridKey(silhouette.Position)!=key)
                throw new Exception($"Occluded ground unit {key}");
    }

    internal async Task CheckLuoSiege(bool west,bool classic,Func<string,float,int,Task> shot)
    {
        var gates = GetConnectedGateGroup(west ? new Vector2I(7,12) : new Vector2I(11,7));
        var saved = CreateBattleSaveData();
        string snapshot = JsonSerializer.Serialize(saved.Cells,BattleSaveJsonOptions);
        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("user://siege-cells.json"),snapshot);
        if (gates.Count != 2 || saved.Cells.Count != 625 || _castleDepthSpritesByGrid.Count != 25 ||
            !new[] { BattleUnitTypes.TroopRam,BattleUnitTypes.TroopLadder,BattleUnitTypes.TroopCatapult }
                .All(t => GetAllBattlePieces().Any(p => p.Occupant.TroopType == t)))
            throw new Exception("Missing siege cells or equipment");
        void Check(bool open,bool broken = false)
        {
            if ((_luoWall == null) != classic || _luoWall != null && _luoWall.West != west ||
                _castleDepthSpritesByGrid.Values.Any(s => s.Visible != classic) ||
                gates.Any(g => _mapData!.GetCell(g.X,g.Y).IsGateOpen != open ||
                    _mapData.GetCell(g.X,g.Y).IsBroken != broken ||
                    _mapData.GetCell(g.X,g.Y).IsBlockingStructure == open))
                throw new Exception($"Unexpected gate open={open}, broken={broken}");
        }
        Check(false);
        bool capital=FieldAtlas.IsCapital(SceneFilePath);
        if(capital)
        {
            // Both officers speak before the turn banner. Use elapsed time, not frame count.
            var deadline=Time.GetTicksMsec()+16000;
            if(OS.GetCmdlineUserArgs().Contains("--skip-opening"))
            {
                var line=0;
                int expected=west ? 2 : 1;
                bool showing=false;
                while(line<expected && Time.GetTicksMsec()<deadline)
                {
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    bool visible=_officerSpeechOverlay!.Visible;
                    if(visible && !showing) line++;
                    showing=visible;
                }
                if(line!=expected || _openingSkipHint?.IsVisibleInTree()!=true)
                    throw new Exception("Missing opening dialogue");
                await shot("opening",1,0);
                var before=_selectedGridKey;
                var point=west ? _officerSpeechOverlay!.GetGlobalRect().GetCenter() : GetViewportRect().GetCenter();
                foreach(bool pressed in new[]{true,false})
                {
                    using var click=new InputEventMouseButton {Position=point,GlobalPosition=point,
                        ButtonIndex=MouseButton.Left,Pressed=pressed};
                    GetViewport().PushInput(click,true);
                }
                if(_openingSpeechActive || _officerSpeechOverlay!.Visible || !IsTurnBannerInputLocked() ||
                   _selectedGridKey!=before) throw new Exception("Opening skip or click-through");
                int banner=_turnBannerSerial;
                await ToSignal(GetTree().CreateTimer(4.5),SceneTreeTimer.SignalName.Timeout);
                if(_turnBannerSerial!=banner || _officerSpeechOverlay.Visible || IsTurnBannerInputLocked())
                    throw new Exception("Opening resumed after skip");
                GD.Print("Opening skip PASS line ",line);
            }
            while(IsTurnBannerInputLocked() && Time.GetTicksMsec()<deadline)
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            if(IsTurnBannerInputLocked()) throw new Exception("Inspection blocked by turn banner");
        }
        await shot("closed",1,0);
        if(capital)
        {
            await shot("avenue",.88f,-7);
            await shot("residential",1.18f,-8);
            await shot("wards",.64f,-6);
            CheckDeckAnchors(west);
            var deck=ToWallWalkGridKey(west ? new Vector2I(7,19) : new Vector2I(19,7));
            var behind=ToGroundGridKey(west ? new Vector2I(5,17) : new Vector2I(17,5));
            void ClickLayer(Vector2 position,BattleGridKey? expected)
            {
                var screen=_groundLayer!.GetGlobalTransformWithCanvas()*position;
                using var click=new InputEventMouseButton { Position=screen, GlobalPosition=screen,
                    ButtonIndex=MouseButton.Left, Pressed=true };
                HandleMouseButton(click);
                if(_selectedGridKey!=expected || _selectedGrid!=expected?.Grid ||
                    (expected.HasValue && !BuildInfoText().Contains(expected.Value.ToString())))
                    throw new Exception($"Inspection expected {expected} got {_selectedGridKey}");
            }
            void Toggle(int level)
            {
                if(_moveLevelButton is not {Visible:true,Disabled:false}) throw new Exception("Missing selector");
                _moveLevelButton.EmitSignal(Button.SignalName.Pressed);
                if(_inspectionLevel!=level) throw new Exception("Unexpected inspection level");
            }
            var overlap=GetHighlightPosition(behind);
            var guard=GetAllBattlePieces().First(p=>p.Grid.Level==2 && gates.Contains(p.Grid.Grid));
            var soldier=GetAllBattlePieces().First(p=>p.Grid.Level==0 && p.Occupant.Marker is { Visible:true } &&
                p.Occupant.Category==BattleUnitTypes.CategoryUnit);
            if(_inspectionLevel!=0) throw new Exception("Default level");
            var worker=ToGroundGridKey(west ? new Vector2I(5,9) : new Vector2I(16,5));
            var workerPoint=GetHighlightPosition(worker);
            var above=ToWallWalkGridKey(west ? new Vector2I(7,11) : new Vector2I(18,7));
            ClickLayer(workerPoint,worker);
            if(_selectedUnit==null || _occludedUnitSilhouettesByGrid[worker].Modulate.A!=1)
                throw new Exception("Ground worker selection");
            await shot("workerGround",1,0);
            Toggle(2);
            ClickLayer(workerPoint,above);
            if(_occludedUnitSilhouettesByGrid[worker].Modulate.A>=1)
                throw new Exception("Ground worker not faded");
            await shot("workerWall",1,0);
            Toggle(0);
            ClickLayer(GetMarkerPosition(worker)+Vector2.Up*36,worker);
            if(_occludedUnitSilhouettesByGrid[worker].Modulate.A!=1)
                throw new Exception("Worker opacity not restored");
            // Put a real defender exactly over the worker, then reuse identical click points.
            var workerMarker=GetAllBattlePieces().Single(p=>p.Grid==worker &&
                p.Occupant.TroopType==BattleUnitTypes.TroopWorker).Occupant.Marker!;
            var guardMarker=guard.Occupant.Marker!;
            void PlaceGuard(BattleGridKey from,BattleGridKey to)
            {
                if(!_occupantsByGrid.Move(from,guard.Occupant,to,guard.Occupant))
                    throw new Exception($"Cannot place guard at {to}");
                guardMarker.Position=GetMarkerPosition(to);
                RefreshOccludedUnitSilhouettes();
            }
            ClickLayer(overlap,behind);
            PlaceGuard(guard.Grid,above);
            if(!guardMarker.Visible || guardMarker.Position!=_occludedUnitSilhouettesByGrid[worker].Position)
                throw new Exception("Expected overlapping sprites");
            foreach(var level in new[]{0,2,0})
            {
                if(_inspectionLevel!=level) Toggle(level);
                var expected=level==0 ? worker : above;
                foreach(var hitPoint in new[]{workerPoint,guardMarker.Position,guardMarker.Position+Vector2.Up*36})
                {
                    ClickLayer(hitPoint,expected);
                    if(_selectedUnitGrid!=expected || _selectedUnit?.Marker!=(level==0 ? workerMarker : guardMarker)
                        || _inspectionLevel!=level)
                        throw new Exception($"Wrong overlapping unit at {expected}");
                }
                await shot($"stackedL{level}",1,0);
                GD.Print($"Overlap PASS {expected} {_selectedUnit!.ShortLabel}");
            }
            PlaceGuard(above,guard.Grid);
            ClickLayer(overlap,behind);
            ClickLayer(overlap,behind);
            await shot("groundBehindWall",1,0);
            ClickLayer(GetMarkerPosition(guard.Grid),guard.Grid);
            if(_selectedUnit?.Marker!=guard.Occupant.Marker || _inspectionLevel!=0) throw new Exception("Guard override");
            await shot("guardOverride",1,0);
            ClickLayer(overlap,behind);
            Toggle(2);
            if(_selectedGridKey!=deck) throw new Exception("Switch to projected wall");
            ClickLayer(overlap,deck);
            ClickLayer(overlap,deck);
            await shot("wallOverlap",1,0);
            ClickLayer(GetHighlightPosition(ToGroundGridKey(new Vector2I(12,15))),null);
            ClickLayer(GetMarkerPosition(soldier.Grid),soldier.Grid);
            if(_selectedUnit?.Marker!=soldier.Occupant.Marker || _inspectionLevel!=2) throw new Exception("Ground override");
            ClickLayer(overlap,deck);
            _commandMode=BattleCommandMode.AttackSelect;
            _attackableGrids.Add(deck);
            _attackableGrids.Add(behind);
            ChooseTargetLevel(_attackableGrids);
            RefreshHighlights();
            if(ResolvePointerGridKey(overlap)!=deck) throw new Exception("Attack L2");
            Toggle(2);
            if(ResolvePointerGridKey(overlap)!=behind) throw new Exception("Attack L0");
            CancelCommandAction(true);
            RefreshHighlights();
            ClickLayer(overlap,deck);
            Toggle(0);
            if(_selectedGridKey!=behind) throw new Exception("Switch to projected ground");
            ClickLayer(overlap,behind);
            var target=ToWallWalkGridKey(west ? new Vector2I(7,13) : new Vector2I(13,7));
            _selectedGrid=guard.Grid.Grid;
            _selectedGridKey=guard.Grid;
            _commandMode=BattleCommandMode.MoveSelect;
            _movableGrids.Add(target);
            _movableGrids.Add(behind);
            _commandTargetLevel=2;
            RefreshHighlights();
            _moveLevelButton!.EmitSignal(Button.SignalName.Pressed);
            if(!IsVisibleMoveTarget(behind) || IsVisibleMoveTarget(target) || _selectedGridKey!=guard.Grid)
                throw new Exception("Move level switch changed selection");
            _moveLevelButton.EmitSignal(Button.SignalName.Pressed);
            if(!IsVisibleMoveTarget(target) || IsVisibleMoveTarget(behind))
                throw new Exception("Move level switch failed");
            _movableGrids.Remove(behind);
            ChooseTargetLevel(_movableGrids);
            RefreshHighlights();
            RefreshInfoPanel();
            RefreshCoordinateLabel();
            var point=GetHighlightPosition(target);
            if(ResolvePointerHighlightedGrid(point)!=target ||
               !_highlightDepthVisuals.Any(v=>v.Position==point) ||
               !_highlightDepthVisuals.Any(v=>v.Position==GetHighlightPosition(guard.Grid)) ||
               !BuildInfoText().Contains(FormatTerrain(BattleTerrainType.WallWalk)))
                throw new Exception("Wall top selection or movement highlight");
            await shot("deck",1.15f,0);
            ApplyBattleSaveData(saved);
            CheckDeckAnchors(west);
        }
        await shot("engines",.75f,5);
        await shot("city",.85f,-3);
        ToggleGateGroup(gates);
        Check(true);
        await shot("open",1.35f,0);
        ToggleGateGroup(gates);
        Check(false);
        if(!classic)
        {
            var wall=_luoWall!;
            wall.ShowHint(new Vector2(0,-124));
            var hint=wall.GetNode<Label>("CityHint");
            if(!hint.Visible || hint.Text!="Luoyang（洛陽）") throw new Exception("Missing bilingual hint");
            wall.ShowHint(new Vector2(0,-160));
            if(hint.Visible) throw new Exception("Plaque hint overlaps wall walk");
            wall.ShowHint(Vector2.Zero);
            if(hint.Visible) throw new Exception("Stale hint");
            foreach(var (pop,tier) in new[]{(20000,0),(25000,1),(45000,2),(80000,3)})
                if(SiegeHeraldry.Resolve(new CityData { NameZhHant="襄陽",Population=pop },null,null,false).Tier!=tier)
                    throw new Exception("Wrong plaque style");
            foreach(var c in ThreeKingdom.Core.WorldRepository.HistoricalLocations())
            {
                var data=new CityData { Id=c.Id,NameZhHant=c.Zh,NameEn=c.En };
                if(SiegeHeraldry.Resolve(data,null,null,false).City!=c.Zh || c.Zh.Length==0)
                    throw new Exception("Missing city "+c.Id);
            }
            var town=new CityData { NameZhHant="洛陽",NameEn="Luoyang",Population=90000 };
            var owner=new FactionData { MapColorHex="#20756c" };
            var ruler=new OfficerData();
            wall.Bind(()=>SiegeHeraldry.Resolve(town,owner,ruler,false));
            foreach(var (name,flag,hex) in new[]{("曹操","曹","214f9a"),("劉備","劉","176541"),("孫堅","孫","a6281f"),
                ("袁紹","袁","683782"),("張角","黃","ebbb32"),("諸葛雲","諸葛","20756c")})
            {
                ruler.NameZhHant=name;
                ruler.IsCustomRuler=name=="諸葛雲";
                wall.Sync();
                if(wall.Arms.Glyph!=flag || wall.Arms.City!="洛陽" || wall.Arms.Dye!=new Color(hex))
                    throw new Exception("Wrong heraldry "+name);
                if(flag is "孫" or "諸葛") await shot(flag=="孫"?"sun":"custom",1,0);
            }
            wall.Bind(GetSiegeHeraldry);
            var panel=_mapData!.GetCell(west?7:9,west?10:7);
            if(panel.Structure!=BattleStructureType.Wall) throw new Exception("Missing wall");
            panel.StructureMaxHealth=BattleCellData.GateMaxHealth;
            int previous=BattleCellData.GateMaxHealth;
            foreach(var hp in new[]{1351,1350,901,900,451,450,1,0})
            {
                int stage=hp switch { >1350=>0,>900=>1,>450=>2,>0=>3,_=>4 };
                _mapData.SetStructureHealth(panel.Grid,hp);
                ApplyGateGroupDamage(gates[0],previous-hp);
                previous=hp;
                wall.Sync();
                if(hp==0) _officerCaptureNotice?.Hide();
                if(wall.GateStage!=stage || LuoyangRampart.Stage(panel)!=stage || panel.IsBlockingStructure!=(hp>0))
                    throw new Exception("Unexpected damage at "+hp);
                if(hp%450==0) await shot("stage"+stage,1,0);
            }
            panel.StructureMaxHealth=panel.StructureHealth=0;
            wall.Sync();
            var breached=CreateBattleSaveData();
            RepairGate(gates[0],BattleCellData.GateMaxHealth);
            Check(false);
            ApplyBattleSaveData(breached);
            Check(true,true);
            if(_luoWall?.GateStage!=4) throw new Exception("Breach reload failed");
        }
        else ApplyGateGroupDamage(gates[0],BattleCellData.GateMaxHealth);
        Check(true,true);
        await shot("breach",1,0);
        if (RepairGate(gates[0],BattleCellData.GateMaxHealth) <= 0) throw new Exception("Gate repair failed");
        Check(false);
        ApplyBattleSaveData(saved);
        Check(false);
        if(capital) CheckDeckAnchors(west);
        if (JsonSerializer.Serialize(CreateBattleSaveData().Cells,BattleSaveJsonOptions) != snapshot)
            throw new Exception("Siege snapshot changed");
        await shot("restored",1,0);
    }
}
#endif
