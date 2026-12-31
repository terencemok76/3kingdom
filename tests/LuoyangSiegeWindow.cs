#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.UI;

public partial class LuoyangSiegeWindow : Node
{
    private async Task CheckRegions(SceneTree tree)
    {
        var t=new LocalizationService();
        t.Load();
        t.SetLanguage(OptionSettingsStore.LoadOrDefault().Language);
        var menu=GD.Load<PackedScene>("res://scenes/ui/system/GameStartMenu.tscn").Instantiate<GameStartMenuController>();
        AddChild(menu);
        menu.Initialize(t,new WorldRepository(localization:t),[]);
        menu.ShowMainMenu();
        var city=(OptionButton)menu.FindChild("SiegeCity",true,false);
        var tier=(OptionButton)menu.FindChild("SiegeSize",true,false);
        var direction=(OptionButton)menu.FindChild("SiegeDirection",true,false);
        bool reverse=OS.GetCmdlineUserArgs().Contains("--reverse");
        var start=(Button)menu.FindChild("SiegeStart",true,false);
        var open=(Button)menu.FindChild("BattlePrototypeButton",true,false);
        string variant="";
        menu.BattleRequested+=v=>variant=v;
        if(city.ItemCount!=48 || direction.ItemCount!=2 || tier.ItemCount!=5) throw new Exception("Menu");
        async Task Capture(string name)
        {
            using var shot=GetViewport().GetTexture().GetImage();
            if(shot.SaveJpg($"user://{name}.jpg",.90f)!=Error.Ok) throw new Exception(name);
        }
        var choices=new System.Collections.Generic.List<BattleSceneController.LaunchOptions>();
        foreach(int id in Enumerable.Range(1,48).Concat(new[]{22,22,22,22,22}))
        {
            bool useWest=(id%2==0) ^ reverse;
            direction.Select(useWest?1:0);
            open.EmitSignal(Button.SignalName.Pressed);
            city.Select(city.GetItemIndex(id));
            city.EmitSignal(OptionButton.SignalName.ItemSelected,(long)city.Selected);
            if(!city.Text.StartsWith($"{id:00}  ") || city.Text.Contains("ui.") || direction.Text.StartsWith("ui.") ||
               tier.Disabled!=(id==9) || tier.Selected!=(id==9?4:2) && choices.Count<48)
                throw new Exception("Siege controls "+id);
            if(id!=9) tier.Select(choices.Count>=48?choices.Count-48:2);
            if(id==22 && choices.Count==21)
            {
                for(int i=0;i<5;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                await Capture("menu");
            }
            start.EmitSignal(Button.SignalName.Pressed);
            var selected=GameBootstrap.SiegeDrill(variant);
            if(selected==null || selected.DrillWest!=useWest || selected.DrillCity!=id || selected.DrillTier!=tier.Selected) throw new Exception(variant);
            choices.Add(selected);
        }
        menu.QueueFree();
        var maps=new System.Collections.Generic.HashSet<string>();
        var ranks=new System.Collections.Generic.HashSet<string>();
        for(int index=0;index<choices.Count;index++)
        {
            var choice=choices[index];
            int id=choice.DrillCity;
            bool west=choice.DrillWest;
            string key=index<48?$"Siege{id:00}":$"Tier{choice.DrillTier}";
            var scene=GD.Load<PackedScene>(FieldAtlas.SiegePath(west));
            var battle=scene.Instantiate<BattleSceneController>();
            BattleSceneController.PendingLaunchOptions=choice;
            tree.CurrentScene=null;
            tree.Root.AddChild(battle);
            tree.CurrentScene=battle;
            var camera=battle.GetNode<Camera2D>("Camera2D");
            var map=battle.GetNode<Node2D>("MapRoot");
            var ground=map.GetNode<TileMapLayer>("GroundLayer");
            camera.Zoom=Vector2.One*(index<48 ? .51f : .76f);
            for(int i=0;i<5;i++)
            {
                int depth=index<48?10:7;
                map.Position=camera.GlobalPosition-ground.MapToLocal(west?new(depth,13):new(12,depth))+new Vector2(-110,148);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            }
            await Capture(key);
            async Task Detail(string name)
            {
                camera.Zoom=Vector2.One*.92f;
                for(int n=0;n<5;n++)
                {
                    map.Position=camera.GlobalPosition-ground.MapToLocal(west?new(10,12):new(12,10))+new Vector2(-110,132);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                await Capture(name+id);
            }
            if(OS.GetCmdlineUserArgs().Contains("--works")) await battle.CheckWorks(id,Detail);
            else if(index<48) await battle.CheckDrawbridge(id,Detail);
            (index<48?maps:ranks).Add(battle.CheckRegion(id,choice.DrillTier,west));
            tree.CurrentScene=null;
            battle.QueueFree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
        }
        if(maps.Count!=48 || ranks.Count!=5) throw new Exception($"Maps {maps.Count} tiers {ranks.Count}");
        GD.Print("BF9 PASS 48 cities, 5 sizes ",OS.GetUserDataDir());
        tree.Quit();
    }

    public override async void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            bool west = args.Contains("--west");
            var tree = GetTree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            if(args.Contains("--regions")) { await CheckRegions(tree); return; }
            var scene = GD.Load<PackedScene>(west ? "res://scenes/battle/BattleSceneNorthWest.tscn" :
                "res://scenes/battle/BattleScene.tscn");
            var battle = scene.Instantiate<BattleSceneController>();
            if(args.Contains("--moat")) battle.ScenarioType=BattleScenarioType.MoatSiegeBattle;
            // Scene setup resolves directional scenario resources from CurrentScene.
            tree.CurrentScene = null;
            tree.Root.AddChild(battle);
            tree.CurrentScene = battle;
            var camera = battle.GetNode<Camera2D>("Camera2D");
            var map = battle.GetNode<Node2D>("MapRoot");
            var ground = map.GetNode<TileMapLayer>("GroundLayer");
            async Task Shot(string name,float zoom,int distance)
            {
                camera.Zoom = Vector2.One*zoom;
                var focus = west ? new Vector2I(7+distance,13) : new Vector2I(12,7+distance);
                map.Position = camera.GlobalPosition-ground.MapToLocal(focus)+new Vector2(-110,zoom>1 ? 206 : 155);
                for (int i=0;i<5;i++)
                {
                    map.Position = camera.GlobalPosition-ground.MapToLocal(focus)+new Vector2(-110,zoom>1 ? 206 : 155);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SaveJpg($"user://{name}.jpg",.96f) != Error.Ok) throw new Exception(name);
            }
            await battle.CheckLuoSiege(west,args.Contains("--classic-luoyang"),Shot);
            GD.Print("BF6 PASS ",OS.GetUserDataDir());
            tree.Quit();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
#endif
