using Godot;
using System.Linq;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private readonly Button _surfaceButton = new() { Name="SurfaceLibrary", CustomMinimumSize=new(0,42) };
    private ColorRect? _surfaces;

    private void CloseSurfaces()
    {
        _surfaces?.QueueFree();
        _surfaces = null;
        _battlePrototypeDialogCenter!.Show();
    }

    private void OpenSurfaces()
    {
        if (_surfaces != null || _localization is not { } t) return;
        _battlePrototypeDialogCenter!.Hide();
        _surfaces = new ColorRect { Name="Surfaces", Color=new("16181c") };
        _root!.AddChild(_surfaces);
        _surfaces.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var box = new VBoxContainer();
        _surfaces.AddChild(box);
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect,margin:26);
        box.AddThemeConstantOverride("separation",13);
        var header = new HBoxContainer();
        box.AddChild(header);
        var title = new Label { Text=t.T("ui.surface.title"), SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size",30);
        title.AddThemeColorOverride("font_color",new Color("f4d38b"));
        header.AddChild(title);
        var units = new CheckBox { Name="Units", Text=t.T("ui.surface.units"), ButtonPressed=true };
        var grid = new CheckBox { Name="Grid", Text=t.T("ui.surface.grid") };
        var detail = new CheckBox { Name="Landscape", Text=t.T("ui.surface.landscape"), ButtonPressed=true };
        var zoom = new OptionButton { Name="Zoom", CustomMinimumSize=new(112,42) };
        foreach (int level in new[]{75,100,135}) zoom.AddItem($"{level}%",level);
        zoom.Select(1);
        var back = new Button { Name="SurfaceBack", Text=t.T("ui.back"), CustomMinimumSize=new(145,42) };
        ApplyButtonTheme(back);
        back.Pressed += CloseSurfaces;
        foreach (var control in new Button[]{detail,units,grid,zoom,back}) header.AddChild(control);

        var tabs = new HBoxContainer();
        box.AddChild(tabs);
        var view = new Control { ClipContents=true, SizeFlagsVertical=Control.SizeFlags.ExpandFill };
        box.AddChild(view);
        var plane = new ColorRect { Name="SurfacePlane", Size=new Vector2(BattlePresentationSettings.CellWidth*BattleMapData.Width,
            BattlePresentationSettings.CellHeight*BattleMapData.Height) };
        view.AddChild(plane);
        void Center()
        {
            plane.Scale=Vector2.One*(zoom.GetSelectedId()/100f);
            plane.Position=(view.Size-plane.Size*plane.Scale)*.5f;
        }
        view.Resized += Center;
        zoom.ItemSelected += _ => Center();
        var troops = new Node2D { Name="Troops", Position=plane.Size*.5f };
        plane.AddChild(troops);
        units.Toggled += troops.SetVisible;
        var sprites = new[]{ BattleUnitVisualCatalog.ArcherIdleSouthEastScenePath, BattleUnitVisualCatalog.InfantryIdleSouthEastScenePath,
            BattleUnitVisualCatalog.SpearmanIdleSouthEastScenePath, BattleUnitVisualCatalog.CavalryIdleSouthEastScenePath };
        for(int i=0; i<sprites.Length; i++)
        {
            var marker = new BattlePieceMarker();
            troops.AddChild(marker);
            marker.SetupSpriteAnimationScene(sprites[i]);
        }
        var note = new Label { Name="SurfaceNote", AutowrapMode=TextServer.AutowrapMode.WordSmart };
        note.AddThemeFontSizeOverride("font_size",21);
        note.AddThemeColorOverride("font_color",new Color("f4d38b"));
        box.AddChild(note);
        var cities = new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart };
        box.AddChild(cities);
        var atlas = WorldRepository.HistoricalLocations();
        var group = new ButtonGroup();
        BattleLandscape? scenery=null;
        var selected=BattleSurfaceLibrary.Regions[0];
        void Select(BattleSurface r)
        {
            selected=r;
            bool full=detail.ButtonPressed;
            BattleTerrainType Terrain(int x,int y)=>full ? BattleSurfaceLibrary.LandscapeSample(r,x,y) : BattleSurfaceLibrary.Sample(r,x,y);
            var marks=full ? BattleSurfaceLibrary.Landmarks(r) : null;
            var mat=BattleSurfaceLibrary.Create(r,Terrain,marks);
            if(scenery!=null)
            {
                plane.RemoveChild(scenery);
                scenery.QueueFree();
                scenery=null;
            }
            if(marks!=null)
            {
                scenery=new BattleLandscape { Name="LandscapeLayer",Position=plane.Size*.5f };
                scenery.Populate(r,Terrain,marks);
                plane.AddChild(scenery);
                plane.MoveChild(scenery,0);
            }
            for(int i=0;i<sprites.Length;i++)
            {
                int u=2*i-3+(full && i>=2 ? 1 : 0);
                troops.GetChild<Node2D>(i).Position=new Vector2(64,32)*u-new Vector2(0,16);
            }
            mat.SetShaderParameter("grid",grid.ButtonPressed);
            plane.Material=mat;
            note.Text=t.T($"ui.surface.{r.Key}.note");
            cities.Text=full ? t.T("ui.surface.crossings") : t.Format("ui.surface.cities",string.Join(t.IsTraditionalChinese ? "、" : ", ",
                atlas.Where(c=>r.Cities.Contains(c.Id)).Select(c=>t.IsTraditionalChinese ? c.Zh : c.En)));
        }
        detail.Toggled += _ => Select(selected);
        grid.Toggled += enabled => ((ShaderMaterial)plane.Material).SetShaderParameter("grid",enabled);
        foreach(var r in BattleSurfaceLibrary.Regions)
        {
            var tab=new Button { Name="Region_"+r.Key, Text=t.T("ui.surface."+r.Key), ToggleMode=true,
                ButtonGroup=group, SizeFlagsHorizontal=Control.SizeFlags.ExpandFill, CustomMinimumSize=new(0,45) };
            tab.AddThemeColorOverride("font_pressed_color",new Color("ffdd92"));
            tab.AddThemeStyleboxOverride("pressed",new StyleBoxFlat { BgColor=new Color("483c29"),
                BorderWidthBottom=3, BorderColor=new Color("ffcf71") });
            tabs.AddChild(tab);
            tab.Pressed += () => Select(r);
            if(tabs.GetChildCount()==1) { tab.ButtonPressed=true; Select(r); }
        }
    }
}
