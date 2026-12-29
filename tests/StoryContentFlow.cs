#if DEBUG
using Godot;
using System;
using System.Collections.Generic;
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
            if (OS.GetCmdlineUserArgs().Contains("--managed") || OS.GetCmdlineUserArgs().Contains("--restored"))
            {
                bool managed = OS.GetCmdlineUserArgs().Contains("--managed");
                Check(path.Replace('\\', '/').Contains("/tmpbuild/pack-") && System.IO.File.Exists(path), "Isolated restart");
                AddChild(GD.Load<PackedScene>("res://scenes/main/Main.tscn").Instantiate<GameBootstrap>());
                var locale = new LocalizationService();
                locale.Load();
                StoryWorkshop.Load(locale);
                Check((StoryContent.Current.Events[0].Performance?.Lines.Length == 2) == managed, "managed performance");
                Check((StoryEventRules.Events.Single(d => d.Key.EventId == "ye_relief").Schedule ==
                    new StorySchedule(true, 0, 3, 2, 12)) == managed, "managed event schedule");
                Check((StoryEventRules.Events.Single(d => d.Key.EventId == "ye_relief").Group ==
                    new StoryGroup("relief", 8, 1, true, 2)) == managed, "managed event group");
                Check((StoryEventRules.TargetsFor("ye_relief") is { City: StoryCity.LeastFood, Officer: StoryOfficer.Smartest,
                    Faction: StoryFaction.WorstRelations, LoyaltyDelta: 3, Extra.Length: 1, Effects.Length: 1 }) == managed, "managed target rules");
                Check((StoryLinks.Tasks("ye_relief", "reserve").SingleOrDefault()?.Target == 6) == managed, "managed choices");
                Check((StoryEventRules.StateFor("ye_relief", "reserve")?.Changes?.Single().Key == "reserve_flag") == managed,
                    "managed choice state");
                Check((StoryEventRules.OddsFor("ye_relief", "reserve")?.Weights?.Pick(false, 4)?.Id == "great_failure") == managed,
                    "managed result weights");
                var preview = new WorldRepository().LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
                Check((preview.GetOfficer(66)!.Temperament == OfficerTemperament.Grateful) == managed &&
                    (StoryContent.Current.Rules.Loyalty!.Settings(preview).Months == 4) == managed &&
                    (preview.OfficerDecisionSettings.GetValueOrDefault("memory/救援/Weight") == 12) == managed &&
                    (StoryContent.Current.Rules.OfficerDecisions?.Limit == 17) == managed, "managed personality and weights");
                Check((StoryMods.Active != "") == managed && !StoryWorkshop.LoadFailed &&
                    (QuestRules.Spec("market_growth") != null) == managed &&
                    (EdictWorkshop.Find("decree_market") != null) == managed, "managed pack restart");
                Check((ScenarioWorkshop.Read()!.Values.GetValueOrDefault("city/5/Farm") == 71) == managed,
                    "managed workshop isolation");
                Check((StoryWorkshop.Find("ye_relief")?.Zh?.Title == "春耕賑災") == managed &&
                    (ChapterWorkshop.Find(StoryRules.Originals[0].Id)?.Bgm == "silent") == managed &&
                    (QuestWorkshop.Find("farm")?.Task.Months == 9) == managed, "managed overlay restart");
                if (managed) StoryMods.Select(null, locale, preview);
                GD.Print(managed ? "PACK MANAGED PASS" : "PACK RESTORED PASS");
                GetTree().Quit();
                return;
            }
            Check(path.Replace('\\', '/').Contains("/tmpbuild/pack-") && !System.IO.File.Exists(path), "Isolated profile required");
            var root = JsonNode.Parse(FileAccess.GetFileAsString("res://data/story/story1/story.json"))!;
            root["rules"]!["officerDecisions"]!["limit"] = 17;
            bool invalid = OS.GetCmdlineUserArgs().Contains("--invalid");
            root["events"]![0]!["effect"]!["food"] = 77;
            root["events"]![0]!["conditions"] = JsonNode.Parse("""
                {"all":[{"field":"Food","op":"AtLeast","value":1000}],
                 "any":[{"field":"Loyalty","op":"Below","value":71},{"field":"Farm","op":"Above","value":60}]}
                """);
            root["events"]![0]!["illustration"] = 5;
            root["events"]![0]!["performance"] = JsonNode.Parse("""
                {"lines":[{"text":"{5}請見","choices":[{"label":"傳","to":2,"state":{"changes":[{"action":"FlagOn","key":"audience"},
                  {"action":"Remember","key":"audience","pair":{"from":66,"to":1}},
                  {"action":"AddLoyalty","slot":1,"value":-1}]}},
                  {"label":"稍候","to":0,"decision":{"accept":false}}]},
                 {"role":"Target1","text":"主公","right":true,"background":"Palace","bgm":"silent"}]}
                """);
            root["events"]![0]!["targets"] = JsonNode.Parse("""
                {"city":"LeastFood","officer":"Smartest","faction":"WorstRelations","loyaltyDelta":3,
                 "extra":[{"city":"Fixed"}],"effects":[{"slot":2,"when":"Success","defense":2}]}
                """);
            root["events"]![0]!["group"] = JsonNode.Parse("""
                {"id":"relief","priority":8,"monthlyLimit":1,"exclusive":true,"weight":2}
                """);
            root["events"]![0]!["schedule"] = JsonNode.Parse("""
                {"dynamic":true,"delay":0,"interval":3,"limit":2,"window":12}
                """);
            root["events"]![0]!["state"] = JsonNode.Parse("""
                {"changes":[{"action":"Add","key":"relief","value":3}]}
                """);
            root["events"]![2]!["state"] = JsonNode.Parse("""
                {"all":[{"kind":"Accepted","key":"ye_relief"},{"kind":"FlagOn","key":"reserve_flag"}]}
                """);
            root["events"]![0]!["choices"] = JsonNode.Parse("""
                [{"id":"reserve","label":"留糧","task":"ye_fields","target":6,
                  "ai":{"slot":1,"grateful":12,"pragmatic":4,"bondWeight":1},
                  "state":{"changes":[{"action":"FlagOn","key":"reserve_flag","when":"Failure","result":"great_failure"}]},
                  "odds":{"percent":45,"failure":{"gold":25,"food":0,"loyalty":-3,"defense":0},
                      "weights":{"success":3,"failure":3,"results":[{"id":"great_failure","label":"大失敗",
                        "success":false,"weight":1,"effect":{"gold":100,"food":0,"loyalty":-10,"defense":0}}]},
                      "rules":[{"when":{"field":"Farm","op":"AtLeast","value":50},"percent":70}]},
                  "effect":{"gold":20,"food":0,"loyalty":2,"defense":0}}]
                """);
            root["events"]![2]!["path"] = "RollFailure";
            root["events"]![2]!["parentChoice"] = "reserve";
            root["events"]![2]!["parentResult"] = "great_failure";
            root["quests"]!.AsArray().Single(q => q!["id"]!.GetValue<string>() == "ye_fields")!["target"] = 8;
            root["quests"]!.AsArray().Add(JsonNode.Parse("""
                {"id":"market_growth","category":"realm","months":6,"reward":90,"metric":"commerce",
                 "target":6,"requires":"farm","difficulty":2}
                """));
            root["edicts"]!["replyMonths"] = 4;
            root["edicts"]!["grainMonth"] = 2;
            root["edicts"]!["decrees"] = JsonNode.Parse("""
                [{"id":"decree_market","year":184,"month":2,"faction":1,"trigger":"date","metric":"commerce",
                  "target":4,"replyMonths":2,"months":5,"gold":200,"difficulty":3,"acceptFavor":1,"completedFavor":5,
                  "completedMerit":12,"declinedFavor":-5,"declinedPrestige":-2,"failedFavor":-3,"failedPrestige":-1,
                  "zh":{"title":"興市詔","body":"命卿振興市集。"}}]
                """);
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
            Check((StoryLinks.Tasks("ye_relief", "reserve").SingleOrDefault()?.Target == 6) != invalid, "MOD choice");
            Check((QuestRules.Spec("market_growth") is { Metric: "commerce", Requires: "farm" }) != invalid, "MOD general quest");
            var world = new WorldRepository().LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
            world.Month = 2;
            foreach (var f in world.Factions) f.IsPlayer = f.Id == 4;
            var city = world.GetCity(5)!;
            city.Farm = 50;
            Check((StoryEventRules.OddsFor("ye_relief", "reserve")?.Chance(city) == 70) != invalid, "conditional MOD odds");
            city.Loyalty = 70;
            if (!invalid)
            {
                // The dynamic city selector considers all owned cities, including those outside Ye.
                foreach (var owned in world.Cities.Where(c => c.OwnerFactionId == 4)) owned.Food = 999;
                StoryEventRules.Collect(world);
                Check(StoryEventRules.Pending(world, 4) == null, "MOD event conditions");
            }
            city.Food = 1000;
            StoryEventRules.Collect(world);
            var e = StoryEventRules.Pending(world, 4)!;
            if (!invalid) Check(e.CityId == city.Id && e.TargetFactionId != null && e.TargetOfficerId != null, "MOD bound targets");
            Check(StoryDialogue.DefaultIllustration("ye_relief") == (invalid ? 2 : 5) &&
                StoryDialogue.Build(world, e, t)?.Illustration == (invalid ? 2 : 5), "active pack dialogue catalog and art");
            if (!invalid) Check(StoryDialogue.Build(world, e, t)?.Lines[1].OfficerId == e.TargetOfficerId, "MOD performance role");
            if (!invalid)
            {
                var route = StoryDialogue.Build(world, e, t)!.Start!();
                Check(StoryEventRules.Options(e.EventId).Single().Ai is { Slot: 1, Grateful: 12 }, "MOD actor preference");
                Check(route.Pick(0, 0, "傳") && route.State.StoryFlags.Contains("audience") &&
                    !world.StoryFlags.Contains("audience") && route.State.OfficerBonds.Single().Memories.Contains("audience") &&
                    world.OfficerBonds.Count == 0, "MOD branch isolation");
            }
            Check((t.Original(GameLanguage.TraditionalChinese, "story.ye_relief") == "測試") != invalid, "Text");
            Check(StoryEventRules.Resolve(world, e, true) && city.Food == (invalid ? 800 : 923), "Cost");
            if (!invalid) Check(e.ExtraTargets?.Length == 1 && e.TargetChanges?.Any(x => x.Slot == 2) == true, "MOD multi-target effects");
            Check(world.StoryVariables.GetValueOrDefault("relief") == (invalid ? 0 : 3), "MOD state mutation");
            Check(world.Quests.Single(q => q.Id == "ye_fields").Goal == (invalid ? 53 : 58), "Quest");
            foreach (var f in world.Factions) f.IsPlayer = f.Id == 1;
            Check(EdictRules.Issue(world, 1) != invalid, "Grain trigger");
            EdictWorkshop.Collect(world, 1);
            Check((EdictRules.Find(world, 1, "decree_market")?.Design is { Gold: 200 }) != invalid, "MOD edict");
            if (!invalid) Check(EdictRules.Find(world, 1)!.ReplyBy == QuestRules.Date(world) + 4, "Reply date");
            Check(QuestAchievements.Bonus(world.Quests.Single(q => q.Id == "ye_fields")).Score == (invalid ? 10 : 18), "Reward");
            foreach (var f in world.Factions) f.IsPlayer = f.Id == 2;
            world.ImperialCourt!.Granary = 200;
            DynamicEdicts.Collect(world, 2);
            Check(world.ImperialCourt.Edicts.Any(order => DynamicEdicts.Key(order.Id) == DynamicEdicts.Stock) != invalid,
                "Dynamic edict trigger");
            if (!invalid)
            {
                var settings = new ScenarioWorkshop();
                settings.Values["city/5/Farm"] = 71;
                settings.Values["officer/66/Temperament"] = (int)OfficerTemperament.Grateful;
                settings.Values["rules/loyalty/Months"] = 4;
                settings.Values["rules/bond/memory/救援/Weight"] = 12;
                Check(settings.Save(), "settings");
                var chapter = StoryRules.Originals[0];
                ChapterWorkshop.Save(chapter.Id, new(chapter, new("出征", "旁白", "出發"), null, "silent"));
                QuestWorkshop.Save("farm", new(QuestRules.Spec("farm")! with { Months = 9 }, new("農耕", "發展農業"), null));
                var edit = StoryWorkshop.Default(StoryEventRules.Originals.Single(e => e.Key.EventId == "ye_relief").Key);
                StoryWorkshop.Save(edit.Id, edit with { Zh = new("春耕賑災", "旁白", "報告", "回覆", "賑災", "同意"),
                    Policy = StoryWorkshop.PolicyFor(edit) }, t);
                var exported = StoryMods.Export("測試", t, world);
                var installed = StoryMods.Import(exported, t, world);
                Check(StoryMods.Import(path, t, world).Id != installed.Id, "raw story import");
                StoryMods.Select(installed, t, world);
                StoryWorkshop.Save(edit.Id, null, t);
                QuestWorkshop.Save("farm", null);
                ChapterWorkshop.Save(chapter.Id, null);
                Check(new ScenarioWorkshop().Save(), "restore local settings");
                System.IO.File.WriteAllText(path, FileAccess.GetFileAsString("res://data/story/story1/story.json"));
            }
            GD.Print(invalid ? "PACK FALLBACK PASS" : "PACK MOD PASS");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
#endif
