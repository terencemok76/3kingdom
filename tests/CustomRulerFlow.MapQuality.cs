#if DEBUG
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Map;
using ThreeKingdom.UI;

public partial class CustomRulerFlow
{
    // Real frame intervals only. Do not run with --fixed-fps or a headless display.
    private async Task MeasureMapQuality(HudController hud)
    {
        Check(DisplayServer.GetName() != "headless", "renderer required");
        var map = _main.GetNode<MapController>("MapScene");
        var root = map.GetNode<Node2D>("WorldRoot");
        var terrain = root.GetNode<Sprite2D>("BackgroundSprite");
        var world = hud.MainHudTurnManager!.World!;
        Check(world.Cities.Count == 48 && map.Visible && hud.Visible, "48 city main map");
        Engine.MaxFps = 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        GD.Print($"BENCH {DisplayServer.WindowGetSize()} {RenderingServer.GetVideoAdapterName()} {DisplayServer.WindowGetVsyncMode()}");
        var position = root.Position;
        var results = new List<object>();
        foreach (int month in new[] { 1, 7 })
        {
            world.Month = month;
            map._Process(2);
            foreach (var quality in new[] { MapQuality.High, MapQuality.Medium, MapQuality.Low,
                                            MapQuality.Low, MapQuality.Medium, MapQuality.High })
            {
                var before = Time.GetTicksUsec();
                map.SetMapDisplay(quality, true);
                var switchMs = (Time.GetTicksUsec() - before) / 1000.0;
                var warm = Time.GetTicksUsec();
                do { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
                while (Time.GetTicksUsec() - warm < 750000);
                Check(terrain.Texture.GetSize() == new Vector2(1254,1254) &&
                    (terrain.Material == null) == (quality == MapQuality.Low), "quality and size");
                Check(root.Position.IsEqualApprox(position), "camera unchanged");
                var frameTimes = new List<double>(4096);
                var start = Time.GetTicksUsec();
                var drawn = Engine.GetFramesDrawn();
                var last = start;
                do
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    var now = Time.GetTicksUsec();
                    frameTimes.Add((now - last) / 1000.0);
                    last = now;
                } while (last - start < 3000000);
                var rendered = Engine.GetFramesDrawn() - drawn;
                Check(Math.Abs((long)rendered - frameTimes.Count) <= 2, $"rendered {rendered} vs {frameTimes.Count}");
                GD.Print($"MAP FPS {month} {quality} {1000 / frameTimes.Average():F1} switch {switchMs:F1} ms");
                results.Add(new { month, quality = quality.ToString(), switchMs, frameTimes });
                if (month == 1 && results.Count <= 3)
                {
                    using var shot = GetViewport().GetTexture().GetImage();
                    Check(shot.SavePng($"user://{quality}.png") == Error.Ok, "quality screenshot");
                }
            }
        }
        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("user://fps.json"),
            System.Text.Json.JsonSerializer.Serialize(results));
        GD.Print("MAP FPS PASS");
    }
}
#endif
