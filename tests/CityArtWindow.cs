#if DEBUG
using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;

// Snapshot the actual map layer at native resolution, independent of window size.
public partial class CityArtWindow : Node
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public override async void _Ready()
    {
        try
        {
            var locale = new LocalizationService();
            locale.Load();
            var world = new WorldRepository(false, locale).LoadScenario(
                "res://data/scenarios/story1_scenario.json", applyWorkshop: false)!;
            var view = new SubViewport
            {
                Size = new Vector2I(1254, 1254),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always
            };
            AddChild(view);
            var map = GD.Load<PackedScene>("res://scenes/map/MapScene.tscn").Instantiate<MapController>();
            view.AddChild(map);
            map.BindWorld(world, locale);
            map.SetProcess(false);
            map.GetNode<Node2D>("OverlayLayer").Hide();
            var root = map.GetNode<Node2D>("WorldRoot");
            root.Position = Vector2.Zero;
            var terrain = root.GetNode<Sprite2D>("BackgroundSprite");
            Check(terrain.Texture.ResourcePath == MapController.TerrainPath &&
                terrain.Texture.GetSize() == new Vector2(1254, 1254), "V3 terrain");
            Check(world.Cities.Count == 48, "city count");
            foreach (var city in world.Cities)
            {
                var marker = root.GetNode<CityNode>($"CitiesLayer/City_{city.Id}");
                Check(marker.GlobalPosition == new Vector2(city.MapX, city.MapY), $"city {city.Id}");
            }
            Check(world.GetCity(9) is { MapX: 751, MapY: 352 }, "Luoyang");
            var clouds = root.GetNode<Node2D>("MapClouds");
            Check(terrain.ZIndex < clouds.ZIndex &&
                clouds.ZIndex < root.GetNode<Node2D>("MapBirds").ZIndex &&
                clouds.ZIndex < root.GetNode<Node2D>("RoutesLayer").ZIndex &&
                clouds.ZIndex < root.GetNode<Node2D>("CitiesLayer").ZIndex, "cloud layer order");
            var tiers = new[] { 24999, 25000, 45000, 80000, 10000 };
            foreach (var (population, i) in tiers.Select((p, i) => (p, i)))
                Check(new CityData { Population = population }.VisualTier(i == 4) == i, $"tier {i}");
            GD.Print("PASS V3, 48 city positions, 5 visual tiers");
            if (DisplayServer.GetName() != "headless")
            {
                const string dir = "res://tmpbuild/towns";
                DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));
                for (int frame = 0; frame < 5; frame++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var snapshot = view.GetTexture().GetImage();
                Check(snapshot.SavePng(dir + "/world.png") == Error.Ok, "world snapshot");
                // Run with --fixed-fps 12 to record ten seconds of native map motion.
                bool boats = OS.GetCmdlineUserArgs().Contains("--sail-preview");
                if (boats || OS.GetCmdlineUserArgs().Contains("--cloud-preview"))
                {
                    var upper = boats ? new Rect2I(423, 494, 320, 144) : new Rect2I(446, 172, 320, 144);
                    var lower = boats ? new Rect2I(895, 284, 320, 144) : new Rect2I(860, 258, 320, 144);
                    using var film = Image.CreateEmpty(3200, 3456, false, Image.Format.Rgb8);
                    for (int i = 0; i < 120; i++)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        using var frame = view.GetTexture().GetImage();
                        frame.Convert(Image.Format.Rgb8);
                        var pos = new Vector2I(i % 10 * 320, i / 10 * 288);
                        film.BlitRect(frame, upper, pos);
                        film.BlitRect(frame, lower, pos + new Vector2I(0, 144));
                    }
                    var name = boats ? "sails" : "clouds";
                    Check(film.SaveWebp($"{dir}/{name}.webp", true, 0.96f) == Error.Ok, name);
                }
                for (int i = 0; i < tiers.Length; i++)
                {
                    var sample = new CityData { Population = tiers[i] };
                    var node = new CityNode { Position = new Vector2(455 + 86 * i, 121) };
                    node.Bind(sample, new[] { "小城", "中城", "大城", "重鎮", "都城" }[i], "", Colors.White);
                    node.SetCourtSeat(i == 4);
                    view.AddChild(node);
                }
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var test = view.GetTexture().GetImage();
                using var strip = test.GetRegion(new Rect2I(412, 76, 430, 88));
                Check(strip.SavePng(dir + "/tiers.png") == Error.Ok, "tier snapshot");
            }
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }
}
#endif
