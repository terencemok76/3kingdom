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
            if (OS.GetCmdlineUserArgs().Contains("--coast-preview"))
            {
                await CaptureCoast(view, map, root, terrain, world);
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--weather-preview"))
            {
                var weather = root.GetNode<MapWeather>("MapWeather");
                Check(clouds.ZIndex < weather.ZIndex && weather.ZIndex < root.GetNode<Node2D>("MapBirds").ZIndex &&
                    weather.ZIndex < root.GetNode<Node2D>("RoutesLayer").ZIndex &&
                    weather.ZIndex < root.GetNode<Node2D>("CitiesLayer").ZIndex, "weather layer order");
                for (int month = 1; month <= 12; month++)
                {
                    world.Month = month;
                    map._Process(2);
                    var power = weather.Intensity;
                    Check((power.X > 0) == (month is 1 or 2 or 12) &&
                        (power.Y > 0) == (month is >= 3 and <= 5) &&
                        (power.Z > 0) == (month is >= 9 and <= 11), $"weather {month}: {power}");
                }
                GD.Print("SE3 PASS 12 months and weather layer order");
                if (DisplayServer.GetName() != "headless")
                    await CaptureWeather(view, map, root, weather, world);
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--calendar-preview"))
            {
                if (DisplayServer.GetName() != "headless")
                    await CaptureCalendar(view, map, root, terrain, world);
                CheckCalendar(map, terrain, world, locale);
                GetTree().Quit();
                return;
            }
            if (DisplayServer.GetName() != "headless")
            {
                const string dir = "res://tmpbuild/towns";
                DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));
                for (int frame = 0; frame < 5; frame++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (OS.GetCmdlineUserArgs().Contains("--season-preview"))
                {
                    // Keep units, flags and ambience in the same pose for all four plates.
                    map.ProcessMode = ProcessModeEnum.Disabled;
                    var art = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/map/seasons.gdshader") };
                    terrain.Material = art;
                    string[] plates = ["spring", "summer", "autumn", "winter", "climate"];
                    for (int i = 0; i < plates.Length; i++)
                    {
                        art.SetShaderParameter("season", i);
                        foreach (bool bare in new[] { true, false })
                        {
                            if (i == 4 && !bare) continue;
                            foreach (var child in root.GetChildren())
                                if (child is CanvasItem layer && layer != terrain) layer.Visible = !bare && layer is not MapWeather;
                            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            using var plate = view.GetTexture().GetImage();
                            string name = plates[i] + (bare ? "" : "-cities");
                            Check(plate.SavePng($"{dir}/{name}.png") == Error.Ok, name);
                            GD.Print($"SE1 {name} {plate.GetSize()}");
                        }
                    }
                    GetTree().Quit();
                    return;
                }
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
    private async System.Threading.Tasks.Task CaptureCoast(SubViewport view, MapController map,
        Node2D root, Sprite2D terrain, WorldState world)
    {
        const string dir = "res://tmpbuild/se4";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));
        var material = (ShaderMaterial)terrain.Material;
        float Drift() => material.GetShaderParameter("coastal_drift").AsSingle();
        using var film = Image.CreateEmpty(2000, 3584, false, Image.Format.Rgb8);
        for (int season = 0; season < 2; season++)
        {
            world.Month = season == 0 ? 7 : 1;
            map._Process(2);
            float start = Drift();
            for (int i = 0; i < 80; i++)
            {
                map._Process(1.0 / 12);
                root.Position = Vector2.Zero;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = view.GetTexture().GetImage();
                image.Convert(Image.Format.Rgb8);
                var pos = new Vector2I(i % 10 * 200, i / 10 * 448 + season * 224);
                film.BlitRect(image, new Rect2I(960, 680, 200, 112), pos);
                film.BlitRect(image, new Rect2I(621, 930, 200, 112), pos + new Vector2I(0,112));
            }
            Check(Math.Abs(Drift() - start - (season == 0 ? 16 : -16)) < .001, "coastal drift");
        }
        Check(film.SaveWebp(dir + "/coast.webp", true, .95f) == Error.Ok, "coast reel");
        GD.Print("SE4A PASS July and January drift");
    }

    private async System.Threading.Tasks.Task CaptureWeather(SubViewport view, MapController map,
        Node2D root, MapWeather weather, WorldState world)
    {
        const string dir = "res://tmpbuild/se3";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));
        const int frames = 90;
        using var winter = Image.CreateEmpty(3200, 2592, false, Image.Format.Rgb8);
        using var foliage = Image.CreateEmpty(3200, 2592, false, Image.Format.Rgb8);
        foreach (int month in new[] { 4, 10, 1 })
        {
            world.Month = month;
            map._Process(2);
            root.Position = Vector2.Zero;
            for (int i = 0; i < frames; i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = view.GetTexture().GetImage();
                image.Convert(Image.Format.Rgb8);
                var pos = new Vector2I(i % 10 * 320, i / 10 * 288);
                var below = pos + new Vector2I(0, 144);
                if (month == 1)
                {
                    winter.BlitRect(image, new Rect2I(655, 130, 320, 144), pos);
                    winter.BlitRect(image, new Rect2I(624, 816, 320, 144), below);
                }
                else if (month == 4)
                    foliage.BlitRect(image, new Rect2I(592, 321, 320, 144), pos);
                else
                    foliage.BlitRect(image, new Rect2I(730, 553, 320, 144), below);
            }
        }
        Check(winter.SaveWebp(dir + "/snow.webp", true, .96f) == Error.Ok, "snow");
        Check(foliage.SaveWebp(dir + "/foliage.webp", true, .96f) == Error.Ok, "foliage");
        foreach (var child in root.GetChildren())
            if (child is CanvasItem layer) layer.Visible = layer == weather;
        map.GetNode<Node2D>("BackdropLayer").Hide();
        view.TransparentBg = true;
        foreach (int month in new[] { 12, 1, 2, 7 })
        {
            world.Month = month;
            map._Process(2);
            root.Position = Vector2.Zero;
            for (int i = 0; i < 8; i++)
            {
                weather._Process(1.25);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = view.GetTexture().GetImage();
                var bounds = image.GetUsedRect();
                Check(month == 7 ? bounds.Size == Vector2I.Zero :
                    bounds.Size.Y > 0 && bounds.End.Y < 380, $"weather bounds {month}: {bounds}");
            }
        }
        GD.Print("SE3 PASS isolated snow and summer frames");
    }

    private static Vector4 Weights(Sprite2D terrain) =>
        ((ShaderMaterial)terrain.Material).GetShaderParameter("season_weights").AsVector4();

    private static void CheckCalendar(MapController map, Sprite2D terrain, WorldState world, LocalizationService locale)
    {
        var turns = new TurnManager();
        turns.Initialize(world);
        int year = world.Year;
        Check(world.Month == 1 && Weights(terrain).IsEqualApprox(new Vector4(0,0,0,1)), "January start");
        for (int i = 0; i < 12; i++)
        {
            var prior = Weights(terrain);
            turns.AdvanceMonth();
            map._Process(1);
            var middle = Weights(terrain);
            map._Process(1);
            var next = Weights(terrain);
            Check(!prior.IsEqualApprox(next) && middle.IsEqualApprox(prior.Lerp(next, .5f)), "monthly fade");
            Check(Mathf.IsEqualApprox(next.X + next.Y + next.Z + next.W, 1), "season weights");
            map._Process(1);
            Check(Weights(terrain) == next, "settled");
        }
        Check(world.Year == year + 1 && world.Month == 1 && Weights(terrain).W == 1, "rollover");
        var repo = new WorldRepository(false, locale);
        world.Month = 7;
        const string file = "user://se2-check.json";
        Check(repo.SaveGame(file, world), "test save");
        var restored = repo.LoadSaveDocument(file)!.World!;
        map._Process(.5);
        var partial = Weights(terrain);
        world.Month = 8;
        map._Process(0);
        Check(Weights(terrain) == partial, "interrupted fade");
        map.BindWorld(restored, locale);
        Check(Weights(terrain).IsEqualApprox(new Vector4(0,1,0,0)), "July save load");
        GD.Print("SE2 PASS 12 monthly turns, midpoint, rollover, interruption, July save load");
    }

    private async System.Threading.Tasks.Task CaptureCalendar(SubViewport view, MapController map,
        Node2D root, Sprite2D terrain, WorldState world)
    {
        const string dir = "res://tmpbuild/se2";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));
        for (int i = 0; i < 4; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        // Keep the same deployment, flags and viewport for monthly comparisons.
        map.ProcessMode = ProcessModeEnum.Disabled;
        for (int month = 1; month <= 12; month++)
        {
            world.Month = month;
            map._Process(2.0);
            root.Position = Vector2.Zero;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = view.GetTexture().GetImage();
            Check(image.SaveWebp($"{dir}/month-{month:00}.webp", true, .97f) == Error.Ok, "month plate");
            GD.Print($"SE2 {month:00} {Weights(terrain)}");
        }
        // Record the real moving layers with --fixed-fps 12, 2 seconds per transition.
        world.Month = 10;
        map._Process(2);
        map.ProcessMode = ProcessModeEnum.Inherit;
        int[] months = [11, 12, 1, 2, 3];
        const int columns = 10, framesPerMonth = 24;
        int rows = (months.Length * framesPerMonth + columns - 1) / columns;
        using var film = Image.CreateEmpty(columns * 320, rows * 288, false, Image.Format.Rgb8);
        Rect2I[] waters = [new(919, 171, 200, 80), new(500, 145, 200, 80),
            new(503, 516, 200, 80), new(584, 962, 200, 80)];
        using var iceFilm = Image.CreateEmpty(columns * 200, rows * 80 * waters.Length, false, Image.Format.Rgb8);
        int index = 0;
        foreach (int month in months)
        {
            world.Month = month;
            for (int frame = 0; frame < framesPerMonth; frame++, index++)
            {
                map._Process(1.0 / 12);
                root.Position = Vector2.Zero;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = view.GetTexture().GetImage();
                image.Convert(Image.Format.Rgb8);
                var pos = new Vector2I(index % columns * 320, index / columns * 288);
                film.BlitRect(image, new Rect2I(674, 126, 320, 144), pos);
                film.BlitRect(image, new Rect2I(650, 836, 320, 144), pos + new Vector2I(0,144));
                for (int i = 0; i < waters.Length; i++)
                    iceFilm.BlitRect(image, waters[i], new Vector2I(index % columns * 200,
                        (index / columns * waters.Length + i) * 80));
            }
        }
        Check(film.SaveWebp(dir + "/calendar.webp", true, .95f) == Error.Ok, "month transition reel");
        Check(iceFilm.SaveWebp(dir + "/ice.webp", true, .95f) == Error.Ok, "ice transition reel");
        world.Month = 1;
        map._Process(2);
    }
}
#endif
