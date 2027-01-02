#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class FieldAtlasWindow : Node
{
    private async Task CheckDrills(bool west)
    {
        FieldAtlas.FieldMap[] sample = [new("retired",false,100),new("drill",true,0),
            new("river",true,3),new(FieldAtlas.DefaultMap,true)];
        var picks=Enumerable.Range(0,1024).Select(seed=>FieldAtlas.PickWeighted(sample,seed)).ToArray();
        if(picks.Any(m=>m!="river" && m!=FieldAtlas.DefaultMap) ||
           picks.Count(m=>m=="river") is <650 or >900 ||
           FieldAtlas.PickWeighted(sample[..2],0)!=FieldAtlas.DefaultMap)
            throw new Exception("Field weights");
        GD.Print("Field weights PASS ",picks.Count(m=>m=="river"),"/1024");
        var t=new LocalizationService();
        t.Load();
        t.SetLanguage(OS.GetCmdlineUserArgs().Contains("--english") ? GameLanguage.English : OptionSettingsStore.LoadOrDefault().Language);
        var menu=GD.Load<PackedScene>("res://scenes/ui/system/GameStartMenu.tscn").Instantiate<GameStartMenuController>();
        AddChild(menu);
        menu.Initialize(t,new WorldRepository(localization:t),[]);
        menu.ShowMainMenu();
        var picker=(OptionButton)menu.FindChild("AtlasCity",true,false);
        var direction=(OptionButton)menu.FindChild("FieldDirection",true,false);
        var maps=(OptionButton)menu.FindChild("FieldMap",true,false);
        var history=(PanelContainer)menu.FindChild("FieldHistory",true,false);
        var body=(Label)menu.FindChild("FieldHistoryBody",true,false);
        bool review=OS.GetCmdlineUserArgs().Contains("--histories");
        var seen=new System.Collections.Generic.HashSet<string>();
        async Task CheckHistory(int city,FieldAtlas.FieldMap option)
        {
            var key=option.HistoryKey;
            if (key==null || !seen.Add(key) || !history.IsVisibleInTree() ||
                body.Text!=t.T(key+".body")) throw new Exception($"Missing or stale history {city} {option.Id}");
            if (!review) return;
            for(int i=0;i<4;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var panel=history.GetParent().GetParent<Control>();
            var labels=history.FindChildren("*","Label",true,false).Cast<Label>().ToArray();
            if (labels.Length!=4 || !GetViewport().GetVisibleRect().Encloses(panel.GetGlobalRect()) ||
                labels.Any(l=>!history.GetGlobalRect().Encloses(l.GetGlobalRect()) ||
                    l.GetVisibleLineCount()<l.GetLineCount()) ||
                new[]{"title","source","body","design"}.Any(part=>{
                    string value=t.T(key+"."+part);
                    return string.IsNullOrWhiteSpace(value) || value.StartsWith("ui.") || !labels.Any(l=>l.Text==value);
                })) throw new Exception($"History text or bounds {key} {panel.GetGlobalRect()}");
            using var shot=GetViewport().GetTexture().GetImage();
            if(shot.SaveJpg($"user://history-{city:00}-{option.Id}.jpg",.92f)!=Error.Ok) throw new Exception(key);
        }
        direction.Select(west?1:0);
        var start=(Button)menu.FindChild("AtlasStart",true,false);
        var open=(Button)menu.FindChild("BattlePrototypeButton",true,false);
        int requested=0;
        string path="";
        menu.BattleRequested+=variant=>{
            requested=variant.EndsWith(west?"_NW":"_NE")?FieldAtlas.DrillCity(variant):0;
            path=FieldAtlas.DrillScene(requested,variant);
        };
        if(picker.ItemCount!=48 || start.Text.StartsWith("ui.")) throw new Exception("Atlas labels");
        foreach(int id in Enumerable.Range(1,48))
        {
            open.EmitSignal(Button.SignalName.Pressed);
            picker.Select(picker.GetItemIndex(id));
            picker.EmitSignal(OptionButton.SignalName.ItemSelected,picker.Selected);
            var choices=FieldAtlas.Options(id).ToArray();
            await CheckHistory(id,choices.Single(m=>m.Id==FieldAtlas.DefaultMap));
            if(maps.ItemCount!=choices.Length || maps.Visible!=(choices.Length>1) ||
               maps.GetItemMetadata(maps.Selected).AsString()!=FieldAtlas.DefaultMap)
                throw new Exception("Map list "+id);
            var campaign=new ActiveBattleCampaignData {TargetCityId=id,StartedYear=191,StartedMonth=4,SourceCityId=3};
            for(int seed=1;seed<=64;seed++)
            {
                campaign.Id=seed;
                string pick=FieldAtlas.PickMap(campaign);
                if(pick!=FieldAtlas.PickMap(campaign) ||
                   !choices.Any(m=>m.Id==pick && (m.Weight>0 || choices.All(c=>c.Weight==0))) ||
                   FieldAtlas.MapId(FieldAtlas.Resolve(id,BattleScenarioType.FieldBattle,null,pick))!=pick)
                    throw new Exception("Campaign selection "+id);
            }
            if(!picker.Text.StartsWith($"{id:00}  ") || picker.Text.Contains("ui.") || !picker.IsVisibleInTree()) throw new Exception("Picker "+id);
            if(id==23 || choices.Length>1)
            {
                for(int i=0;i<5;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();
                image.SaveJpg(choices.Length>1?$"user://maps-{id}.jpg":"user://atlas-menu.jpg");
            }
            start.EmitSignal(Button.SignalName.Pressed);
            if(requested!=id || path!=FieldAtlas.DrillPath(id,west)) throw new Exception("Selection "+id);
            foreach(var option in choices.Where(m=>m.Id!=FieldAtlas.DefaultMap))
            {
                menu.ReopenDrills();
                maps.Select(Array.IndexOf(choices,option));
                maps.EmitSignal(OptionButton.SignalName.ItemSelected,maps.Selected);
                await CheckHistory(id,option);
                if(id==9 && option.Id=="02_Ferry")
                {
                    for(int i=0;i<6;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    if(!history.IsVisibleInTree() || !body.Text.Contains(t.IsTraditionalChinese ? "洛水浮橋" : "pontoon bridge") ||
                        !history.GetGlobalRect().Encloses(body.GetGlobalRect()) ||
                        !menu.GetViewport().GetVisibleRect().Encloses(history.GetGlobalRect()))
                        throw new Exception("Ferry history missing or clipped");
                    GD.Print("Ferry history PASS ",west?"NW":"NE"," ",body.Text);
                    using var selected=GetViewport().GetTexture().GetImage();
                    selected.SaveJpg("user://ferry-menu.jpg",.95f);
                }
                start.EmitSignal(Button.SignalName.Pressed);
                if(path!=FieldAtlas.DrillPath(id,west,option.Id) || FieldAtlas.SceneCity(path)!=id ||
                   FieldAtlas.MapId(path)!=option.Id) throw new Exception("Map route "+path);
                menu.ReopenDrills();
                if(!history.Visible || body.Text!=t.T(option.HistoryKey+".body")) throw new Exception("History not restored");
                if(maps.GetItemMetadata(maps.Selected).AsString()!=option.Id || direction.Selected!=(west?1:0))
                    throw new Exception("Map return "+path);
                var battle=GD.Load<PackedScene>(path).Instantiate<BattleSceneController>();
                AddChild(battle);
                battle.CheckMapSnapshot(id,option.Id);
                battle.QueueFree();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                GD.Print("MAP PASS ",path);
            }
        }
        GD.Print("History PASS ",seen.Count," ",west?"NW":"NE"," ",t.IsTraditionalChinese?"zh":"en");
        menu.QueueFree();
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
    }

    private async Task CheckTooltips(bool west)
    {
        var tree = GetTree();
        var t = new LocalizationService();
        t.Load();
        int count = 0;
        foreach (int city in Enumerable.Range(1,48).OrderBy(i => i != 9))
        foreach (var map in FieldAtlas.Options(city))
        {
            var battle = GD.Load<PackedScene>(FieldAtlas.DrillPath(city,west,map.Id)).Instantiate<BattleSceneController>();
            tree.CurrentScene = null;
            tree.Root.AddChild(battle);
            tree.CurrentScene = battle;
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            foreach (var language in new[] { GameLanguage.TraditionalChinese, GameLanguage.English })
            {
                t.SetLanguage(language);
                battle.PreviewHeaderLanguage(language);
                await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                foreach (string name in new[] { "BattleTypeLabel", "BattlePlaceLabel" })
                {
                    var label = battle.GetNode<Label>("UiLayer/TopBar/TopBorder/TopHeaderRow/"+name);
                    if (name=="BattlePlaceLabel" && map.Id!=FieldAtlas.DefaultMap && map.TitleKey!=null && label.Text!=t.T(map.TitleKey))
                        throw new Exception($"Incorrect place {city} {map.Id} {language} {label.Text}");
                    if (label.MouseFilter != Control.MouseFilterEnum.Stop || map.HistoryKey == null ||
                        new[] { ".title", ".source", ".body", ".design" }.Any(s => !label.TooltipText.Contains(t.T(map.HistoryKey+s))))
                        throw new Exception($"Incorrect tooltip {city} {map.Id} {language} {name}");
                    if (city != 9 || map.Id != "02_Ferry" || DisplayServer.GetName()=="headless") continue;
                    for (int i=0; i<5; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var blocker = battle.GetNode<Control>("UiLayer/TurnInputBlocker");
                    var deadline = Time.GetTicksMsec()+20000;
                    while (blocker.Visible && Time.GetTicksMsec()<deadline)
                        await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    var pos = label.GetGlobalRect().GetCenter();
                    GetViewport().PushInput(new InputEventMouseMotion { Position=pos, GlobalPosition=pos, Relative=Vector2.One },true);
                    await ToSignal(tree.CreateTimer(0.85),SceneTreeTimer.SignalName.Timeout);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    var hovered = GetViewport().GuiGetHoveredControl();
                    GD.Print("Hover ",name," ",pos," ",hovered?.GetPath()," ",GetViewport().GetMousePosition());
                    using var image = GetViewport().GetTexture().GetImage();
                    image.SaveJpg($"user://{language}-{name}.jpg",.96f);
                    if (hovered != label) throw new Exception("Hover missed "+name);
                }
            }
            count++;
            tree.CurrentScene = null;
            battle.QueueFree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
        }
        GD.Print("Tooltip PASS ",count,west?" NW":" NE"," zh/en");
    }

    public override async void _Ready()
    {
        try
        {
            var tree=GetTree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            if(OS.GetCmdlineUserArgs().Contains("--three-camp-smoke"))
            {
                foreach(int city in new[]{4,29,41})
                foreach(bool westView in new[]{false,true})
                {
                    var path=FieldAtlas.DrillPath(city,westView,FieldAtlas.Options(city).Last().Id);
                    var battle=GD.Load<PackedScene>(path).Instantiate<BattleSceneController>();
                    tree.Root.AddChild(battle);
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    battle.CheckThreeCampRules();
                    battle.QueueFree();
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                }
                tree.Quit();
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--field-balance"))
            {
                await BattleSceneController.RunFieldBalance(tree);
                tree.Quit();
                return;
            }
            bool classic=OS.GetCmdlineUserArgs().Contains("--classic-fields");
            bool atlas=OS.GetCmdlineUserArgs().Contains("--atlas");
            var names=atlas ? FieldAtlas.Cities.Select(FieldAtlas.Key).ToArray() :
                new[]{"Luoyang","Hanzhong","Ye","Jinyang","Xiapi","Jianye","Xiangyang","Jiangling"};
            if(atlas && names.Length!=40) throw new Exception("Field count");
            bool west=OS.GetCmdlineUserArgs().Contains("--west");
            bool bf13d=OS.GetCmdlineUserArgs().Contains("--bf13d");
            bool bf13e=OS.GetCmdlineUserArgs().Contains("--bf13e");
            bool bf13f=OS.GetCmdlineUserArgs().Contains("--bf13f");
            bool bf13g=OS.GetCmdlineUserArgs().Contains("--bf13g");
            if(bf13g || bf13f || bf13e || bf13d || OS.GetCmdlineUserArgs().Contains("--bf13c"))
            {
                foreach(int city in Enumerable.Range(bf13g?13:bf13f?10:bf13e?7:bf13d?4:1,bf13g?36:3))
                foreach(var option in FieldAtlas.Options(city))
                foreach(bool turn in new[]{false,true})
                {
                    var path=FieldAtlas.DrillPath(city,turn,option.Id);
                    var battle=GD.Load<PackedScene>(path).Instantiate<BattleSceneController>();
                    tree.CurrentScene=null;
                    tree.Root.AddChild(battle);
                    tree.CurrentScene=battle;
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    if(turn)
                    {
                        var east=GD.Load<PackedScene>(FieldAtlas.DrillPath(city,false,option.Id)).Instantiate<BattleSceneController>();
                        try
                        {
                            battle.CheckWestField(east);
                            var original=((BattleScenarioDefinition)east.ScenarioDefinition!).UnitSpawnGrids;
                            var rotated=((BattleScenarioDefinition)battle.ScenarioDefinition!).UnitSpawnGrids;
                            foreach(var (key,g) in original)
                                if(rotated[key]!=new Vector2I(g.Y,24-g.X)) throw new Exception(path+" "+key);
                        }
                        finally { east.Free(); }
                    }
                    if(bf13d || bf13e || bf13f || bf13g) battle.CheckAuthoredFieldRoutes();
                    if(city==9 && option.Id==FieldAtlas.DefaultMap) battle.CheckLuoCrossing(false);
                    if(option.Id==FieldAtlas.DefaultMap) battle.CheckFieldAtlas(FieldAtlas.Key(city),false);
                    else if(city==9) battle.CheckFerry();
                    else battle.CheckNorthernField(city,option.Id);
                    GD.Print(bf13g?"BF13G PASS ":bf13f?"BF13F PASS ":bf13e?"BF13E PASS ":bf13d?"BF13D PASS ":"BF13C PASS ",path);
                    tree.CurrentScene=null;
                    battle.QueueFree();
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                }
                tree.Quit();
                return;
            }
            bool ferry=OS.GetCmdlineUserArgs().Contains("--ferry");
            bool hebei=OS.GetCmdlineUserArgs().Contains("--hebei");
            bool central=OS.GetCmdlineUserArgs().Contains("--central");
            bool huai=OS.GetCmdlineUserArgs().Contains("--huai");
            bool eastern=OS.GetCmdlineUserArgs().Contains("--eastern");
            bool jiangdong=OS.GetCmdlineUserArgs().Contains("--jiangdong");
            bool southern=OS.GetCmdlineUserArgs().Contains("--southern");
            bool garrisons=OS.GetCmdlineUserArgs().Contains("--garrisons");
            bool frontier=OS.GetCmdlineUserArgs().Contains("--frontier");
            bool relayShu=OS.GetCmdlineUserArgs().Contains("--relay-shu");
            bool jingzhou=OS.GetCmdlineUserArgs().Contains("--jingzhou");
            bool western=OS.GetCmdlineUserArgs().Contains("--western");
            bool northern=southern || garrisons || frontier || relayShu || jingzhou || western || jiangdong || eastern || huai || central || hebei || OS.GetCmdlineUserArgs().Contains("--northern");
            if(OS.GetCmdlineUserArgs().Contains("--tips"))
            {
                await CheckTooltips(west);
                tree.Quit();
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--histories"))
            {
                await CheckDrills(west);
                tree.Quit();
                return;
            }
            if(atlas || west || ferry || northern) await CheckDrills(west);
            if(west) names=Enumerable.Range(1,48).Select(FieldAtlas.Key).ToArray();
            if(ferry) names=["Luoyang"];
            if(northern) names=Enumerable.Range(southern?46:garrisons?42:frontier?38:relayShu?34:jingzhou?30:western?26:jiangdong?22:eastern?18:huai?14:central?10:hebei?5:1,southern?3:4).Select(FieldAtlas.Key).ToArray();
            foreach(var name in names)
            {
                int id=Enumerable.Range(1,48).Single(i=>FieldAtlas.Key(i)==name);
                string? mapId=northern ? FieldAtlas.Options(id).Single(m=>m.Id.StartsWith("02_")).Id : ferry?"02_Ferry":null;
                var battle=GD.Load<PackedScene>(FieldAtlas.DrillPath(id,west,mapId)).Instantiate<BattleSceneController>();
                tree.CurrentScene=null;
                tree.Root.AddChild(battle);
                tree.CurrentScene=battle;
                if(west)
                {
                    var east=GD.Load<PackedScene>(FieldAtlas.DrillPath(id,false,mapId)).Instantiate<BattleSceneController>();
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
                if(northern)
                {
                    battle.CheckNorthernField(id,mapId!);
                    await Shot("-full",12,12,.39f);
                    var site=id switch {
                        5=>new Vector2I(13,12), 6=>new(12,6), 7=>new(8,12),
                        11=>new(13,12), 12=>new(10,11), 13=>new(13,11),
                        14=>new(5,11), 15=>new(8,11), 16=>new(13,12), 17=>new(15,7),
                        46=>new(11,12), 47=>new(13,12), 48=>new(5,18),
                        42=>new(11,12), 43=>new(11,12), 44=>new(7,12), 45=>new(12,12),
                        38=>new(12,11), 39=>new(11,12), 40=>new(14,12), 41=>new(12,12),
                        34=>new(10,12), 35=>new(6,12), 36=>new(14,11), 37=>new(8,12),
                        30=>new(7,12), 31=>new(5,10), 32=>new(11,12), 33=>new(18,11),
                        26=>new(12,12), 27=>new(11,12), 28=>new(10,12), 29=>new(9,12),
                        22=>new(12,12), 23=>new(11,12), 24=>new(8,10), 25=>new(12,7),
                        18=>new(11,10), 19=>new(5,11), 20=>new(11,12), 21=>new(12,12), _=>new(12,12)
                    };
                    if (west) site=new(site.Y,24-site.X);
                    await Shot("-site",site.X,site.Y,1f);
                    tree.CurrentScene=null;
                    battle.QueueFree();
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    continue;
                }
                if(ferry)
                {
                    battle.CheckFerry();
                    await Shot("-full",12,12,.39f);
                    foreach(int x in new[]{8,13,17})
                        await Shot("-"+x,west?12:x,west?24-x:12,1f);
                    tree.CurrentScene=null;
                    battle.QueueFree();
                    await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    tree.Quit();
                    return;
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
            GD.Print(northern?$"Northern fields PASS {names.Length} ":west?"WEST PASS 48 ":atlas?"BF8 PASS 40 ":"BF7 PASS ",OS.GetUserDataDir());
            tree.Quit();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
#endif
