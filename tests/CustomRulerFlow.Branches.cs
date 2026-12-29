#if DEBUG
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class CustomRulerFlow
{
    private Dictionary<string, StoryDialogue.Scene>? _branchAudit;

    private void ObserveBranch(StoryRules.Chapter chapter, StoryDialogue.Scene zh, StoryDialogue.Scene en)
    {
        if (_branchAudit == null) return;
        Check(zh.Lines.Length == 2 && en.Lines.Length == 2 && zh.Illustration == en.Illustration &&
            zh.Picture == en.Picture && zh.Lines[1].OfficerId == chapter.Speaker &&
            zh.Lines.Zip(en.Lines).All(pair => pair.First.OfficerId == pair.Second.OfficerId &&
                pair.First.Text == pair.Second.Alternate && pair.Second.Text == pair.First.Alternate &&
                !string.IsNullOrWhiteSpace(pair.First.Text) && !string.IsNullOrWhiteSpace(pair.Second.Text)),
            "localization " + chapter.ScriptKey);
        if (_branchAudit.TryAdd(chapter.ScriptKey, zh))
            GD.Print("ROUTE ", chapter.ScriptKey);
    }

    private async Task AuditBranches(WorldRepository repo, string save)
    {
        GetWindow().Title = "3Kingdom Branch QA";
        var folder = ProjectSettings.GlobalizePath("user://branches-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(folder);
        GD.Print("BRANCH OUTPUT ", folder);
        var zh = new LocalizationService();
        zh.Load();
        var en = new LocalizationService();
        en.Load();
        en.SetLanguage(GameLanguage.English);
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--natural-window"))
        {
            GetWindow().Title = "3Kingdom Natural QA";
            await NaturalWindow(folder, args);
            GD.Print("NATURAL WINDOW PASS");
            return;
        }
        if (args.Contains("--defeat-window"))
        {
            GetWindow().Title = "3Kingdom Defeat QA";
            await TestDefeatWindow(repo, save, folder, args.Contains("--english"));
            GD.Print("DEFEAT WINDOW PASS");
            return;
        }
        if (args.Contains("--ending-window"))
        {
            GetWindow().Title = "3Kingdom Ending QA";
            await TestEndingWindow(repo, save, folder, args.Contains("--english"));
            GD.Print("UNIFICATION WINDOW PASS");
            return;
        }
        if (args.Contains("--victory-window"))
        {
            GetWindow().Title = "3Kingdom Victory QA";
            await TestLastFactionWindow(repo, folder);
            _main.ReturnToMainMenu();
            await WaitFrames();
            _branchAudit = new();
            await TestLaterChronicle(repo, save, 7);
            if (DisplayServer.GetName() != "headless") await ShowBranches(folder, zh);
            GD.Print("VICTORY AND ENDINGS PASS");
            return;
        }
        using var events = new System.IO.StreamWriter(folder + "/decisions.csv") { AutoFlush = true };
        events.WriteLine("story,event,option,food,gold,loyalty,defense");
        for (int story = 1; story <= 7; story++)
        {
            if (args.Contains("--decision-window"))
            {
                var hud = await OpenStoryCampaign(story, new[] { 4, 6, 10, 11, 1, 3, 10 }[story-1]);
                await AuditDecisions(repo, story, StoryContent.Current, zh, en, events, hud, folder);
                _main.ReturnToMainMenu();
                await WaitFrames();
                continue;
            }
            _branchAudit = new();
            if (story == 1) await TestYellowTurbanChronicle(repo, save);
            else await TestLaterChronicle(repo, save, story);
            var pack = StoryContent.Current;
            var expected = pack.Translations.Keys.ToHashSet();
            if (story == 1)
            {
                using var doc = System.Text.Json.JsonDocument.Parse(FileAccess.GetFileAsString(
                    "res://data/localization/story-dialogue.locale.json"));
                expected.UnionWith(doc.RootElement.EnumerateObject().Select(p => p.Name));
            }
            var scripts = expected.Where(k => k.StartsWith("chapter.") && k.EndsWith(".intro"))
                .Select(k => k[..^6]).ToHashSet();
            Check(scripts.SetEquals(_branchAudit.Keys), "missing branches " + string.Join(", ", scripts.Except(_branchAudit.Keys))
                + " extra " + string.Join(", ", _branchAudit.Keys.Except(scripts)));
            GD.Print("BRANCHES ", story, " ", _branchAudit.Count);
            if (!args.Contains("--scenes-only")) await AuditDecisions(repo, story, pack, zh, en, events);
            if (DisplayServer.GetName() != "headless") await ShowBranches(folder, zh);
        }
        GD.Print("BRANCH AUDIT PASS");
    }

    private async Task TestLastFactionWindow(WorldRepository repo, string folder)
    {
        var hud = await OpenStoryCampaign(7, 10);
        var text = hud.MainHudLocalization!;
        foreach (var (held, opponent) in new[] { (47, true), (47, false), (1, true), (1, false), (48, false) })
        {
            var w = repo.LoadScenario(StoryContent.SeventhPath, CampaignMode.Historical)!;
            foreach (var faction in w.Factions) faction.IsPlayer = faction.Id == 10;
            var cities = w.Cities.OrderByDescending(c => c.OwnerFactionId == 10).ToArray();
            for (int i = 0; i < cities.Length; i++)
                cities[i].OwnerFactionId = i < held ? 10 : opponent && i == held ? 1 : 0;
            text.SetLanguage(held == 1 ? GameLanguage.English : GameLanguage.TraditionalChinese);
            Find<Button>("ClearLogButton").EmitSignal(Button.SignalName.Pressed);
            hud.ApplyLoadedWorld(w);
            await WaitFrames();
            string key = $"cities-{held}-rival-{opponent}";
            if (DisplayServer.GetName() != "headless")
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var shot = GetViewport().GetTexture().GetImage();
                Check(shot.SaveJpg($"{folder}/{key}.jpg", .92f) == Error.Ok, key);
            }
            string victory = text.T("log.victory_last_faction");
            Check(victory != "log.victory_last_faction" && hud.MainHudEndTurnButton!.Disabled == !opponent &&
                hud.MainHudLogText!.GetParsedText().Contains(victory) == !opponent, key + " victory state");
            GD.Print("VICTORY HUD PASS ", key);
        }
    }

    private async Task AuditDecisions(WorldRepository repo, int story, StoryContent.Pack pack,
        LocalizationService zh, LocalizationService en, System.IO.StreamWriter log,
        HudController? hud = null, string? folder = null)
    {
        int count = 0;
        foreach (var e in pack.Events)
        {
            string option = e.Limited != null ? StoryEventRules.Limited : e.Choices!.Single().Id;
            foreach (string action in new[] { "main", "decline", option })
            {
                var w = repo.LoadScenario($"res://data/scenarios/story{story}_scenario.json", CampaignMode.Historical)!;
                foreach (var f in w.Factions) f.IsPlayer = f.Id == e.Faction;
                string label = $"{story} {e.Id} {action}";
                StoryEventRecord Offer(StoryContent.Event row)
                {
                    w.Year = row.Year;
                    w.Month = row.Month;
                    foreach (var town in w.Cities.Where(c => c.OwnerFactionId == row.Faction))
                    {
                        town.Gold = town.Food = 2000;
                        town.Loyalty = town.Defense = town.Farm = 50;
                    }
                    StoryEventRules.Collect(w);
                    var entry = StoryEventRules.Pending(w, row.Faction);
                    Check(entry?.EventId == row.Id, label + " expected " + row.Id + " got " + entry?.EventId);
                    return entry!;
                }
                if (e.Parent != null)
                {
                    var parent = pack.Events.Single(p => p.Id == e.Parent);
                    var prior = Offer(parent);
                    Check(StoryEventRules.Resolve(w, prior, e.Path != StoryEventRules.Branch.Declined, e.ParentChoice),
                        label + " parent");
                    if (e.RequiredQuest != null)
                    {
                        var job = w.Quests.Single(q => q.Id == e.RequiredQuest);
                        var home = w.GetCity(job.CityId)!;
                        if (e.Path == StoryEventRules.Branch.Success) home.Farm = home.Defense = job.Goal;
                        w.Year = job.Deadline / 12;
                        w.Month = job.Deadline % 12 + 1;
                        QuestRules.Update(w, true);
                        Check(job.Status == (e.Path == StoryEventRules.Branch.Success ? QuestStatus.Completed :
                            QuestStatus.Failed), label + " settlement");
                    }
                }
                var entry = Offer(e);
                var city = w.GetCity(entry.CityId)!;
                if (e.Parent != null)
                    Check(w.StoryEvents.Count(x => pack.Events.Any(s => s.Id == x.EventId && s.Parent == e.Parent)) == 1,
                        label + " conflicting follow-ups");
                if (action == StoryEventRules.Limited)
                {
                    Check(!StoryEventRules.AvailableOptions(w, entry).Any(), label + " unexpected limited offer");
                    city.Gold = (e.Effect.Gold + 1) / 2;
                    city.Food = (e.Effect.Food + 1) / 2;
                    Check(!StoryEventRules.Resolve(w, entry, true), label + " unaffordable action");
                }
                string? choice = action == option ? action : null;
                if (choice != null)
                    Check(StoryEventRules.AvailableOptions(w, entry).Any(c => c.Id == choice &&
                        !string.IsNullOrWhiteSpace(c.Label) && !string.IsNullOrWhiteSpace(c.En)), label + " choice");
                if (action == "main")
                {
                    var a = StoryDialogue.Build(w, entry, zh);
                    var b = StoryDialogue.Build(w, entry, en);
                    Check(a != null && b != null && a.Lines.Length == b.Lines.Length && a.Lines.Length > 0 &&
                        a.Lines.Zip(b.Lines).All(p => p.First.OfficerId == p.Second.OfficerId &&
                            p.First.Text != p.Second.Text && !string.IsNullOrWhiteSpace(p.First.Text) &&
                            !string.IsNullOrWhiteSpace(p.Second.Text)), label + " event dialogue");
                }
                var terms = StoryEventRules.Offer(w, entry, choice);
                int gold = city.Gold, food = city.Food, loyalty = city.Loyalty, defense = city.Defense;
                bool accept = action != "decline";
                if (hud == null)
                    Check(StoryEventRules.Resolve(w, entry, accept, choice), label + " resolve");
                else
                {
                    // Prepare an independent decision without replaying its introduction three times.
                    w.StoryOptions = StoryPreferences.Full with { Scenes = false };
                    w.GetFaction(e.Faction)!.CouncilClosedYear = w.Year;
                    Find<Button>("ClearLogButton").EmitSignal(Button.SignalName.Pressed);
                    hud.MainHudTurnManager!.Initialize(w);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    string name = action switch
                    {
                        "main" => "StoryAccept", "decline" => "StoryDecline",
                        StoryEventRules.Limited => "StoryLimited", _ => "StoryChoice_" + action
                    };
                    var button = Find<Button>(name);
                    Check(button != null && button.IsVisibleInTree() && !button.Disabled &&
                        GetViewport().GetVisibleRect().Encloses(button.GetGlobalRect()), label + " button " + name);
                    if (choice != null)
                    {
                        Check(Find<Button>("StoryAccept").Disabled == (choice == StoryEventRules.Limited),
                            label + " funding");
                        using var image = GetViewport().GetTexture().GetImage();
                        Check(image.SaveJpg($"{folder}/{e.Id}.jpg", .85f) == Error.Ok, label + " capture");
                    }
                    await Press(button!);
                }
                Check(terms != null && entry.Status == (accept ? StoryEventStatus.Accepted : StoryEventStatus.Declined) &&
                    entry.ChoiceId == choice && !StoryEventRules.Resolve(w, entry, true), label + " resolve");
                Check(city.Gold == gold - (accept ? terms!.Gold : 0) && city.Food == food - (accept ? terms!.Food : 0)
                    && city.Loyalty == loyalty + (accept ? terms!.Loyalty : 0) &&
                    city.Defense == defense + (accept ? terms!.Defense : 0), label + " costs");
                log.WriteLine($"{story},{e.Id},{action},{food-city.Food},{gold-city.Gold},{city.Loyalty-loyalty},{city.Defense-defense}");
                count++;
            }
        }
        GD.Print("DECISIONS ", story, " ", count);
    }

    private async Task ShowBranches(string folder, LocalizationService text)
    {
        var portraits = new Dictionary<int, Texture2D>();
        foreach (var sheet in OfficerPortraitSheets.All())
        {
            using var doc = System.Text.Json.JsonDocument.Parse(FileAccess.GetFileAsString(sheet.MappingPath));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                int Field(string name) => item.GetProperty(name).GetInt32();
                int id = Field("charId");
                if (_branchAudit!.Values.Any(s => s.Ruler == id))
                    portraits[id] = new AtlasTexture { Atlas = GD.Load<Texture2D>(sheet.SheetPath),
                        Region = new Rect2(Field("x"), Field("y"), Field("width"), Field("height")) };
            }
        }
        foreach (var (key, scene) in _branchAudit!)
        {
            var stage = new StoryStage();
            _main.GetNode<Control>("GameStartMenu/Root").AddChild(stage);
            bool ended = false;
            stage.Present(scene, text, text.T(key), id => portraits[id], () => ended = true, decision: false);
            for (int i = 0; i < scene.Lines.Length; i++)
            {
                stage._Process(30);
                for (int j = 0; j < 3; j++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var line = Find<Label>("StoryLine");
                var speech = scene.Lines[i];
                var pic = Find<TextureRect>("StoryBackground");
                string asset = i == 0 && scene.Illustration > 0 ? StoryDialogue.Illustrations[scene.Illustration-1] :
                    StoryDialogue.BackgroundPath(scene.Picture);
                Check(line.Text == speech.Text && line.GetVisibleLineCount() >= line.GetLineCount() &&
                    Find<Label>("StorySpeaker").Text == speech.Speaker && pic.Texture.ResourcePath == asset &&
                    Find<PanelContainer>("StoryRuler").IsVisibleInTree() == (speech.OfficerId != 0), key + " display");
                using var shot = GetViewport().GetTexture().GetImage();
                Check(shot.SaveJpg($"{folder}/{key}.{i}.jpg", .9f) == Error.Ok, key + " capture");
                await Press("StoryNext");
            }
            Check(ended, key + " finish");
        }
    }
}
#endif
