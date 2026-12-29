#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.UI;
using ThreeKingdom.Battle;

public partial class RegionalSurfaceWindow : Node
{
    public override async void _Ready()
    {
        try
        {
            var cities=WorldRepository.HistoricalLocations();
            var profiles=BattleSurfaceLibrary.Regions;
            if (cities.Length!=48 || profiles.Length!=8 || profiles.SelectMany(r=>r.Cities).Count()!=48 ||
                cities.Any(c=>BattleSurfaceLibrary.ForCity(c.Id)==null) || profiles.Select(r=>r.Ground).Distinct().Count()!=8)
                throw new Exception("Surface coverage");
            var t=new LocalizationService();
            t.Load();
            t.SetLanguage(OptionSettingsStore.LoadOrDefault().Language);
            var menu=GD.Load<PackedScene>("res://scenes/ui/system/GameStartMenu.tscn").Instantiate<GameStartMenuController>();
            AddChild(menu);
            menu.Initialize(t,new WorldRepository(localization:t),[]);
            menu.ShowMainMenu();
            T Find<T>(string name) where T:Node => (T)menu.FindChild(name,true,false);
            void Click(string name) => Find<Button>(name).EmitSignal(Button.SignalName.Pressed);
            async Task Capture(string name)
            {
                for(int i=0;i<5;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var shot=GetViewport().GetTexture().GetImage();
                if(shot.SaveJpg($"user://{name}.jpg",.92f)!=Error.Ok) throw new Exception(name);
            }
            Click("BattlePrototypeButton");
            await Capture("menu");
            Click("SurfaceLibrary");
            foreach(var r in profiles)
            {
                Find<Button>("Region_"+r.Key).ButtonPressed=true;
                Click("Region_"+r.Key);
                await Capture(r.Key);
                var marks=BattleSurfaceLibrary.Landmarks(r);
                foreach(var m in marks.Where(m=>m.Site is LandscapeSite.Ford or LandscapeSite.Bridge))
                for(int i=0;i<m.Span;i++)
                    if(BattleSurfaceLibrary.LandscapeSample(r,m.Cell.X+i,m.Cell.Y)!=(m.Site==LandscapeSite.Ford?BattleTerrainType.River:BattleTerrainType.Bridge))
                        throw new Exception("Invalid crossing "+r.Key);
                if(Find<BattleLandscape>("LandscapeLayer").GetChildCount()<5) throw new Exception("Missing scenery");
                if(Find<Label>("SurfaceNote").Text!=t.T($"ui.surface.{r.Key}.note") ||
                    Find<Label>("SurfaceNote").Text.Contains("ui.surface.")) throw new Exception(r.Key);
            }
            var detail=Find<CheckBox>("Landscape");
            detail.ButtonPressed=false;
            await Capture("ground");
            if(menu.FindChild("LandscapeLayer",true,false)!=null) throw new Exception("Layer not removed");
            detail.ButtonPressed=true;
            var zoom=Find<OptionButton>("Zoom");
            foreach(int i in new[]{0,2})
            {
                zoom.Select(i);
                zoom.EmitSignal(OptionButton.SignalName.ItemSelected,i);
                Find<CheckBox>("Grid").ButtonPressed=i==0;
                Find<CheckBox>("Units").ButtonPressed=i!=0;
                await Capture("zoom"+i);
                if(Find<Node2D>("Troops").Visible!=(i!=0) || !Mathf.IsEqualApprox(Find<ColorRect>("SurfacePlane").Scale.X,zoom.GetSelectedId()/100f))
                    throw new Exception("Controls");
            }
            Click("SurfaceBack");
            if(!Find<Control>("BattlePrototypeDialogCenter").IsVisibleInTree()) throw new Exception("Back");
            GD.Print("BF5 PASS ",OS.GetUserDataDir());
            GetTree().Quit();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
#endif
