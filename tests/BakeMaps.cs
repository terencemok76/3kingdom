#if DEBUG
using Godot;
using System;
using System.Linq;
using ThreeKingdom.Battle;

public partial class BakeMaps : Node
{
    public override async void _Ready()
    {
        var tree=GetTree();
        try
        {
            var args=OS.GetCmdlineUserArgs();
            bool bake=args.Contains("--bake-maps");
            int count=0;
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            foreach(int id in Enumerable.Range(1,48))
            {
                if(args.Contains("--pilot") && id!=9 || args.Contains("--rest") && id==9) continue;
                foreach(int tier in id==9?new[]{-1,4,5}:new[]{-1,2,0,1,3,4})
                {
                    var type=tier<0?BattleScenarioType.FieldBattle:BattleScenarioType.SiegeAssault;
                    bool opposite=args.Contains("--opposite");
                    if(opposite && (id==9 || tier<0)) continue;
                    string path=opposite?FieldAtlas.SiegePath(id%2!=0):
                        tier==5?FieldAtlas.SiegePath(true,id):FieldAtlas.Resolve(id,type,null);
                    ulong start=Time.GetTicksUsec();
                    var battle=GD.Load<PackedScene>(path).Instantiate<BattleSceneController>();
                    BattleSceneController.PendingLaunchOptions=new(type,true,DrillCity:tier<0?0:id,DrillTier:Math.Clamp(tier,0,4));
                    tree.CurrentScene=null;
                    tree.Root.AddChild(battle);
                    tree.CurrentScene=battle;
                    if(args.Contains("--profile"))
                        GD.Print("LOAD ",id," ",tier," ",Time.GetTicksUsec()-start," us, bytes ",OS.GetStaticMemoryUsage());
                    else battle.CheckOrBakeMap(bake);
                    count++;
                    tree.CurrentScene=null;
                    battle.QueueFree();
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                }
                GD.Print("MAP ",id," count ",count);
            }
            GD.Print("MAPS PASS ",count);
            tree.Quit();
        }
        catch(Exception e) {GD.PushError(e.ToString());tree.Quit(1);}
    }
}
#endif
