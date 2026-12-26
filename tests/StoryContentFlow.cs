#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Text.Json.Nodes;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

public partial class StoryContentFlow : Node
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    public override void _Ready()
    {
        try
        {
            string path = ProjectSettings.GlobalizePath("user://mods/story.json");
            Check(path.Replace('\\', '/').Contains("/tmpbuild/pack-") && !System.IO.File.Exists(path), "Isolated profile required");
            var root = JsonNode.Parse(FileAccess.GetFileAsString("res://data/story/story.json"))!;
            bool invalid = OS.GetCmdlineUserArgs().Contains("--invalid");
            root["events"]![0]!["effect"]!["food"] = 77;
            root["events"]![0]!["conditions"] = JsonNode.Parse("""
                {"all":[{"field":"Food","op":"AtLeast","value":1000}],
                 "any":[{"field":"Loyalty","op":"Below","value":71},{"field":"Farm","op":"Above","value":60}]}
                """);
            root["events"]![0]!["illustration"] = 5;
            root["quests"]!.AsArray().Single(q => q!["id"]!.GetValue<string>() == "ye_fields")!["target"] = 8;
            root["edicts"]!["replyMonths"] = 4;
            root["edicts"]!["grainMonth"] = 2;
            root["rewards"]![0]!["score"] = 18;
            root["edicts"]!["triggers"]!.AsArray().Single(i => i!["id"]!.GetValue<string>() == "court_stock")!["all"] =
                new JsonArray("BelowTarget");
            root["translations"]!["story.ye_relief"] = new JsonObject { ["zhHant"] = "測試", ["en"] = "Test" };
            if (invalid) root["events"]![2]!["parent"] = "unknown";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, root.ToJsonString());
            var main = GD.Load<PackedScene>("res://scenes/main/Main.tscn").Instantiate<GameBootstrap>();
            AddChild(main);
            var t = new LocalizationService();
            t.Load();
            StoryWorkshop.Load(t);
            Check(!StoryWorkshop.LoadFailed, "Workshop bootstrap");
            var world = new WorldRepository().LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
            world.Month = 2;
            foreach (var f in world.Factions) f.IsPlayer = f.Id == 4;
            var city = world.GetCity(5)!;
            city.Farm = 50;
            city.Loyalty = 70;
            if (!invalid)
            {
                city.Food = 999;
                StoryEventRules.Collect(world);
                Check(StoryEventRules.Pending(world, 4) == null, "MOD event conditions");
            }
            city.Food = 1000;
            StoryEventRules.Collect(world);
            var e = StoryEventRules.Pending(world, 4)!;
            Check(StoryDialogue.Build(world, e, t)?.Illustration == (invalid ? 2 : 5), "Art");
            Check((t.Original(GameLanguage.TraditionalChinese, "story.ye_relief") == "測試") != invalid, "Text");
            Check(StoryEventRules.Resolve(world, e, true) && city.Food == (invalid ? 800 : 923), "Cost");
            Check(world.Quests.Single(q => q.Id == "ye_fields").Goal == (invalid ? 53 : 58), "Quest");
            foreach (var f in world.Factions) f.IsPlayer = f.Id == 1;
            Check(EdictRules.Issue(world, 1) != invalid, "Grain trigger");
            if (!invalid) Check(EdictRules.Find(world, 1)!.ReplyBy == QuestRules.Date(world) + 4, "Reply date");
            Check(QuestAchievements.Bonus(world.Quests.Single(q => q.Id == "ye_fields")).Score == (invalid ? 10 : 18), "Reward");
            foreach (var f in world.Factions) f.IsPlayer = f.Id == 2;
            world.ImperialCourt!.Granary = 200;
            DynamicEdicts.Collect(world, 2);
            Check(world.ImperialCourt.Edicts.Any(order => DynamicEdicts.Key(order.Id) == DynamicEdicts.Stock) != invalid,
                "Dynamic edict trigger");
            GD.Print(invalid ? "PACK FALLBACK PASS" : "PACK MOD PASS");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
#endif
