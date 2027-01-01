#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.UI;
using ThreeKingdom.Data;
using System.Text.Json;

public partial class LuoyangSiegeWindow : Node
{
    private static void CheckCampaignFacing()
    {
        var locale = new LocalizationService();
        locale.Load();
        var world = new WorldRepository(localization:locale)
            .LoadScenario("res://data/scenarios/story1_scenario.json", applyWorkshop:false)!;
        int east=0, westCount=0, random=0;
        foreach (var target in world.Cities)
        foreach (int sourceId in target.ConnectedCityIds)
        {
            var source=world.GetCity(sourceId)!;
            bool? direction=BattleCampaignCreationService.GeographicWest(source,target);
            if (target.ConnectedCityIds.Count==1 || source.MapX==target.MapX)
            {
                if (direction.HasValue) throw new Exception("Expected random approach "+target.Id);
                random++;
            }
            else if (source.MapX<target.MapX && direction==false) east++;
            else if (source.MapX>target.MapX && direction==true) westCount++;
            else throw new Exception($"Wrong approach {sourceId} to {target.Id}");
        }
        if (east==0 || westCount==0 || random<4) throw new Exception("Missing route coverage");
        GD.Print($"Campaign routes PASS NE={east} NW={westCount} random={random}");
        int count = 0;
        foreach (int city in Enumerable.Range(1,48))
        {
            var direct = new ActiveBattleCampaignData { TargetCityId=city, Stage=CampaignStage.CityBattle };
            if (FieldAtlas.CampaignPath(direct)!=FieldAtlas.SiegePath(city%2==0,city))
                throw new Exception("Direct siege "+city);
            foreach (bool west in new[]{false,true})
            foreach (var decision in new[]{PostFieldBattleDecision.ImmediateAssault,PostFieldBattleDecision.PrepareNextMonthSiege})
            {
                var campaign = new ActiveBattleCampaignData { TargetCityId=city, Stage=CampaignStage.FieldBattle,
                    BattleSnapshotJson=JsonSerializer.Serialize(new {FieldCityId=city,FieldWest=west}) };
                var path=FieldAtlas.CampaignPath(campaign);
                if(path!=FieldAtlas.DrillPath(city,west)) throw new Exception("Field "+city);
                FieldAtlas.RememberFieldFacing(campaign,path);
                campaign.AttackerWonFieldBattle=true;
                campaign.BattleSnapshotJson="";
                BattleCampaignService.ApplyPostFieldDecision(campaign,decision);
                campaign=JsonSerializer.Deserialize<ActiveBattleCampaignData>(JsonSerializer.Serialize(campaign))!;
                if(decision==PostFieldBattleDecision.PrepareNextMonthSiege)
                    BattleCampaignService.BeginNextCampaignMonth(campaign,191,5);
                var siege=FieldAtlas.SiegePath(west,city);
                if(campaign.Stage!=CampaignStage.CityBattle || FieldAtlas.CampaignPath(campaign)!=siege)
                    throw new Exception($"Siege {city} {west} {decision}");
                campaign.BattleSnapshotJson="{\"FieldWest\":false}";
                if(FieldAtlas.CampaignPath(campaign)!=siege) throw new Exception("Resume "+city);
                count++;
            }
        }
        GD.Print("Campaign facing PASS ",count," transitions, 48 direct");
    }
    private async Task CheckRegionalFronts(SceneTree tree,bool art)
    {
        int count=0;
        int[] samples=[1,10,11,22,26,30,36,46];
        // Keep the two shared C# Resource instances alive across scene teardown.
        // The stress run otherwise races cache lookups against .NET finalizers.
        var definitions=new[]{
            GD.Load<BattleScenarioDefinition>(BattleResourcePaths.NorthEastSiegeScenarioPath),
            GD.Load<BattleScenarioDefinition>(BattleResourcePaths.NorthWestSiegeScenarioPath)
        };
        var scenes=new[]{GD.Load<PackedScene>(FieldAtlas.SiegePath(false)),
                         GD.Load<PackedScene>(FieldAtlas.SiegePath(true))};
        var region=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--region="))?.Substring(9);
        foreach(int id in Enumerable.Range(1,48).Where(id=>id!=9))
        foreach(bool west in new[]{false,true})
        foreach(int tier in Enumerable.Range(0,5))
        {
            if(region!=null && BattleSurfaceLibrary.ForCity(id)?.Key!=region) continue;
            if(art && !(id==22 || tier==2 && samples.Contains(id))) continue;
            string key=$"{id:00}-{tier}-{(west?"NW":"NE")}";
            var battle=scenes[west?1:0].Instantiate<BattleSceneController>();
            BattleSceneController.PendingLaunchOptions=new(BattleScenarioType.SiegeAssault,true,
                DrillCity:id,DrillTier:tier,DrillWest:west);
            tree.CurrentScene=null;
            tree.Root.AddChild(battle);
            tree.CurrentScene=battle;
            var map=battle.GetNode<Node2D>("MapRoot");
            var ground=map.GetNode<TileMapLayer>("GroundLayer");
            void Verify()
            {
                var city=map.GetNode<Node2D>("RegionalSiege");
                var front=city.GetNode<Node2D>("Rampart");
                if(!city.HasMeta("regional_streets") || !front.HasMeta("finished_front") ||
                    city.GetChildren().Count(n=>n.Name.ToString().StartsWith("wards"))!=2+tier*2 ||
                    city.GetChildren().Count(n=>n.Name.ToString().StartsWith("District"))!=2*Math.Max(0,tier-1))
                    throw new Exception("Regional finish "+key);
                var along=new Vector2(west?-64:64,32);
                for(int i=0;i<=25;i++)
                {
                    int leaf=i-(west?12:11);
                    var panel=front.GetNodeOrNull<Node2D>(i==25?"Return":"Wall"+i);
                    if((leaf is 0 or 1)!=(panel==null)) throw new Exception($"Gate {key} {i}");
                    var actual=panel?.Position ?? along*(leaf-1);
                    var start=ground.MapToLocal(west?new(7,i):new(i,7))-new Vector2(along.X,0);
                    if(!(city.Transform*(front.Transform*actual)).IsEqualApprox(start))
                        throw new Exception($"Wall {key} {i} at {front.Transform*actual} expected {start}");
                }
            }
            Verify();
            if(art)
            {
                battle.GetNode<CanvasLayer>("UiLayer").Hide();
                var camera=battle.GetNode<Camera2D>("Camera2D");
                camera.Zoom=Vector2.One*.69f;
                for(int i=0;i<4;i++)
                {
                    map.Position=camera.GlobalPosition-ground.MapToLocal(west?new(6,13):new(12,6))+new Vector2(0,54);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                using var image=GetViewport().GetTexture().GetImage();
                if(image.SaveJpg($"user://{key}.jpg",.96f)!=Error.Ok) throw new Exception(key);
            }
            battle.CheckRegion(id,tier,west,Verify);
            tree.CurrentScene=null;
            battle.QueueFree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            GD.Print("BF10 ",key," ",++count);
        }
        GC.KeepAlive(definitions);
        if(count==0) throw new Exception("No regional scenes matched");
        GD.Print("BF10 PASS ",count);
        tree.Quit();
    }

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
            var scene=GD.Load<PackedScene>(FieldAtlas.SiegePath(west,id));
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

    // Load directly so the built-in scenario fallback cannot hide a broken path.
    private static void CheckScenarioResources()
    {
        static void Check(string path, BattleScenarioType type, BattleStructureFacing? facing = null)
        {
            var scenario = GD.Load<BattleScenarioDefinition>(path);
            if (scenario == null || scenario.ResourcePath != path || scenario.ScenarioType != type ||
                (facing.HasValue && scenario.DefaultStructureFacing != facing.Value))
                throw new Exception("Incorrect battle scenario " + path);
        }
        Check(BattleResourcePaths.NorthEastSiegeScenarioPath, BattleScenarioType.SiegeAssault, BattleStructureFacing.NorthEast);
        Check(BattleResourcePaths.NorthWestSiegeScenarioPath, BattleScenarioType.SiegeAssault, BattleStructureFacing.NorthWest);
        Check(BattleResourcePaths.PalaceDefenseScenarioPath, BattleScenarioType.PalaceDefense);
        GD.Print("Shared battle scenarios PASS 3");
    }

    public override async void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            CheckScenarioResources();
            if(args.Contains("--campaign-facing")) { CheckCampaignFacing(); GetTree().Quit(); return; }
            bool west = args.Contains("--west");
            var tree = GetTree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            if(args.Contains("--regions")) { await CheckRegions(tree); return; }
            if(args.Contains("--bf10")) { await CheckRegionalFronts(tree,args.Contains("--art-review")); return; }
            var scene = GD.Load<PackedScene>(FieldAtlas.SiegePath(west,args.Contains("--moat") ? 0 : 9));
            var battle = scene.Instantiate<BattleSceneController>();
            if(args.Contains("--moat")) battle.ScenarioType=BattleScenarioType.MoatSiegeBattle;
            // Scene setup resolves directional scenario resources from CurrentScene.
            tree.CurrentScene = null;
            tree.Root.AddChild(battle);
            tree.CurrentScene = battle;
            var camera = battle.GetNode<Camera2D>("Camera2D");
            var map = battle.GetNode<Node2D>("MapRoot");
            var ground = map.GetNode<TileMapLayer>("GroundLayer");
            var hud=battle.GetNode<CanvasLayer>("UiLayer");
            bool review=args.Contains("--art-review");
            if(map.GetNodeOrNull<BattlePieceMarker>("UnitLayer/DefenderSupplyCart") is {Visible:true})
                throw new Exception("Unused defender cart visible in siege");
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
                if(!review || name is not ("closed" or "avenue" or "residential" or "wards" or "overview" or "open" or "stage3" or "Raised"))
                    return;
                var visible=hud.Visible;
                try
                {
                    hud.Hide();
                    if(name=="overview")
                    {
                        camera.Zoom=Vector2.One*.445f;
                        map.Position=camera.GlobalPosition-ground.MapToLocal(new Vector2I(12,12))+new Vector2(0,95);
                    }
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var plate=GetViewport().GetTexture().GetImage();
                    if(plate.SaveJpg($"user://art-{name}.jpg",.97f)!=Error.Ok) throw new Exception("Art "+name);
                }
                finally { hud.Visible=visible; }
            }
            await battle.CheckLuoSiege(west,args.Contains("--classic-luoyang"),Shot);
            if (!args.Contains("--moat") && !args.Contains("--classic-luoyang"))
            {
                var art = map.GetNode<Node2D>("LuoyangPlain");
                var tower = art.GetNode<Sprite2D>("Rampart/Gatehouse/Tower");
                var front = art.GetNode<Node2D>("Rampart");
                var wards=art.GetChildren().OfType<Sprite2D>().Where(s=>s.Name.ToString().StartsWith("wards") ||
                    s.Name.ToString().StartsWith("District")).ToArray();
                var street=art.GetNode<ColorRect>("LuoValley").Material as ShaderMaterial;
                if(wards.Length!=18 || wards.Any(s=>!s.Texture.ResourcePath.EndsWith(
                    s.Name.ToString().StartsWith("District") ? "/district-n.png" : "/wards-n.png") ||
                    !s.RegionEnabled || s.RegionRect.End.X>s.Texture.GetWidth() || s.RegionRect.End.Y>s.Texture.GetHeight() ||
                    (west ? ground.LocalToMap(s.Position).X : ground.LocalToMap(s.Position).Y)>=0) ||
                    street?.GetShaderParameter("streets").AsGodotObject() is not Texture2D paving ||
                    !paving.ResourcePath.EndsWith("/streets-n.png"))
                    throw new Exception("Missing Luoyang street textures or misplaced ward");
                if(tower.Material is not ShaderMaterial finish ||
                    finish.GetShaderParameter("finishes").AsGodotObject() is not Texture2D { } atlas ||
                    atlas.ResourcePath!=LuoyangRampart.Finishes ||
                    front.GetNode<Polygon2D>("Passage/Polygon2D3").Material!=finish ||
                    front.GetNode<Polygon2D>("Wall0/Surface").Material!=finish)
                    throw new Exception("Missing Luoyang fortress finish");
                var along = new Vector2(west ? -64 : 64,32);
                var outside = new Vector2(-along.X,along.Y);
                Vector2I WallCell(int i) => west ? new(7,i) : new(i,7);
                void CheckFront()
                {
                    for(int i=0;i<25;i++)
                    {
                        var start = ground.MapToLocal(WallCell(i)) + (outside-along)/2;
                        int leaf = i-(west ? 12 : 11);
                        var panel = front.GetNodeOrNull<Node2D>("Wall"+i);
                        bool gate = leaf is 0 or 1;
                        if (gate != (panel == null)) throw new Exception($"Wall index {i}");
                        var actual = gate ? along*(leaf-1) : panel!.Position;
                        if (!(art.Transform*(front.Transform*actual)).IsEqualApprox(start))
                            throw new Exception($"Wall alignment {WallCell(i)}");
                        if (i==24 && !(art.Transform*(front.Transform*front.GetNode<Node2D>("Return").Position)).IsEqualApprox(start+along))
                            throw new Exception("Wall return alignment");
                    }
                }
                CheckFront();
                foreach(int i in new[]{0,24})
                {
                    camera.Zoom = Vector2.One;
                    for(int n=0;n<5;n++)
                    {
                        map.Position = camera.GlobalPosition-ground.MapToLocal(WallCell(i))+new Vector2(-100,90);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    }
                    using var endShot = GetViewport().GetTexture().GetImage();
                    if(endShot.SaveJpg($"user://wall{i}.jpg",.96f)!=Error.Ok) throw new Exception("Wall shot");
                }
                await Shot("overview",.46f,5);
                await battle.CheckDrawbridge(9, name => Shot(name,.98f,3));
                await battle.CheckWorks(9, name => Shot(name,.98f,4));
                CheckFront();
                if (art.Owner != battle || map.GetNode("LuoyangPlain/Rampart/Gatehouse/Tower") != tower ||
                    map.GetChildren().Count(n => n.Name.ToString().StartsWith("LuoyangPlain")) != 1)
                    throw new Exception("Capital art replaced or duplicated on reload");
                GD.Print("BF9L PASS ",OS.GetUserDataDir());
            }
            else GD.Print("BF6 PASS ",OS.GetUserDataDir());
            tree.Quit();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
#endif
