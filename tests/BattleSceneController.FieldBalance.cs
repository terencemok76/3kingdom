#if DEBUG
using Godot;
using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Text.Json;
using System.Collections.Generic;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    internal void CheckThreeCampRules()
    {
        void Check(bool ok, string label)
        {
            if(!ok) throw new InvalidOperationException(SceneFilePath+" "+label);
        }
        var posts=_mapData!.Cells.Cast<BattleCellData>().Where(c=>c.IsDefenseOutpost).ToArray();
        Check(posts.Length==3 && posts.All(c=>c.DefenseOutpostOwner==BattleOutpostOwner.Defender &&
            _outpostOwnerFlagsByGrid.ContainsKey(c.Grid)), "flags");
        var legacy=posts.Select(BattleCellSaveData.FromCell).ToList();
        legacy[0].DefenseOutpostOwner=BattleOutpostOwner.Attacker;
        legacy[2].IsDefenseOutpost=false;
        legacy[2].Structure=BattleStructureType.None;
        legacy[2].DefenseOutpostOwner=BattleOutpostOwner.None;
        ApplySavedCells(legacy);
        Check(posts[0].DefenseOutpostOwner==BattleOutpostOwner.Attacker &&
            posts[2].IsDefenseOutpost && posts[2].DefenseOutpostOwner==BattleOutpostOwner.Defender,"legacy save");
        foreach(var side in new[]{BattleTurnSide.TeamA,BattleTurnSide.TeamB})
        for(int mask=0;mask<8;mask++)
        {
            _currentTurnSide=side;
            _attackerOutpostVictorySecured=false;
            for(int i=0;i<3;i++)
                posts[i].DefenseOutpostOwner=(mask&(1<<i))!=0?BattleOutpostOwner.Attacker:BattleOutpostOwner.Defender;
            ConfirmAttackerOutpostVictoryAtTurnEnd();
            bool expected=side==BattleTurnSide.TeamB && mask==7;
            Check(TryBuildBattleResultMessage(out _)==expected && _attackerOutpostVictorySecured==expected,"turn "+side+" "+mask);
        }
        _attackerOutpostVictorySecured=false;
        foreach(var c in posts)c.DefenseOutpostOwner=BattleOutpostOwner.Defender;
        var pieces=GetAllBattlePieces().ToArray();
        var sample=pieces.First(x=>IsFieldCombatUnit(x.Occupant)).Occupant;
        Check(IsFieldCombatUnit(sample with {OfficerName="",IsHidden=true}) &&
            !IsFieldCombatUnit(sample with {TroopType=TroopWorker}) &&
            !IsFieldCombatUnit(sample with {TroopCount=0}),"combat classification");
        bool removeDefender=FieldAtlas.IsWest(SceneFilePath);
        foreach(var (g,p) in pieces.Where(x=>IsDefenderTeam(x.Occupant)==removeDefender && IsFieldCombatUnit(x.Occupant)))
        {
            Check(!TryBuildBattleResultMessage(out _),"premature elimination");
            RemoveOccupant(g,p);
        }
        Check(!HasActiveBattleTeam(removeDefender) && HasActiveBattleTeam(!removeDefender) &&
            TryBuildBattleResultMessage(out _),"support only");
        GD.Print("THREE CAMPS PASS ",SceneFilePath);
    }

    // Run in an isolated headless process. Each worker owns its output folder.
    internal static async Task RunFieldBalance(SceneTree tree)
    {
        var args=OS.GetCmdlineUserArgs();
        int Arg(string name,int fallback)=>Array.IndexOf(args,name) is int i && i>=0?int.Parse(args[i+1]):fallback;
        bool three=args.Contains("--three-posts");
        bool fair=three || args.Contains("--fair");
        var plans=three ? JsonSerializer.Deserialize<int[][][]>(File.ReadAllText(
            ProjectSettings.GlobalizePath("res://tmpbuild/bf14c/scenarios.json"))) : null;
        int start=Arg("--start",0),end=Arg("--end",fair?768:192),step=Arg("--stride",1);
        if(start<0 || end>(fair?768:192) || step<1) throw new ArgumentOutOfRangeException();
        var seed=(uint)Arg("--seed",101);
        Engine.TimeScale=Arg("--speed",16);
        var dir=OS.GetEnvironment("APPDATA");
        if(fair) dir=Directory.CreateDirectory(Path.Combine(dir,"..",three?"three":"matches")).FullName;
        for(int i=start;i<end;i+=step)
        {
            int j=fair?i/4:i;
            bool defenseFirst=fair && i%2==1;
            if(fair) seed=i%4<2?101u:707u;
            int city=j/4+1;
            var option=FieldAtlas.Options(city).ElementAt(j/2%2);
            var path=FieldAtlas.DrillPath(city,j%2==1,option.Id);
            var file=Path.Combine(dir,fair?$"{i:D3}.json":$"{j:D3}-{seed}.json");
            if(File.Exists(file)) continue;
            if(fair)
            {
                try { File.Open(file+".lock",FileMode.CreateNew).Dispose(); }
                catch(IOException) when(File.Exists(file+".lock")) { continue; }
                if(File.Exists(file)) { File.Delete(file+".lock"); continue; }
            }
            GD.Print("TRIAL ",i," ",path);
            GD.Seed(seed);
            var b=GD.Load<PackedScene>(path).Instantiate<BattleSceneController>();
            tree.CurrentScene=null;
            tree.Root.AddChild(b);
            tree.CurrentScene=b;
            await b.FieldTrial(file,seed,Arg("--rounds",40),Arg("--frames",6),fair,defenseFirst,plans?[j]);
            if(fair) File.Delete(file+".lock");
            tree.CurrentScene=null;
            b.QueueFree();
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            GD.Print("DONE ",i);
        }
    }

    private void PrepareThreePosts(int[][] setup)
    {
        if(_mapData==null || setup.Length!=15) throw new InvalidDataException(SceneFilePath);
        foreach(var (grid,p) in GetAllBattlePieces().ToArray())
        {
            ApplyTeamTroopLoss(p,p.TroopCount);
            RemoveOccupant(grid,p);
        }
        int old=0;
        for(int y=0;y<BattleMapData.Height;y++)
        for(int x=0;x<BattleMapData.Width;x++)
        {
            var cell=_mapData.GetCell(x,y);
            if(!cell.IsDefenseOutpost) continue;
            old++;
            cell.IsDefenseOutpost=false;
            cell.Structure=BattleStructureType.None;
            cell.DefenseOutpostOwner=BattleOutpostOwner.None;
        }
        if(old!=3) throw new InvalidDataException("Expected three field posts");
        foreach(var q in setup.Take(3))
        {
            var cell=_mapData.GetCell(q[0],q[1]);
            if(cell.Structure!=BattleStructureType.None) throw new InvalidDataException("Occupied post");
            cell.Structure=BattleStructureType.Building;
            cell.IsDefenseOutpost=true;
            cell.DefenseOutpostOwner=BattleOutpostOwner.Defender;
        }
        var types=new[]{TroopInfantry,TroopSpearman,TroopArcher,TroopCavalry,TroopInfantry,TroopArcher};
        var officers=new[]{"Xiahou Yuan","Cao Hong","Zhang He","Cao Chun","Dong Zhuo","Li Jue"};
        for(int i=0;i<12;i++)
        {
            int k=i%6;
            var marker=new BattlePieceMarker {Name=$"Trial{i}"};
            GetNode("MapRoot/UnitLayer").AddChild(marker);
            var q=setup[3+i];
            CreateMarker(marker,new Vector2I(q[0],q[1]),$"T{i}",types[k],CategoryUnit,
                i<6?BattleTeamIdentity.AttackerName:BattleTeamIdentity.DefenderName,
                officers[k],types[k],4000,Colors.Red,Colors.White,
                moveRange:types[k]==TroopCavalry?6:4,attackRange:types[k]==TroopArcher?3:1);
        }
    }

    private async Task FieldTrial(string file,uint seed,int limit,int frames,bool fair,bool defenseFirst,int[][]? setup)
    {
        _debugPauseCampaignAi=true;
        _environmentSeed=seed;
        GD.Seed(seed);
        async Task Wait(int n)
        {
            for(int i=0;i<n;i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        var samples=new List<object>();
        var changes=new List<object>();
        int Mask()
        {
            int mask=0;
            if(setup!=null)
                for(int i=0;i<3;i++)
                    if(_mapData!.GetCell(setup[i][0],setup[i][1]).DefenseOutpostOwner==BattleOutpostOwner.Attacker)
                        mask|=1<<i;
            return mask;
        }
        int actions=0;
        void Snapshot()
        {
            var pieces=GetAllBattlePieces().Select(p=>new {id=p.Occupant.Marker?.Name.ToString(),
                a=IsAttackerPiece(p.Occupant),x=p.Grid.X,y=p.Grid.Y,n=p.Occupant.TroopCount,h=p.Occupant.HitPoints,
                type=p.Occupant.TroopType,officer=p.Occupant.OfficerName}).ToArray();
            samples.Add(new {turn=_turnNumber,side=_currentTurnSide.ToString(),actions,mask=Mask(),pieces});
        }
        await Wait(4);
        if(GetAllBattlePieces().Count()!=12) throw new Exception(SceneFilePath);
        if(setup!=null)
        {
            PrepareThreePosts(setup);
            if(defenseFirst) _currentTurnSide=BattleTurnSide.TeamB;
        }
        else if(fair)
        {
            foreach(var (grid,p) in GetAllBattlePieces().ToArray())
            {
                if(p.TroopType is not (TroopInfantry or TroopArcher or TroopSpearman))
                    RemoveOccupant(grid,p);
                else
                    ReplaceOccupantAtGrid(grid,p,p with {TroopCount=4000,HitPoints=4000,MaxHitPoints=4000});
            }
            if(GetAllBattlePieces().Count()!=6) throw new Exception("Unexpected fair roster");
            if(defenseFirst) _currentTurnSide=BattleTurnSide.TeamB;
        }
        int halves=0;
        while(!_isBattleFinished && _turnNumber<=limit)
        {
            for(int n=0;n<180 && IsTurnBannerInputLocked();n++) await Wait(1);
            if(IsTurnBannerInputLocked() || ++halves>limit*2+2) throw new Exception("Turn stalled "+SceneFilePath);
            _isFieldAiRoundStarted=true;
            _aiControlledSides=BattleAiControlledSides.Attacker|BattleAiControlledSides.Defender;
            Snapshot();
            int budget=GetAiActingBattlePieces().Count()*4+5;
            while(!_isBattleFinished && !HaveAllActingBattlePiecesActed())
            {
                if(--budget<0) throw new Exception("Action stalled "+SceneFilePath);
                int before=Mask();
                ExecuteOneAiAction();
                actions++;
                await Wait(frames);
                if(before!=Mask()) changes.Add(new {turn=_turnNumber,side=_currentTurnSide.ToString(),actions,before,after=Mask()});
                if(IsTurnBannerInputLocked()) break;
            }
            if(!_isBattleFinished && !IsTurnBannerInputLocked())
            {
                CompleteCurrentTurn();
            }
            // Count full pairs B/A for the cap. Keep outpost confirmation and upkeep on B.
            if(defenseFirst && !_isBattleFinished) _turnNumber=halves/2+1;
            await Wait(3);
        }
        Snapshot();
        bool a=HasActiveBattleTeam(false),d=HasActiveBattleTeam(true);
        string result=!_isBattleFinished?"limit":IsStandaloneMonthLimitReached?"month":
            !a&&!d?"draw":!a?"defense":!d?"attack":_attackerOutpostVictorySecured?"posts":"unknown";
        var logs=_battleLogs.Select(e=>new {t=e.Turn,s=e.TeamName,c=e.Category,m=e.Message});
        var record=new {map=SceneFilePath,seed,fair,defenseFirst,setup,changes,result,round=_turnNumber,actions,samples,logs};
        File.WriteAllText(file+".part",JsonSerializer.Serialize(record));
        File.Move(file+".part",file);
    }
}
#endif
