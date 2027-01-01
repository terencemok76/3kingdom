#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.UI;

public partial class FieldAtlasWindow : Node
{
    private async Task CheckDrills(bool west)
    {
        var t=new LocalizationService();
        t.Load();
        t.SetLanguage(OptionSettingsStore.LoadOrDefault().Language);
        var menu=GD.Load<PackedScene>("res://scenes/ui/system/GameStartMenu.tscn").Instantiate<GameStartMenuController>();
        AddChild(menu);
        menu.Initialize(t,new WorldRepository(localization:t),[]);
        menu.ShowMainMenu();
        var picker=(OptionButton)menu.FindChild("AtlasCity",true,false);
        var direction=(OptionButton)menu.FindChild("FieldDirection",true,false);
        direction.Select(west?1:0);
        var start=(Button)menu.FindChild("AtlasStart",true,false);
        var open=(Button)menu.FindChild("BattlePrototypeButton",true,false);
        int requested=0;
        menu.BattleRequested+=variant=>requested=variant.EndsWith(west?"_NW":"_NE")?FieldAtlas.DrillCity(variant):0;
        if(picker.ItemCount!=48 || start.Text.StartsWith("ui.")) throw new Exception("Atlas labels");
        foreach(int id in Enumerable.Range(1,48))
        {
            open.EmitSignal(Button.SignalName.Pressed);
            picker.Select(picker.GetItemIndex(id));
            if(!picker.Text.StartsWith($"{id:00}  ") || picker.Text.Contains("ui.") || !picker.IsVisibleInTree()) throw new Exception("Picker "+id);
            if(id==23)
            {
                for(int i=0;i<5;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();
                image.SaveJpg("user://atlas-menu.jpg");
            }
            start.EmitSignal(Button.SignalName.Pressed);
            if(requested!=id) throw new Exception("Selection "+id);
        }
        menu.QueueFree();
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
    }

    public override async void _Ready()
    {
        try
        {
            var tree=GetTree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            bool classic=OS.GetCmdlineUserArgs().Contains("--classic-fields");
            bool atlas=OS.GetCmdlineUserArgs().Contains("--atlas");
            var names=atlas ? FieldAtlas.Cities.Select(FieldAtlas.Key).ToArray() :
                new[]{"Luoyang","Hanzhong","Ye","Jinyang","Xiapi","Jianye","Xiangyang","Jiangling"};
            if(atlas && names.Length!=40) throw new Exception("Field count");
            bool west=OS.GetCmdlineUserArgs().Contains("--west");
            if(atlas || west) await CheckDrills(west);
            if(west) names=Enumerable.Range(1,48).Select(FieldAtlas.Key).ToArray();
            foreach(var name in names)
            {
                int id=Enumerable.Range(1,48).Single(i=>FieldAtlas.Key(i)==name);
                var battle=GD.Load<PackedScene>(FieldAtlas.DrillPath(id,west)).Instantiate<BattleSceneController>();
                tree.CurrentScene=null;
                tree.Root.AddChild(battle);
                tree.CurrentScene=battle;
                if(west)
                {
                    var east=GD.Load<PackedScene>(FieldAtlas.PathFor(id)).Instantiate<BattleSceneController>();
                    try { battle.CheckWestField(east); }
                    finally { east.Free(); }
                }
                var camera=battle.GetNode<Camera2D>("Camera2D");
                var map=battle.GetNode<Node2D>("MapRoot");
                var ground=map.GetNode<TileMapLayer>("GroundLayer");
                async Task Shot(string suffix,int x,int y,float zoom)
                {
                    camera.Zoom=Vector2.One*zoom;
                    for(int i=0;i<4;i++)
                    {
                        map.Position=camera.GlobalPosition-ground.MapToLocal(new(x,y))+new Vector2(-110,west?120:84)/zoom;
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    }
                    using var image=GetViewport().GetTexture().GetImage();
                    if(image.SaveJpg($"user://{name}{suffix}.jpg",.94f)!=Error.Ok) throw new Exception(name);
                }
                if(!atlas) await Shot("-full",12,12,.4f);
                await Shot("",12,12,west ? .35f : atlas ? .40f : .75f);
                var focus=name switch
                {
                    "Luoyang"=>new Vector2I(12,14), "Hanzhong"=>new(12,6),
                    "Ye"=>new(12,7), "Jinyang"=>new(11,9), "Xiapi"=>new(10,13),
                    "Jianye"=>new(5,8), "Xiangyang"=>new(12,11), _=>new(10,5)
                };
                if(west) focus=new Vector2I(focus.Y,24-focus.X);
                if(!atlas || west && id==9) await Shot("-focus",focus.X,focus.Y,1);
                battle.CheckFieldAtlas(name,classic);
                if(!atlas) await Shot("-near",12,9,1.35f);
                tree.CurrentScene=null;
                battle.QueueFree();
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            }
            GD.Print(west?"WEST PASS 48 ":atlas?"BF8 PASS 40 ":"BF7 PASS ",OS.GetUserDataDir());
            tree.Quit();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
#endif
