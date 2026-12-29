#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class CustomRulerFlow
{
    private async Task TestYellowTurbanChronicle(WorldRepository repo, string save)
    {
        var zh = new LocalizationService();
        zh.Load();
        var en = new LocalizationService();
        en.Load();
        en.SetLanguage(GameLanguage.English);
        WorldState Start(int side = 4)
        {
            var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
            foreach (var f in w.Factions) f.IsPlayer = f.Id == side;
            return w;
        }
        StoryRules.Chapter? At(WorldState w, int month)
        {
            w.Month = month;
            StoryRules.Collect(w);
            StoryRules.Collect(w);
            return StoryRules.Pending(w, w.Factions.Single(f => f.IsPlayer).Id);
        }
        void Expect(WorldState w, int month, string key)
        {
            var c = At(w, month);
            Check(c?.ScriptKey == "chapter." + key, $"BB2 month {month} expected {key}, got {c?.ScriptKey}");
            var a = StoryDialogue.BuildChapter(w, c!, zh);
            var b = StoryDialogue.BuildChapter(w, c!, en);
            ObserveBranch(c!, a, b);
            Check(a.Lines.Length == 2 && a.Lines[1].OfficerId == c!.Speaker &&
                a.Lines.Select((l, i) => l.Text != b.Lines[i].Text && l.Alternate == b.Lines[i].Text).All(x => x) &&
                zh.T(c.ScriptKey) != en.T(c.ScriptKey), "BB2 bilingual " + key);
            StoryRules.Finish(w, w.Factions.Single(f => f.IsPlayer).Id, c!);
        }
        void Accept(WorldState w, string id) => w.StoryEvents.Add(StoryEventRules.Events.Single(e =>
            e.Key.EventId == id).Key with { Status = StoryEventStatus.Accepted });
        foreach (var options in new[] { StoryPreferences.Full, StoryPreferences.Free, StoryPreferences.Strategy })
        {
            var w = Start(1);
            w.StoryOptions = options;
            for (int m = 2; m <= 12; m++)
            {
                var c = At(w, m);
                Check((c == null) == (m == 8), "BB2 monthly schedule " + m);
                if (c == null) continue;
                if (options.Scenes)
                {
                    ObserveBranch(c, StoryDialogue.BuildChapter(w, c, zh), StoryDialogue.BuildChapter(w, c, en));
                    Check(StoryDialogue.BuildChapter(w, c, zh).Start == null, "no foreign decision");
                    StoryRules.Finish(w, 1, c);
                }
                else StoryExperience.Automate(w, 1);
                Check(StoryRules.Pending(w, 1) == null, "BB2 no blocking scene");
            }
            Check(w.Stories.Count == 10 && w.Stories.All(s => s.Seen), "BB2 ten scenes exactly once");
        }
        GD.Print("BB2 CALENDAR AND THREE MODES OK");
        Check(StoryContent.Current.Chapters.Length == 10 &&
            StoryContent.Current.HistoricalEvents.Select(c => c.Id).SequenceEqual(
                new[] { "volunteers", "lu_zhi", "dong_zhuo", "remnants", "spring_fever", "northern_raids",
                    "jiangxia_mutiny", "solar_eclipse", "title_sale", "white_wave", "turban_reckoning" }), "Story 01 chapter budget");
        var reports = Start(1);
        foreach (var report in StoryContent.Current.HistoricalEvents.Where(c => c.Year > 184))
        {
            reports.Year = report.Year;
            Expect(reports, report.Month, report.Id);
        }
        var later = Start(1);
        foreach (var city in later.Cities.Where(c => c.OwnerFactionId == 4)) city.OwnerFactionId = 2;
        later.Year = 185;
        Expect(later, 3, "liangzhou");
        later.Year = 187;
        Expect(later, 6, "zhang_chun");
        Check(repo.SaveGame(save, later), "Story 01 late save");
        later = repo.LoadSavedGame(save)!;
        Check(At(later, 6) == null, "Story 01 no repeat after loading");
        later.Year = 188;
        Expect(later, 3, "governors");
        Expect(later, 8, "western_garden");
        Expect(later, 12, "turban_reckoning.peace");
        var displaced = Start(1);
        displaced.Year = 188;
        displaced.GetCity(9)!.OwnerFactionId = 4;
        Expect(displaced, 3, "governors.local");
        Expect(displaced, 8, "western_garden.local");
        Expect(displaced, 12, "turban_reckoning.capital");
        var divided = Start(3);
        divided.Year = 188;
        divided.GetCity(9)!.OwnerFactionId = 3;
        Expect(divided, 12, "turban_reckoning.divided");
        GD.Print("STORY 01 CALENDAR 185-188 AND DISPLACED COURT PASS");
        var decisions = StoryContent.Current.Events.Where(e => e.Year > 184 && e.Quest != null).ToArray();
        Check(decisions.Select(e => e.Faction).Order().SequenceEqual(Enumerable.Range(1, 10)), "ten regional decisions");
        foreach (var e in decisions)
        {
            var mission = StoryContent.Current.Missions.Single(m => m.Faction == e.Faction && m.Chapter != "yellow_sky");
            var when = StoryContent.Current.Chapters.Single(c => c.Id == mission.Chapter);
            var state = Start(e.Faction);
            state.Year = when.Year;
            At(state, when.Month);
            FactionMissions.Collect(state);
            FactionMissions.Collect(state);
            var objective = state.Quests.Single(q => q.Id == mission.Task.Id);
            var home = state.GetCity(objective.CityId)!;
            switch (mission.Task.Metric)
            {
                case "troops": home.InfantryTroops += mission.Task.Target; break;
                case "horses": home.Horses = objective.Goal; break;
                case "commerce": home.Commercial = objective.Goal; break;
                case "food": home.Food = objective.Goal; break;
                case "defense": home.Defense = objective.Goal; break;
            }
            int gold = home.Gold;
            QuestRules.Update(state, true);
            QuestRules.Update(state, true);
            Check(objective.Status == QuestStatus.Completed && home.Gold == gold + 140, "mission reward " + e.Id);
            TestRegionalRoutes(repo, save, Start, e.Id);
        }
        GD.Print("STORY 01 TEN MISSIONS, FORTY DECISION PATHS AND FORTY SAVED BRANCHES PASS");
        TestNamedRoutes(repo, save, Start, zh, en, 10);
        GD.Print("STORY 01 TWENTY NAMED OFFICERS AND EIGHTY DECISION PATHS PASS");
        var lost = Start(2);
        lost.GetCity(9)!.OwnerFactionId = 4;
        Expect(lost, 3, "three_armies.displaced");
        Check(At(lost, 5) == null && At(lost, 6) == null && At(lost, 7) == null, "no court in captured Luoyang");
        Expect(lost, 10, "guangzong.capital");
        Expect(lost, 11, "remnants.gates");
        Expect(lost, 12, "honors.new_court");
        var collapsed = Start(1);
        foreach (var city in collapsed.Cities.Where(c => c.OwnerFactionId == 4)) city.OwnerFactionId = 2;
        var peace = Start(1);
        foreach (var city in peace.Cities.Where(c => c.OwnerFactionId == 4)) city.OwnerFactionId = 2;
        peace.Year = 188;
        Expect(peace, 12, "turban_reckoning.peace");
        Check(At(collapsed, 4) == null && At(collapsed, 9) == null && At(collapsed, 10) == null, "no defeated rebels");
        Expect(collapsed, 11, "remnants.disarmed");
        Expect(collapsed, 12, "honors");
        var vacant = Start();
        foreach (var city in vacant.Cities.Where(c => c.OwnerFactionId == 2)) city.OwnerFactionId = 1;
        Expect(vacant, 10, "guangzong.withdrawal");
        Expect(vacant, 12, "honors.vacuum");
        var officers = Start(1);
        officers.GetOfficer(1)!.CaptiveFactionId = 4;
        officers.GetOfficer(129)!.IsDead = true;
        officers.GetOfficer(128)!.CaptiveFactionId = 4;
        officers.GetOfficer(62)!.IsDead = true;
        officers.GetOfficer(66)!.IsDead = true;
        officers.GetFaction(4)!.RulerOfficerId = 67;
        Expect(officers, 4, "volunteers.watch");
        Expect(officers, 5, "changshe.relief");
        Expect(officers, 6, "lu_zhi.inquiry");
        Expect(officers, 7, "dong_zhuo.local");
        Expect(officers, 9, "zhang_illness.successor");
        Expect(officers, 10, "guangzong.reserve");
        officers.GetCity(9)!.OwnerFactionId = 1;
        Expect(officers, 12, "honors.exile");
        var inherited = Start();
        Accept(inherited, "luoyang_guard");
        Accept(inherited, "ye_relief");
        Expect(inherited, 5, "changshe.guarded");
        Expect(inherited, 11, "remnants.grain");
        Expect(inherited, 12, "honors.unfinished");
        GD.Print("BB2 FALLBACKS AND INHERITED CONSEQUENCES OK");
        foreach (int i in Enumerable.Range(0, 3))
        {
            var w = Start();
            var c = At(w, 9)!;
            var scene = StoryDialogue.BuildChapter(w, c, zh);
            Check(scene.OrderAtEnd, "BB2 decision missing");
            var stage = new StoryStage();
            _main.GetNode<Control>("GameStartMenu/Root").AddChild(stage);
            int finishes = 0;
            stage.Present(scene, zh, zh.T(c.ScriptKey), _ => null, () =>
            {
                finishes++;
                StoryRules.Finish(w, 4, c, stage.Conversation);
                StoryArchive.Capture(w, 4, c.Id, stage.Recording(), zh);
            }, decision: false);
            await WaitFrames();
            stage._Process(20);
            await Press("StoryNext");
            stage._Process(20);
            await WaitFrames();
            Check(Find<Button>("StoryPath" + i)?.IsVisibleInTree() == true, "BB2 visible orders");
            await Press("StoryPath" + i);
            Check(finishes == 1 && StoryRules.Find(w, 4, c.Id)?.Replies?.Single().Option == i + 1 &&
                StoryRules.Pending(w, 4) == null, "BB2 one order");
            Check(repo.SaveGame(save, w), "BB2 save");
            var loaded = repo.LoadSavedGame(save)!;
            var archive = StoryGallery.ForDisplay(loaded.StoryRecordings.Single(), en);
            Check(archive.Effect == en.T("chronicle.order." + YellowTurbanChronicle.Orders[i]) &&
                archive.Lines.All(l => l.Direction == null), "BB2 order in archive");
            Expect(loaded, 10, "guangzong." + new[] { "medicine", "seal", "march" }[i]);
        }
        GD.Print("BB2 CHOICES SAVE RELOAD AND GALLERY PASS");
    }
}
#endif
