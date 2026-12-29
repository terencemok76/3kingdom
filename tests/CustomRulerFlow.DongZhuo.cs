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
    private static void TestRegionalRoutes(WorldRepository repo, string save, Func<int, WorldState> Start, string id)
    {
        var e = StoryContent.Current.Events.Single(item => item.Id == id);
        foreach (var path in new[] { "Success", "Setback", "Accepted", "Declined" })
        {
            var w = Start(e.Faction);
            w.Year = e.Year;
            w.Month = e.Month;
            var town = w.GetCity(e.City)!;
            town.Farm = town.Defense = town.Loyalty = 50;
            town.Gold = town.Food = 1000;
            StoryEventRules.Collect(w);
            var entry = StoryEventRules.Pending(w, e.Faction)!;
            bool alternate = path == "Accepted", decline = path == "Declined";
            var cost = alternate ? e.Choices!.Single().Effect : e.Effect;
            Check(entry?.EventId == e.Id && StoryEventRules.Resolve(w, entry, !decline, alternate ? "local" : null)
                && !StoryEventRules.Resolve(w, entry, true), "one decision " + e.Id);
            Check(town.Gold == 1000 - (decline ? 0 : cost.Gold) && town.Food == 1000 - (decline ? 0 : cost.Food)
                && town.Loyalty == 50 + (decline ? 0 : cost.Loyalty) && town.Defense == 50 + (decline ? 0 : cost.Defense),
                "regional costs " + e.Id);
            var job = w.Quests.SingleOrDefault(q => q.Id == e.Quest);
            Check((job == null) == (alternate || decline), "main quest only " + e.Id);
            if (job != null)
            {
                if (path == "Success") town.Farm = town.Defense = job.Goal;
                int before = town.Gold;
                w.Year = job.Deadline / 12;
                w.Month = job.Deadline % 12 + 1;
                QuestRules.Update(w, true);
                QuestRules.Update(w, true);
                Check(job.Status == (path == "Success" ? QuestStatus.Completed : QuestStatus.Failed)
                    && town.Gold == before + (path == "Success" ? 80 : 0), "regional settlement " + e.Id);
            }
            Check(repo.SaveGame(save, w), "save decision");
            w = repo.LoadSavedGame(save)!;
            w.Year = e.Year + (e.Month + 4) / 12;
            w.Month = (e.Month + 4) % 12 + 1;
            StoryEventRules.Collect(w);
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Single(x => x.FactionId == e.Faction && x.EventId != e.Id).EventId ==
                e.Id + "_" + path.ToLowerInvariant(), "exclusive follow-up " + e.Id + path);
        }
    }

    private static void TestNamedRoutes(WorldRepository repo, string save, Func<int, WorldState> Start,
        LocalizationService zh, LocalizationService en, int count)
    {
        var personal = StoryContent.Current.Events.Where(e => e.Targets?.Officer == StoryOfficer.Named).ToArray();
        Check(personal.Length == 20 && personal.Select(e => e.Faction).Distinct().Count() == count, "named officer coverage");
        foreach (var e in personal)
        {
            WorldState Setup()
            {
                var w = Start(e.Faction);
                w.Year = e.Year;
                w.Month = e.Month;
                var hero = w.GetOfficer(e.Adviser)!;
                hero.Loyalty = 70;
                var city = w.GetCity(hero.CityId)!;
                city.Gold = city.Food = 1000;
                city.Loyalty = city.Defense = 50;
                return w;
            }
            var unavailable = Setup();
            var actor = unavailable.GetOfficer(e.Adviser)!;
            actor.IsDead = true;
            StoryEventRules.Collect(unavailable);
            actor.IsDead = false;
            actor.CaptiveFactionId = e.Faction == 1 ? 2 : 1;
            StoryEventRules.Collect(unavailable);
            actor.CaptiveFactionId = 0;
            unavailable.GetFaction(e.Faction)!.OfficerIds.Remove(e.Adviser);
            StoryEventRules.Collect(unavailable);
            Check(unavailable.StoryEvents.All(x => x.EventId != e.Id), "no substitute for " + e.Id);
            foreach (var route in new[] { "trust", "main", "decline", "capture" })
            {
                var w = Setup();
                StoryEventRules.Collect(w);
                var entry = StoryEventRules.Pending(w, e.Faction)!;
                Check(entry?.EventId == e.Id && entry.TargetOfficerId == e.Adviser &&
                    StoryDialogue.Build(w, entry, zh)?.Adviser == e.Adviser &&
                    StoryDialogue.Build(w, entry, en)?.Adviser == e.Adviser, "named speaker " + e.Id);
                if (route == "trust")
                {
                    Check(repo.SaveGame(save, w), "save named event");
                    w = repo.LoadSavedGame(save)!;
                    entry = StoryEventRules.Pending(w, e.Faction)!;
                    Check(entry.TargetOfficerId == e.Adviser, "retained officer " + e.Id);
                }
                var hero = w.GetOfficer(e.Adviser)!;
                if (route == "capture") hero.CaptiveFactionId = e.Faction == 1 ? 2 : 1;
                bool ok = StoryEventRules.Resolve(w, entry!, route != "decline", route == "trust" ? "trust" : null);
                var cost = route == "trust" ? e.Choices!.Single().Effect : route == "main" ? e.Effect :
                    new StoryEventRules.Terms(0, 0, 0, 0);
                var town = w.GetCity(hero.CityId)!;
                Check(ok == (route != "capture") && !StoryEventRules.Resolve(w, entry!, true, "trust") &&
                    hero.Loyalty == (route == "trust" ? 74 : 70) && town.Gold == 1000 - cost.Gold &&
                    town.Food == 1000 - cost.Food && town.Defense == 50 + cost.Defense &&
                    town.Loyalty == 50 + cost.Loyalty, "named settlement " + e.Id + route);
            }
        }
    }

    private async Task TestLaterChronicle(WorldRepository repo, string save, int number)
    {
        var (scenario, path, tag, year, lord, ruler, chapters, reports) = number switch
        {
            7 => (StoryContent.Seventh, StoryContent.SeventhPath, "TK", 220, 10, 22, 10, 20),
            6 => (StoryContent.Sixth, StoryContent.SixthPath, "CB", 208, 3, 41, 10, 18),
            5 => (StoryContent.Fifth, StoryContent.FifthPath, "LZ", 207, 1, 1, 4, 7),
            4 => (StoryContent.Fourth, StoryContent.FourthPath, "GD", 200, 11, 63, 8, 12),
            3 => (StoryContent.Third, StoryContent.ThirdPath, "RW", 194, 10, 21, 9, 12),
            _ => (StoryContent.Second, StoryContent.SecondPath, "DZ", 189, 6, 62, 8, 11)
        };
        var zh = new LocalizationService();
        zh.Load();
        var en = new LocalizationService();
        en.Load();
        en.SetLanguage(GameLanguage.English);
        WorldState Start(int side)
        {
            var w = repo.LoadScenario(path, CampaignMode.Historical)!;
            foreach (var f in w.Factions) f.IsPlayer = f.Id == side;
            return w;
        }
        var state = Start(2);
        var pack = StoryContent.Current;
        var diagnostics = StoryDiagnostics.Check(state, zh);
        Check(diagnostics.Errors.Count == 0, string.Join(", ", diagnostics.Errors.Take(5)));
        GD.Print($"{tag} diagnostics {diagnostics.Warnings.Count} warnings " + string.Join(", ", diagnostics.Warnings.Take(3)));
        Check(pack.Scenario == scenario && pack.Chapters.Length == chapters && pack.HistoricalEvents.Length == reports &&
            state.Factions.Count == 13 && state.Cities.Count == 48 && state.Officers.Count == 450 &&
            state.GetOfficer(66)!.IsDead && state.Factions.All(f => StoryRules.Available(state, f.Id, f.RulerOfficerId)),
            "starting roster");
        int firstCG = number switch { 6 => 47, 7 => 61, _ => (number - 1) * 10 + 1 };
        if (number is 2 or 3 or 4)
            Check(pack.Calendar.Where(c => c.Illustration > 0).Select(c => c.Illustration).OrderBy(i => i)
                .SequenceEqual(Enumerable.Range(firstCG, 10)), tag + " CG coverage");
        var shownArt = new System.Collections.Generic.HashSet<int>();
        void Scene(WorldState w, string id, string? variant = null)
        {
            var when = pack.Calendar.Single(c => c.Id == id);
            w.Year = when.Year;
            w.Month = when.Month;
            StoryRules.Collect(w);
            StoryRules.Collect(w);
            int viewer = w.Factions.Single(f => f.IsPlayer).Id;
            var c = StoryRules.Pending(w, viewer);
            Check(c?.Id == id && (variant == null || c.Variant == variant), $"{tag} {id}/{variant} got {c?.ScriptKey}");
            var a = StoryDialogue.BuildChapter(w, c!, zh);
            var b = StoryDialogue.BuildChapter(w, c!, en);
            ObserveBranch(c!, a, b);
            if (number is 2 or 3 or 4 or 5 or 6 or 7)
            {
                int expected = (id, c!.Variant) switch
                {
                    ("lz_visits", "wu") => 45,
                    ("cb_slope", "safe") => 49,
                    ("cb_fire", "cut") => 53,
                    ("cb_ford", "liao") => 57,
                    ("cb_river", "wu") => 60,
                    ("tk_claim", "shu") => 62,
                    ("tk_camps", "fire") => 63,
                    ("tk_trust", "shan") => 64,
                    ("tk_south", "trade") => 65,
                    ("tk_north", "west") => 66,
                    ("tk_wu", "king") => 67,
                    ("tk_star", "loss") => 68,
                    ("tk_coup", "sima") => 69,
                    ("tk_shu", "raid") => 70,
                    ("tk_end", "one") => 73,
                    ("tk_end", "new") => 74,
                    (_, "") => when.Illustration,
                    _ => 0
                };
                Check(a.Illustration == expected && b.Illustration == expected, "CG for " + c.ScriptKey);
                if (number == 5 && c.Variant == "wu")
                {
                    var backdrop = id == "lz_visits" ? StoryDialogue.Background.Harbor : StoryDialogue.Background.Council;
                    Check(a.Picture == backdrop && b.Picture == backdrop, "Wu dialogue backdrop " + id);
                }
                if (expected > 0) shownArt.Add(expected);
            }
            Check(a.Lines.Length == 2 && a.Lines.Select((l,i) => l.Text != b.Lines[i].Text &&
                l.Alternate == b.Lines[i].Text).All(x => x) && zh.T(c!.ScriptKey) != en.T(c.ScriptKey), id);
            StoryRules.Finish(w, viewer, c!);
            if (number is 3 or 4 or 5 or 6 or 7 && a.Illustration > 0)
            {
                StoryArchive.Capture(w, viewer, id, a, zh);
                var recording = w.StoryRecordings.Single(r => r.Scene == id && r.Viewer == viewer);
                Check(StoryGallery.ForDisplay(recording, en).Illustration == a.Illustration,
                    "CG survives localized replay " + id);
            }
        }
        void Order(WorldState w, string id)
        {
            var e = pack.Events.Single(e => e.Id == id);
            w.Year = e.Year;
            w.Month = e.Month;
            w.GetCity(e.City)!.Food = w.GetCity(e.City)!.Gold = 1000;
            StoryEventRules.Collect(w);
            var entry = StoryEventRules.Pending(w, e.Faction);
            if (id == "lz_second" && entry?.EventId == id)
            {
                var scene = StoryDialogue.Build(w, entry, zh)!;
                Check(scene.Illustration == 43 && StoryDialogue.Build(w, entry, en)?.Illustration == 43,
                    "second visit before deciding");
                StoryRules.FinishDialogue(w, entry, id);
                StoryArchive.Capture(w, e.Faction, id, scene, zh, entry);
                shownArt.Add(scene.Illustration);
            }
            Check(entry?.EventId == id && StoryEventRules.Resolve(w, entry, true), "order " + id);
        }
        foreach (var row in pack.Calendar.OrderBy(c => c.Year * 12 + c.Month))
            Scene(state, row.Id);
        if (number == 7)
            TestThreeKingdoms(repo, save, state, Start, Scene, Order);
        else if (number == 6)
        {
            Check(state.Stories.Count == 28 && state.ImperialCourt?.SeatCityId == 11 &&
                state.GetOfficer(40)!.IsDead && StoryRules.Available(state, 1, 4), "208 roster");
            var disrupted = Start(13);
            disrupted.GetOfficer(disrupted.GetFaction(9)!.RulerOfficerId)!.CaptiveFactionId = 10;
            disrupted.GetOfficer(disrupted.GetFaction(13)!.RulerOfficerId)!.CaptiveFactionId = 10;
            Scene(disrupted, "cb_grainroad");
            // Exercise both sides of simultaneous offers with a controlled response from the other ruler.
            void Reply(WorldState w, string id, string? choice = null)
            {
                var e = StoryEventRules.Events.Single(e => e.Key.EventId == id);
                w.StoryEvents.RemoveAll(x => x.EventId == id);
                w.StoryEvents.Add(e.Key with { Status = StoryEventStatus.Accepted, ChoiceId = choice });
            }
            var sun = Start(3);
            Order(sun, "cb_council");
            Reply(sun, "cb_envoy");
            Check(repo.SaveGame(save, sun), "save joint offer");
            var fighting = repo.LoadSavedGame(save)!;
            fighting.ActiveBattleCampaigns.Add(new() { AttackerFactionId = 1, DefenderFactionId = 3 });
            Scene(fighting, "cb_pact", "split");
            Check(!CommandDiplomacyRules.HasActiveDiplomacyBlock(fighting, 1, 3), "no pact during battle");
            var peace = repo.LoadSavedGame(save)!;
            Reply(peace, "cb_council", "local");
            Reply(peace, "cb_terms");
            Scene(peace, "cb_pact", "peace");
            Check(peace.GetDiplomacyRelation(3, 10) is { Status: DiplomacyStatusType.Truce, RemainingMonths: 6 },
                "six month truce");
            int stock = peace.GetCity(23)!.Food;
            Scene(peace, "cb_fire", "quiet");
            Check(peace.GetCity(23)!.Food == stock, "truce protects supplies");
            Scene(sun, "cb_pact", "");
            Check(sun.GetDiplomacyRelation(1, 3) is { Status: DiplomacyStatusType.Alliance, RemainingMonths: 24 },
                "Sun Liu alliance");
            Order(sun, "cb_flame");
            sun.StoryEvents.RemoveAll(e => e.EventId == "cb_cable");
            sun.GetCity(11)!.Food = 900;
            Check(repo.SaveGame(save, sun), "save fire orders");
            repo.LoadScenario(StoryContent.FifthPath, CampaignMode.Historical);
            repo.LoadSaveSlotSummary(save, 1);
            Check(StoryContent.Current.Scenario == StoryContent.Fifth, "preview preserves 207");
            var cut = repo.LoadSavedGame(save)!;
            Reply(cut, "cb_cable");
            cut.Year = 208;
            cut.Month = 12;
            StoryRules.Collect(cut);
            Check(repo.SaveGame(save + ".cut", cut), "save pending cable cut");
            cut = repo.LoadSavedGame(save + ".cut")!;
            cut.StoryEvents.RemoveAll(e => e.EventId == "cb_cable");
            Scene(cut, "cb_fire", "cut");
            Check(cut.GetCity(11)!.Food == 900, "short cables");
            var absent = repo.LoadSavedGame(save)!;
            absent.GetOfficer(50)!.CaptiveFactionId = 10;
            absent.GetCity(23)!.Food = 120;
            Scene(absent, "cb_fire", "cao");
            Check(absent.GetCity(23)!.Food == 0 && absent.GetCity(11)!.Food == 900, "no substitute and capped loss");
            sun = repo.LoadSavedGame(save)!;
            Scene(sun, "cb_fire", "");
            Check(sun.GetCity(11)!.Food == 500 && repo.SaveGame(save, sun), "fire loss");
            sun = repo.LoadSavedGame(save)!;
            StoryRules.Collect(sun);
            Check(sun.GetCity(11)!.Food == 500 && StoryRules.Pending(sun, 3) == null, "no repeat after loading");
            sun.GetDiplomacyRelation(1, 3)!.RemainingMonths = 5;
            Reply(sun, "cb_renew");
            Scene(sun, "cb_jing", "share");
            Check(sun.GetDiplomacyRelation(1, 3)!.RemainingMonths == 18, "renewal");
            sun.GetCity(36)!.OwnerFactionId = 3;
            Scene(sun, "cb_shu", "wu");
            Order(sun, "cb_plank");
            Scene(sun, "cb_ford", "");
            sun.GetCity(31)!.OwnerFactionId = 1;
            sun.GetCity(31)!.Food = 750;
            Order(sun, "cb_white");
            sun.StoryEvents.RemoveAll(e => e.EventId == "cb_patrol");
            Check(repo.SaveGame(save, sun), "save river raid");
            Scene(sun, "cb_river", "allies");
            Check(sun.GetCity(31)!.Food == 750, "alliance blocks raid");
            var watch = repo.LoadSavedGame(save)!;
            watch.GetDiplomacyRelation(1, 3)!.RemainingMonths = 0;
            Reply(watch, "cb_patrol");
            Scene(watch, "cb_river", "guan");
            Scene(watch, "cb_end", "safe");
            Check(watch.GetCity(31)!.Food == 750, "patrol protects stores");
            var white = repo.LoadSavedGame(save)!;
            white.GetDiplomacyRelation(1, 3)!.RemainingMonths = 0;
            Scene(white, "cb_river", "wu");
            Check(white.GetCity(31)!.Food == 450 && white.GetCity(31)!.OwnerFactionId == 1, "raid without annexation");
            var liu = Start(1);
            Order(liu, "cb_rescue");
            Scene(liu, "cb_slope", "safe");
            liu.GetCity(36)!.OwnerFactionId = 1;
            Scene(liu, "cb_shu", "liu");
            Order(liu, "cb_supply");
            liu.GetCity(29)!.OwnerFactionId = 1;
            liu.GetCity(29)!.Food = 800;
            Scene(liu, "cb_han", "liu");
            Check(liu.GetCity(29)!.Food == 1100, "Hanzhong depot");
            var west = Start(8);
            Order(west, "cb_horse");
            Scene(west, "cb_pass", "united");
            var losses = Start(10);
            foreach (int id in new[] { 141, 44, 9, 2 }) losses.GetOfficer(id)!.IsDead = true;
            Scene(losses, "cb_south", "change");
            Scene(losses, "cb_seal", "loss");
            Scene(losses, "cb_zhou", "loss");
            Scene(losses, "cb_pang", "loss");
            losses.GetCity(29)!.OwnerFactionId = 10;
            Scene(losses, "cb_han", "cao");
            Scene(losses, "cb_end", "loss");
            var succession = Start(3);
            foreach (var (id, actor) in new[] { ("cb_south", 21), ("cb_shu", 1) })
            {
                succession.GetOfficer(actor)!.IsDead = true;
                var chapter = StoryRules.Chapters.Single(c => c.Id == id);
                Check(RedCliffsChronicle.Resolve(succession, chapter)?.Illustration == 0,
                    "no portrait of a deceased commander " + id);
            }
            GD.Print("CB ALLIANCE, TRUCE, FIRE, HANSUI AND JING PASS");
        }
        else if (number == 5)
        {
            Check(state.Stories.Count == 11 && state.ImperialCourt?.SeatCityId == 11 &&
                FreeOfficerMovement.IsFreeOfficer(state, state.GetOfficer(4)!), "207 roster");
            var liu = Start(1);
            Order(liu, "lz_first");
            Order(liu, "lz_second");
            Check(repo.SaveGame(save, liu), "save the second visit");
            repo.LoadScenario(StoryContent.FourthPath, CampaignMode.Historical);
            repo.LoadSaveSlotSummary(save, 1);
            Check(StoryContent.Current.Scenario == StoryContent.Fourth, "preview preserves Guandu");
            var captive = repo.LoadSavedGame(save)!;
            captive.GetOfficer(4)!.CaptiveFactionId = 10;
            Scene(captive, "lz_visits", "absent");
            Check(captive.GetOfficer(4)!.CaptiveFactionId == 10, "prisoner stays captive");
            var taken = repo.LoadSavedGame(save)!;
            CommandResolver.RecruitFreeOfficerToCity(taken, taken.GetCity(11)!, taken.GetOfficer(4)!, 82);
            Scene(taken, "lz_visits", "elsewhere");
            Scene(taken, "lz_plan", "other");
            Check(taken.GetOfficer(4)!.Loyalty == 82 && taken.GetOfficer(4)!.CityId == 11, "no forced transfer");
            liu = repo.LoadSavedGame(save)!;
            liu.Month = 9;
            StoryRules.Collect(liu);
            Check(repo.SaveGame(save, liu), "save pending third visit");
            liu = repo.LoadSavedGame(save)!;
            Scene(liu, "lz_visits", "");
            Check(liu.GetOfficer(4)!.Loyalty == 75 && liu.GetOfficer(4)!.CityId == 16 &&
                liu.Factions.Sum(f => f.OfficerIds.Count(id => id == 4)) == 1 &&
                liu.Cities.Sum(c => c.OfficerIds.Count(id => id == 4)) == 1, "exactly one recruitment");
            Order(liu, "lz_store");
            var home = liu.GetCity(16)!;
            home.Food = 800;
            Scene(liu, "lz_plan", "");
            Check(home.Food == 1000 && repo.SaveGame(save, liu), "one granary bonus");
            liu = repo.LoadSavedGame(save)!;
            StoryRules.Collect(liu);
            Check(liu.GetCity(16)!.Food == 1000 && StoryRules.Pending(liu, 1) == null, "no duplicate stores");
            var jing = Start(1);
            CommandResolver.RecruitFreeOfficerToCity(jing, jing.GetCity(16)!, jing.GetOfficer(4)!, 86);
            Scene(jing, "lz_mirror", "away");
            Scene(jing, "lz_visits", "already");
            Check(jing.GetOfficer(4)!.Loyalty == 86, "existing officer unchanged");
            jing.GetCity(30)!.OwnerFactionId = 1;
            Scene(jing, "lz_plan", "jing");
            var wu = Start(3);
            Order(wu, "lz_boat");
            wu.StoryEvents.RemoveAll(e => e.EventId == "lz_second");
            wu.Month = 9;
            StoryRules.Collect(wu);
            Check(repo.SaveGame(save, wu), "save pending Wu recruitment");
            wu = repo.LoadSavedGame(save)!;
            Scene(wu, "lz_visits", "wu");
            Check(StoryRules.Available(wu, 3, 4), "Wu recruitment");
            Scene(wu, "lz_plan", "wu");
            var absent = Start(1);
            absent.GetOfficer(4)!.IsDead = true;
            absent.GetOfficer(40)!.IsDead = true;
            absent.GetCity(5)!.OwnerFactionId = 7;
            absent.GetOfficer(216)!.CaptiveFactionId = 3;
            Scene(absent, "lz_wolf", "other");
            Scene(absent, "lz_mirror", "quiet");
            Scene(absent, "lz_sons", "local");
            Scene(absent, "lz_ill", "loss");
            var jingzhou = Start(6);
            Order(jingzhou, "lz_brothers");
            Scene(jingzhou, "lz_sons", "joint");
            var cao = Start(10);
            Order(cao, "lz_doctor");
            Scene(cao, "lz_ill", "care");
            var away = Start(10);
            away.GetOfficer(40)!.CaptiveFactionId = 7;
            Scene(away, "lz_ill", "away");
            GD.Print("LZ VISITS, RIVAL OFFERS AND STORES PASS");
        }
        else if (number == 4)
        {
            Check(state.Stories.Count == 20 && state.ImperialCourt?.SeatCityId == 11 && state.GetOfficer(61)!.IsDead,
                "Guandu calendar and court");
            var cao = Start(10);
            Order(cao, "gd_decoy");
            Scene(cao, "gd_ford", "feint");
            cao.GetCity(11)!.Food = 499;
            Scene(cao, "gd_line", "empty");
            Order(cao, "gd_raid");
            cao.StoryEvents.RemoveAll(e => e.EventId == "gd_watch");
            cao.GetCity(5)!.Food = 800;
            Check(repo.SaveGame(save, cao), "save raid");
            var guarded = repo.LoadSavedGame(save)!;
            foreach (var f in guarded.Factions) f.IsPlayer = f.Id == 11;
            Order(guarded, "gd_watch");
            int grain = guarded.GetCity(5)!.Food;
            Scene(guarded, "gd_fire", "guard");
            Check(guarded.GetCity(5)!.Food == grain, "guarded depot");
            var lost = repo.LoadSavedGame(save)!;
            lost.GetCity(5)!.OwnerFactionId = 1;
            Scene(lost, "gd_fire", "hold");
            Check(lost.GetCity(5)!.Food == 800, "no damage to new owner");
            Scene(lost, "gd_ye", "other");
            Scene(lost, "gd_realm", "");
            var small = repo.LoadSavedGame(save)!;
            small.GetCity(5)!.Food = 90;
            Scene(small, "gd_fire", "");
            Check(small.GetCity(5)!.Food == 0, "loss capped at stock");
            Scene(cao, "gd_fire", "");
            Check(cao.GetCity(5)!.Food == 500 && repo.SaveGame(save, cao), "single loss");
            repo.LoadScenario(StoryContent.ThirdPath, CampaignMode.Historical);
            repo.LoadSaveSlotSummary(save, 1);
            Check(StoryContent.Current.Scenario == StoryContent.Third, "preview preserves 194");
            cao = repo.LoadSavedGame(save)!;
            StoryRules.Collect(cao);
            Check(cao.GetCity(5)!.Food == 500 && StoryRules.Pending(cao, 10) == null, "no repeat after reload");
            cao.GetCity(5)!.OwnerFactionId = cao.GetCity(6)!.OwnerFactionId = 10;
            Scene(cao, "gd_ye", "cao");
            Scene(cao, "gd_realm", "cao");
            Scene(cao, "gd_end", "united");
            var sun = Start(3);
            Order(sun, "gd_seal");
            Check(repo.SaveGame(save, sun), "save seal");
            var captured = repo.LoadSavedGame(save)!;
            captured.GetOfficer(41)!.CaptiveFactionId = 11;
            Scene(captured, "gd_wu", "ce");
            Scene(sun, "gd_wu", "");
            Check(sun.GetFaction(3)!.RulerOfficerId == 41 && StoryRules.Available(sun, 3, 42), "Sun succession");
            var yuan = Start(11);
            Order(yuan, "gd_transfer");
            Scene(yuan, "gd_heirs", "peace");
            Check(yuan.GetFaction(11)!.RulerOfficerId == 213 && StoryRules.Available(yuan, 11, 63), "Yuan succession");
            Order(yuan, "gd_dyke");
            Scene(yuan, "gd_ye", "dry");
            var changed = Start(1);
            changed.GetOfficer(63)!.IsDead = true;
            changed.GetOfficer(42)!.IsDead = true;
            changed.GetCity(11)!.OwnerFactionId = 1;
            Scene(changed, "gd_call", "other");
            Scene(changed, "gd_wu", "other");
            Scene(changed, "gd_line", "broken");
            Scene(changed, "gd_heirs", "other");
            var missing = Start(1);
            missing.GetOfficer(271)!.CaptiveFactionId = 10;
            Check(GuanduChronicle.Resolve(missing, StoryRules.Chapters.Single(c => c.Id == "gd_call"))?.Illustration == 0,
                "no proclamation portrait while Chen Lin is captive");
            missing.GetOfficer(21)!.IsDead = true;
            Check(GuanduChronicle.Resolve(missing, StoryRules.Chapters.Single(c => c.Id == "gd_line"))?.Illustration == 0,
                "no Guandu portrait after Cao Cao dies");
            GD.Print("GD SUPPLY AND SUCCESSION PASS");
        }
        else if (number == 3)
        {
            Check(state.Stories.Count == 21 && state.ImperialCourt?.SeatCityId == 10, "all scenes without escort");
            var court = Start(2);
            Order(court, "rw_road");
            Check(repo.SaveGame(save, court), "save escort");
            repo.LoadScenario(StoryContent.SecondPath, CampaignMode.Historical);
            repo.LoadSaveSlotSummary(save, 1);
            Check(StoryContent.Current.Scenario == StoryContent.Second, "slot preview keeps 189");
            var lost = repo.LoadSavedGame(save)!;
            lost.GetCity(9)!.OwnerFactionId = 1;
            Scene(lost, "rw_east", "stay");
            court = repo.LoadSavedGame(save)!;
            Scene(court, "rw_east", "");
            foreach (var f in court.Factions) f.IsPlayer = f.Id == 10;
            Order(court, "rw_escort");
            Check(repo.SaveGame(save, court), "save invitation");
            lost = repo.LoadSavedGame(save)!;
            lost.GetCity(11)!.OwnerFactionId = 5;
            Scene(lost, "rw_xuclan", "local");
            Scene(court, "rw_xuclan", "");
            Check(ImperialCourtRules.Protector(court)?.Id == 10 && court.GetCity(9)!.OwnerFactionId == 2, "transfer court only");
            Scene(court, "rw_end", "han");
            var lu = Start(5);
            lu.GetCity(17)!.OwnerFactionId = 5;
            Scene(lu, "rw_gate", "lu");
            Scene(lu, "rw_end", "lu");
            var north = Start(7);
            Order(north, "rw_signals");
            Scene(north, "rw_north", "stand");
            north.GetCity(5)!.OwnerFactionId = 7;
            Scene(north, "rw_end", "north");
            var sun = Start(3);
            Order(sun, "rw_sail");
            Scene(sun, "rw_river", "");
            var yuan = Start(12);
            Order(yuan, "rw_claim");
            yuan.StoryEvents.RemoveAll(e => e.EventId == "rw_recognise");
            Scene(yuan, "rw_crown", "");
            yuan.Stories.RemoveAll(s => s.SceneId == "rw_crown");
            foreach (var f in yuan.Factions) f.IsPlayer = f.Id == 6;
            Order(yuan, "rw_recognise");
            Scene(yuan, "rw_crown", "backed");
            var absent = Start(1);
            absent.GetOfficer(61)!.IsDead = true;
            Scene(absent, "rw_yan", "hold");
            absent.GetOfficer(63)!.IsDead = true;
            Scene(absent, "rw_rivals", "open");
            absent.GetOfficer(193)!.IsDead = true;
            Check(RivalChronicle.Resolve(absent, StoryRules.Chapters.Single(c => c.Id == "rw_seal"))?.Illustration == 0,
                "do not portray the deceased governor handing over the seal");
        }
        else
        {
            Check(state.Stories.Count == 19 && state.ImperialCourt?.Emperor?.Id == "liu_xie" &&
                state.ImperialCourt.SeatCityId == 9, "all scenes and stay");
            var guarded = Start(2);
            Scene(guarded, "dz_mourning");
            Order(guarded, "dz_gate");
            Scene(guarded, "dz_palace", "guarded");
            Scene(guarded, "dz_entry", "retained");
            Scene(guarded, "dz_epilogue", "retained");
            var west = Start(2);
            Scene(west, "dz_mourning");
            Scene(west, "dz_entry", "");
            Order(west, "dz_chariot");
            Check(repo.SaveGame(save, west), "save court");
            repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical);
            repo.LoadSaveSlotSummary(save, 1);
            Check(StoryRules.Proclamation == "yellow_sky", "slot preview preserves active scenario");
            var blocked = repo.LoadSavedGame(save)!;
            blocked.GetCity(10)!.OwnerFactionId = 6;
            Scene(blocked, "dz_fire", "stay");
            Scene(west = repo.LoadSavedGame(save)!, "dz_fire", "");
            Check(west.ImperialCourt?.SeatCityId == 10 && west.GetCity(9)!.OwnerFactionId == 2, "capital moved");
            west.GetCity(9)!.OwnerFactionId = 6;
            Scene(west, "dz_epilogue", "dominant");
            west.GetOfficer(62)!.IsDead = true;
            Scene(west, "dz_plot", "rumour");
            var council = Start(2);
            council.GetOfficer(62)!.IsDead = true;
            Scene(council, "dz_coalition", "council");
            Scene(council, "dz_epilogue", "aftermath");
            var stores = Start(pack.Events.Single(e => e.Id == "dz_grain").Faction);
            Order(stores, "dz_grain");
            Scene(stores, "dz_split", "stores");
            var warned = Start(pack.Events.Single(e => e.Id == "dz_watch").Faction);
            Order(warned, "dz_watch");
            Scene(warned, "dz_plot", "warned");
            var capital = Start(2);
            capital.ImperialCourt!.SeatCityId = 10;
            Scene(capital, "dz_changan", "");
        }
        if (number is 3 or 4 or 5 or 6 or 7)
        {
            int count = number switch { 5 => 6, 6 or 7 => 14, _ => 10 };
            var expectedArt = Enumerable.Range(firstCG, count);
            Check(shownArt.SetEquals(expectedArt), "missing CG " + string.Join(",", expectedArt.Except(shownArt)));
            Check(shownArt.IsSubsetOf(StoryArchive.Load().Where(r => r.Scenario == scenario).Select(r => r.Illustration)),
                tag + " illustrations reload in gallery");
            GD.Print($"{tag} {count} BILINGUAL CG AND ALTERNATE BACKDROPS PASS");
        }
        GD.Print($"{tag} CALENDAR COURT AND CROSS-SAVE PASS");
        var regional = pack.Events.Where(e => e.Quest != null).ToArray();
        Check(regional.Select(e => e.Faction).Order().SequenceEqual(Enumerable.Range(1, 13)), "regions");
        foreach (var e in regional) TestRegionalRoutes(repo, save, Start, e.Id);
        GD.Print($"{tag} 52 SAVED ROUTES PASS");
        TestNamedRoutes(repo, save, Start, zh, en, 13);
        GD.Print($"{tag} 80 NAMED OFFICER ROUTES PASS");
        var missions = pack.Missions.Where(m => m.Faction > 0).ToArray();
        Check(missions.Length == 26, "two missions per faction");
        foreach (var route in missions)
        {
            var w = Start(route.Faction);
            var date = pack.Chapters.Single(c => c.Id == route.Chapter);
            w.Year = date.Year;
            w.Month = date.Month;
            StoryRules.Collect(w);
            FactionMissions.Collect(w);
            FactionMissions.Collect(w);
            var q = w.Quests.Single(q => q.Id == route.Task.Id);
            var city = w.GetCity(q.CityId)!;
            switch (route.Task.Metric)
            {
                case "farm": city.Farm = q.Goal; break;
                case "defense": city.Defense = q.Goal; break;
                case "commerce": city.Commercial = q.Goal; break;
                case "food": city.Food = q.Goal; break;
                case "horses": city.Horses = q.Goal; break;
                case "troops": city.InfantryTroops += route.Task.Target; break;
                case "officers":
                    var roster = w.GetFaction(route.Faction)!.OfficerIds;
                    roster.AddRange(w.Officers.Where(o => FreeOfficerMovement.IsFreeOfficer(w, o))
                        .Take(route.Task.Target).Select(o => o.Id));
                    break;
            }
            int before = city.Gold;
            QuestRules.Update(w, true);
            QuestRules.Update(w, true);
            Check(q.Status == QuestStatus.Completed && city.Gold == before + route.Task.Reward, "mission " + q.Id);
        }
        GD.Print($"{tag} 26 MISSIONS PASS");
        if (_branchAudit != null) return;
        await Press("StoryEditorButton");
        await Press("EditorScenarioSwitch");
        Check(Find<Label>("EditorSource").Text.Contains("story2/"), "second editor");
        await Press("EditorScenarioSwitch");
        Check(Find<Label>("EditorSource").Text.Contains("story3/"), "third editor");
        if (number == 3)
            Check(Find<OptionButton>("EditCG").ItemCount == StoryDialogue.Illustrations.Length + 1,
                "all illustrations selectable in Story 03 editor");
        await Press("EditorScenarioSwitch");
        Check(Find<Label>("EditorSource").Text.Contains("story4/"), "fourth editor");
        if (number == 4)
            Check(Find<OptionButton>("EditCG").ItemCount == StoryDialogue.Illustrations.Length + 1,
                "all illustrations selectable in Story 04 editor");
        await Press("EditorScenarioSwitch");
        Check(Find<Label>("EditorSource").Text.Contains("story5/"), "fifth editor");
        if (number == 5)
            Check(Find<OptionButton>("EditCG").ItemCount == StoryDialogue.Illustrations.Length + 1,
                "all illustrations selectable in Story 05 editor");
        await Press("EditorScenarioSwitch");
        Check(Find<Label>("EditorSource").Text.Contains("story6/"), "sixth editor");
        if (number == 6) CheckArtPicker();
        await Press("EditorScenarioSwitch");
        Check(Find<Label>("EditorSource").Text.Contains("story7/"), "seventh editor");
        if (number == 7) CheckArtPicker();

        void CheckArtPicker()
        {
            var picker = Find<OptionButton>("EditCG");
            Check(picker.ItemCount == StoryDialogue.Illustrations.Length + 1, tag + " CG picker");
            int prior = picker.Selected;
            foreach (int cg in Enumerable.Range(firstCG, 14))
            {
                picker.Select(cg);
                picker.EmitSignal(OptionButton.SignalName.ItemSelected, cg);
                Check(Find<TextureRect>("StoryPreview").Texture?.ResourcePath == StoryDialogue.Illustrations[cg - 1],
                    tag + " CG preview " + cg);
            }
            picker.Select(prior);
            picker.EmitSignal(OptionButton.SignalName.ItemSelected, prior);
            GD.Print($"{tag} 14 EDITOR PREVIEWS PASS");
        }
        await Press("EditorScenarioSwitch");
        Check(Find<Label>("EditorSource").Text.Contains("story1/"), "first editor");
        await Press("EditorClose");
        GD.Print($"{tag} EDITOR SWITCH PASS");
        await Press("StartGameButton");
        await Press("HistoricalMode");
        var stories = Find<ItemList>("StoryList");
        int index = number - 1;
        Check(stories.GetItemMetadata(index).AsString() == path, "scenario list");
        stories.Select(index);
        stories.EmitSignal(ItemList.SignalName.ItemSelected, index);
        await Press("StoryConfirmButton");
        var lords = Find<ItemList>("LordList");
        int lordIndex = Enumerable.Range(0, lords.ItemCount).Single(i => lords.GetItemMetadata(i).AsInt32() == lord);
        lords.Select(lordIndex);
        lords.EmitSignal(ItemList.SignalName.ItemSelected, lordIndex);
        await Press("LordConfirmButton");
        if (number != 5) await Press("DeployTo0");
        var live = _main.GetNode<HudController>("HUD").MainHudTurnManager!.World!;
        var locale = _main.GetNode<HudController>("HUD").MainHudLocalization!;
        locale.SetLanguage(locale.IsTraditionalChinese ? GameLanguage.English : GameLanguage.TraditionalChinese);
        Check(live.StoryId == scenario && live.Year == year && live.Factions.Single(f => f.IsPlayer).RulerOfficerId == ruler &&
            StoryContent.Current.Scenario == live.StoryId, "enter campaign");
        GD.Print($"{tag} NEW GAME PASS");
    }
}
#endif
