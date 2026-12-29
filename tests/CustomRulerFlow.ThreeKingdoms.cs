#if DEBUG
using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

public partial class CustomRulerFlow
{
    private static void TestThreeKingdoms(WorldRepository repo, string save, WorldState state,
        Func<int, WorldState> start, Action<WorldState, string, string?> scene, Action<WorldState, string> order)
    {
        void Reply(WorldState w, string id, string? choice = null)
        {
            var e = StoryEventRules.Events.Single(e => e.Key.EventId == id);
            w.StoryEvents.RemoveAll(x => x.EventId == id);
            w.StoryEvents.Add(e.Key with { Status = StoryEventStatus.Accepted, ChoiceId = choice });
        }
        Check(state.Stories.Count == 30 && state.ImperialCourt?.Emperor?.Id == "liu_xie" &&
            state.GetOfficer(21)!.IsDead && state.GetOfficer(2)!.IsDead, "220 roster and Han fallback");
        var wei = start(10);
        foreach (int n in new[] {19, 34, 35, 102, 114, 115, 116, 227, 438})
        {
            var actor = wei.GetOfficer(n)!;
            Check(!actor.IsDead && !FreeOfficerMovement.IsFreeOfficer(wei, actor) &&
                !wei.Factions.Any(f => f.OfficerIds.Contains(n)), "no premature debut " + n);
            wei.Year = Math.Max(actor.DebutYear, actor.BirthYear + 14);
            Check(FreeOfficerMovement.IsFreeOfficer(wei, actor), "available at debut " + n);
            wei.Year = 220;
        }
        var han = start(10);
        order(han, "tk_seal");
        han.GetCity(11)!.OwnerFactionId = 1;
        scene(han, "tk_throne", "han");
        scene(han, "tk_claim", "han");
        order(wei, "tk_seal");
        scene(wei, "tk_throne", "");
        Check(wei.ImperialCourt?.Emperor?.Id == "wei_court" && repo.SaveGame(save, wei), "save Wei");
        repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical);
        var cao = repo.LoadSavedGame(save)!;
        Check(cao.ImperialCourt?.Emperor?.Id == "wei_court" && StoryRules.Proclamation == "tk_throne", "reload Wei");
        scene(cao, "tk_claim", "shu");
        scene(cao, "tk_wu", "king");
        var changed = repo.LoadSavedGame(save)!;
        changed.GetCity(36)!.OwnerFactionId = 10;
        changed.GetCity(22)!.OwnerFactionId = 10;
        scene(changed, "tk_claim", "");
        scene(changed, "tk_wu", "");
        order(cao, "tk_keys");
        scene(cao, "tk_coup", "cao");
        order(cao, "tk_mandate");
        scene(cao, "tk_jin", "wei");
        Reply(wei, "tk_keys", "local");
        scene(wei, "tk_coup", "sima");
        Check(repo.SaveGame(save, wei), "save Sima regency");
        wei = repo.LoadSavedGame(save)!;
        order(wei, "tk_mandate");
        scene(wei, "tk_jin", "");
        Check(wei.ImperialCourt?.Emperor?.Id == "jin_court", "Jin accession");
        order(wei, "tk_ship");
        var wharf = MainCityRules.FindMainCity(wei, 3)!;
        wharf.Food = 300;
        scene(wei, "tk_fleet", "cut");
        Check(wharf.Food == 100, "river chain losses");
        var late = start(3);
        order(late, "tk_dike");
        late.GetFaction(3)!.OfficerIds.Add(116);
        var bank = MainCityRules.FindMainCity(late, 3)!;
        bank.Food = 0;
        scene(late, "tk_dam", "guard");
        Check(bank.Food == 250, "Lu Kang preserves food");
        Reply(late, "tk_ship");
        var peace = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(late, 3, 10);
        peace.Status = DiplomacyStatusType.Alliance;
        peace.RemainingMonths = 10;
        scene(late, "tk_fleet", "peace");
        Check(bank.Food == 250, "no fleet attack under treaty");
        var wu = start(3);
        static StoryDialogue.Background? CampArt(WorldState world) =>
            ThreeKingdomsChronicle.Resolve(world, StoryRules.Chapters.Single(c => c.Id == "tk_camps"))?.Background;
        order(wu, "tk_torch");
        var depot = MainCityRules.FindMainCity(wu, 1)!;
        depot.Food = 450;
        scene(wu, "tk_camps", "fire");
        Check(repo.SaveGame(save, wu), "save Yiling");
        wu = repo.LoadSavedGame(save)!;
        StoryRules.Collect(wu);
        Check(wu.GetCity(depot.Id)!.Food == 50, "fire charged once");
        Check(CampArt(wu) == StoryDialogue.Background.BurningCamp, "Yiling fire after reload");
        var west = start(1);
        order(west, "tk_split");
        Reply(west, "tk_torch");
        scene(west, "tk_camps", "liu");
        Check(CampArt(west) == StoryDialogue.Background.Battlefield, "split camps avoid fire");
        var truce = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(west, 1, 3);
        truce.Status = DiplomacyStatusType.Truce;
        truce.RemainingMonths = 12;
        west.Stories.Clear();
        scene(west, "tk_camps", "peace");
        Check(CampArt(west) == StoryDialogue.Background.Battlefield, "truce avoids fire");
        order(west, "tk_salt");
        Reply(west, "tk_market");
        scene(west, "tk_south", "trade");
        Check(west.GetDiplomacyRelation(1, 4) is { Status: DiplomacyStatusType.Truce, RemainingMonths: 12 }, "trade");
        west.GetCity(26)!.OwnerFactionId = 1;
        west.GetCity(26)!.Food = 0;
        order(west, "tk_gallery");
        scene(west, "tk_north", "west");
        Check(west.GetCity(26)!.Food == 350, "Qishan supply");
        west.GetOfficer(4)!.IsDead = true;
        order(west, "tk_rolls");
        scene(west, "tk_star", "loss");
        scene(west, "tk_retreat", "plan");
        order(west, "tk_tao");
        scene(west, "tk_expeditions", "harvest");
        order(west, "tk_beacon");
        Reply(west, "tk_cliff");
        scene(west, "tk_shu", "hold");
        var raid = start(10);
        order(raid, "tk_cliff");
        raid.GetCity(36)!.Food = 150;
        scene(raid, "tk_shu", "raid");
        Check(raid.GetCity(36)!.Food == 0, "raid floor");
        var heir = start(1);
        heir.GetFaction(1)!.OfficerIds.Add(19);
        heir.GetFaction(1)!.RulerOfficerId = 19;
        heir.GetOfficer(1)!.IsDead = true;
        scene(heir, "tk_trust", "shan");
        var alternate = start(10);
        alternate.ImperialCourt!.Emperor = new("wei_court", "魏", "Wei");
        scene(alternate, "tk_throne", "shift");
        alternate.GetOfficer(1)!.IsDead = true;
        scene(alternate, "tk_trust", "");
        alternate.GetOfficer(4)!.CaptiveFactionId = 10;
        scene(alternate, "tk_star", "");
        alternate.GetCity(36)!.OwnerFactionId = 3;
        scene(alternate, "tk_shu", "");
        var conquest = start(10);
        conquest.GetCity(36)!.OwnerFactionId = 10;
        scene(conquest, "tk_shu", "wei");
        var defect = start(1);
        foreach (var f in defect.Factions) f.OfficerIds.Remove(8);
        foreach (var city in defect.Cities) city.OfficerIds.Remove(8);
        defect.GetFaction(1)!.OfficerIds.Add(8);
        defect.GetCity(36)!.OfficerIds.Add(8);
        defect.GetOfficer(8)!.CityId = 36;
        scene(defect, "tk_jiang", "join");
        foreach (bool custom in new[] { false, true })
        {
            var united = start(1);
            united.GetOfficer(1)!.IsCustomRuler = custom;
            foreach (var city in united.Cities) city.OwnerFactionId = 1;
            scene(united, "tk_end", custom ? "new" : "one");
            Check(repo.SaveGame(save, united), "save unification");
            var saved = repo.LoadSavedGame(save)!;
            saved.Cities.First().OwnerFactionId = 3;
            var result = StoryRules.Find(saved, 1, "tk_end")!;
            result.Seen = false;
            Check(StoryRules.Pending(saved, 1)?.Illustration == (custom ? 74 : 73), "ending CG survives reload and changed territory");
            Check(result.UnifierFactionId == 1 && StoryRules.Pending(saved, 1)?.Faction == 1,
                "ending preserves the actual victor");
        }
        GD.Print("TK DEBUT SUCCESSION HAN WEI JIN YILING TRADE RAID AND UNIFICATION PASS");
        TestUnificationBoundaries(repo, save, start, scene);
        TestContinuity(repo, save, start);
    }

    private static void TestUnificationBoundaries(WorldRepository repo, string save, Func<int, WorldState> start,
        Action<WorldState, string, string?> scene)
    {
        foreach (var faction in start(1).Factions)
        {
            var w = start(faction.Id);
            foreach (var city in w.Cities) city.OwnerFactionId = faction.Id;
            scene(w, "tk_end", "one");
            var recording = w.StoryRecordings.Single(r => r.Scene == "tk_end");
            Check(StoryRules.Find(w, faction.Id, "tk_end")?.UnifierFactionId == faction.Id &&
                recording.Ruler == faction.RulerOfficerId && recording.Illustration == 73,
                "wrong victor " + faction.Id);
        }
        var split = start(1);
        foreach (var city in split.Cities) city.OwnerFactionId = 1;
        split.Cities.Last().OwnerFactionId = 3;
        scene(split, "tk_end", "");
        Check(StoryRules.Find(split, 1, "tk_end")?.UnifierFactionId == null &&
            split.StoryRecordings.Single(r => r.Scene == "tk_end").Illustration == 72, "premature victory");
        var frontier = start(1);
        foreach (var city in frontier.Cities) city.OwnerFactionId = 0;
        Check(frontier.SoleCityOwnerId() == 0, "no winner on neutral map");
        frontier.GetCity(36)!.OwnerFactionId = 1;
        scene(frontier, "tk_end", "one");
        Check(StoryRules.Find(frontier, 1, "tk_end")?.UnifierFactionId == 1 &&
            frontier.StoryRecordings.Single(r => r.Scene == "tk_end").Illustration == 73, "one city among neutral cities");
        var founded = start(1);
        var neutral = founded.Cities.First(c => c.OwnerFactionId == 0 && c.OfficerIds.Count == 0);
        int[] officers = founded.Officers.Where(o => o.DisplacedRulerFactionId == 0 &&
            FreeOfficerMovement.IsFreeOfficer(founded, o)).Take(3).Select(o => o.Id).ToArray();
        var founder = new CustomRulerStart("凌川", false, 25, true, neutral.Id, 70, 70, 70, 70, 70, 70, officers, 17, []);
        Check(founder.Apply(founded) == null, "found an independent faction");
        var player = founded.Factions.Single(f => f.IsPlayer);
        foreach (var city in founded.Cities) city.OwnerFactionId = city.Id == neutral.Id ? player.Id : 0;
        scene(founded, "tk_end", "new");
        Check(repo.SaveGame(save, founded), "save founded dynasty");
        var loaded = repo.LoadSavedGame(save)!;
        var ending = loaded.StoryRecordings.Single(r => r.Scene == "tk_end");
        Check(StoryRules.Find(loaded, player.Id, "tk_end")?.UnifierFactionId == player.Id &&
            ending.Illustration == 74 && ending.Ruler == player.RulerOfficerId && ending.Lines.Last().Name == founder.Name,
            "custom victor lost after reload");
        GD.Print("TK 13 ORIGINAL VICTORS, NEUTRAL CITIES, RIVAL AND FOUNDED DYNASTY PASS");
    }

    private static void TestContinuity(WorldRepository repo, string save, Func<int, WorldState> start)
    {
        var w = start(1);
        int initial = w.Officers.Count;
        LocalOfficerIntake.Annual(w);
        Check(w.Officers.Count == initial, "historical pool first");
        foreach (var o in w.Officers.Where(o => !FreeOfficerMovement.IsEmployed(w, o))) o.IsDead = true;
        var target = w.GetFaction(2)!;
        var town = w.GetCity(40)!;
        int original = target.OfficerIds.Count;
        LocalOfficerIntake.Annual(w);
        var graduate = w.GetOfficer(target.OfficerIds.Last())!;
        Check(target.OfficerIds.Count == original + 1 && graduate.IsLocalGraduate &&
            town.OfficerIds.Contains(graduate.Id) && graduate.CityId == town.Id &&
            w.Year - graduate.BirthYear is >= 18 and <= 24 && graduate.EffectivePortraitId is >= 451 and <= 500,
            "young local official");
        Check(repo.SaveGame(save, w), "save intake");
        w = repo.LoadSavedGame(save)!;
        int count = w.Officers.Count;
        LocalOfficerIntake.Annual(w);
        Check(count == w.Officers.Count && w.GetOfficer(graduate.Id)!.IsLocalGraduate, "no double intake");

        w = start(1);
        var court = w.GetFaction(1)!;
        w.GetOfficer(4)!.CaptiveFactionId = 3;
        w.PendingCommands.Add(new() { Type = CommandType.Move, IsTraveling = true, OfficerIds = new() { 5 } });
        var candidates = OfficerSuccessionAndPrefectRules.GetSuccessionCandidates(w, court, w.GetOfficer(1));
        Check(!candidates.Contains(1) && !candidates.Contains(4) && !candidates.Contains(5), "succession exclusions");
        w.PendingCommands.Clear();
        w.GetOfficer(4)!.CaptiveFactionId = 0;
        var lord = w.GetOfficer(1)!;
        lord.BirthYear = 125;
        w.RandomSeed = Enumerable.Range(1, 10000).First(seed =>
            new Random(HashCode.Combine(seed, 220, 2, 1, 4703)).NextDouble() < 0.08);
        var turn = new TurnManager();
        turn.Initialize(w);
        turn.AdvanceMonth();
        Check(lord.IsDead && w.GetPendingSuccession(1)?.CandidateOfficerIds.Count > 1 && court.RulerOfficerId == 0,
            "natural death opens succession");
        Check(repo.SaveGame(save, w), "save vacant court");
        w = repo.LoadSavedGame(save)!;
        var pending = w.GetPendingSuccession(1)!;
        Check(w.GetFaction(1)!.RulerOfficerId == 0 && pending.PreviousRulerOfficerId == 1, "retain choice");
        turn.Initialize(w);
        var commands = new CommandResolver();
        var text = new LocalizationService();
        text.Load();
        commands.Initialize(turn, new CombatResolver(), text);
        int first = pending.CandidateOfficerIds.First();
        int heir = pending.CandidateOfficerIds.Last();
        w.GetOfficer(first)!.CaptiveFactionId = 3;
        Check(!commands.ResolvePlayerSuccession(1, first).Success && commands.ResolvePlayerSuccession(1, heir).Success &&
            w.GetFaction(1)!.RulerOfficerId == heir && w.GetPendingSuccession(1) == null, "validate heir at confirmation");

        w = start(2);
        var vacant = w.GetFaction(2)!;
        vacant.RulerOfficerId = 0;
        foreach (int id in vacant.OfficerIds) w.GetOfficer(id)!.CaptiveFactionId = 1;
        var replacement = OfficerSuccessionAndPrefectRules.ReplacementCandidates(w, vacant, null);
        Check(replacement.Count == 1 && w.GetOfficer(replacement[0])!.IsLocalGraduate &&
            LocalOfficerIntake.Emergency(w, vacant) == null, "one emergency deputy");
        w.Year += 3;
        w.GetCity(40)!.OwnerFactionId = 1;
        Check(LocalOfficerIntake.Emergency(w, vacant) == null, "no resurrection without land");
        w = start(1);
        var waiting = w.GetFaction(2)!;
        var previous = w.GetOfficer(waiting.RulerOfficerId)!;
        waiting.RulerOfficerId = 0;
        waiting.OfficerIds.Remove(previous.Id);
        waiting.LastEmergencyAppointmentMonth = QuestRules.Date(w);
        var convoy = new PendingCommandData { Type = CommandType.Move, IsTraveling = true,
            OfficerIds = waiting.OfficerIds.ToList() };
        w.PendingCommands.Add(convoy);
        Check(OfficerSuccessionAndPrefectRules.TryDeferSuccession(w, waiting, previous), "temporary vacancy");
        OfficerSuccessionAndPrefectRules.ResumeVacancies(w);
        Check(waiting.RulerOfficerId == 0 && waiting.VacatedByOfficerId == previous.Id, "do not pull convoy");
        w.PendingCommands.Remove(convoy);
        OfficerSuccessionAndPrefectRules.ResumeVacancies(w);
        Check(waiting.RulerOfficerId > 0 && waiting.VacatedByOfficerId == 0, "returned convoy provides heir");
        var baseCity = w.GetCity(36)!;
        foreach (var city in w.Cities.Where(c => c.OwnerFactionId == 0).Take(5))
            city.Capture(1, w.Year, w.Month);
        Check(new BalanceOfPower(w).RegroupBeforeExpansion(baseCity), "consolidate new territory");
        w.Year += 3;
        Check(!new BalanceOfPower(w).RegroupBeforeExpansion(baseCity), "resume expansion after consolidation");
        GD.Print("TK LOCAL INTAKE, NATURAL DEATH, SAVED SUCCESSION AND DEFEAT PASS");
    }
}
#endif
