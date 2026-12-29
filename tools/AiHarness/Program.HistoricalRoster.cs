using System.Text.Json;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestQuests(WorldState world)
    {
        foreach (var faction in world.Factions) faction.IsPlayer = faction.Id == 4;
        QuestRules.Prepare(world);
        QuestProgress Get(string id) => world.Quests.Single(q => q.Id == id);
        var farm = Get("farm");
        var defense = Get("defense");
        var victory = Get("victory");
        var expand = Get("expand");
        var officers = Get("officers");
        var home = world.GetCity(farm.CityId)!;
        var gold = home.Gold;
        world.BattleReports.Add(new() { Id = 1, AttackerFactionId = 4, WinnerFactionId = 4 });
        Assert(!QuestRules.Accept(world, defense) && QuestRules.Accept(world, farm) &&
            QuestRules.Accept(world, victory) && QuestRules.Accept(world, expand) && QuestRules.Accept(world, officers),
            "Optional quests and prerequisite", world.Mode.ToString());
        Assert(QuestRules.ToggleTrack(world, farm) && QuestRules.ToggleTrack(world, victory) &&
            QuestRules.ToggleTrack(world, expand) && !QuestRules.ToggleTrack(world, officers),
            "Only three tracked quests", world.Mode.ToString());
        world.Month = 6;
        QuestRules.Update(world, true);
        Assert(QuestRules.Display(world, farm) == QuestStatus.Urgent && victory.Current == 0 &&
            !QuestRules.Accept(world, farm), "Deadline warning and old reports excluded", world.Mode.ToString());
        world.Month = 7;
        home.Farm = farm.Goal;
        QuestRules.Update(world, true);
        QuestRules.Update(world, true);
        Assert(farm.Status == QuestStatus.Completed && !farm.Tracked && home.Gold == gold + farm.Reward &&
            QuestRules.Accept(world, defense), "Pay once at deadline and unlock defense", world.Mode.ToString());
        QuestRules.Abandon(world, expand);
        world.BattleReports.Add(new() { Id = 2, DefenderFactionId = 4, WinnerFactionId = 4, AttackerFactionId = 2 });
        world.Month = 9;
        QuestRules.Update(world, true);
        Assert(victory.Status == QuestStatus.Completed && officers.Status == QuestStatus.Failed &&
            expand.Status == QuestStatus.Abandoned && home.Gold == gold + farm.Reward + victory.Reward,
            "Win, time out and abandon", world.Mode.ToString());
        home.OwnerFactionId = 2;
        QuestRules.Update(world, true);
        Assert(defense.Status == QuestStatus.Expired && !QuestRules.Accept(world, defense),
            "Lost quest city prevents payout", world.Mode.ToString());
        int ruler = world.GetFaction(4)!.RulerOfficerId;
        Assert(QuestAchievements.Score(world, 4) == 60 && QuestAchievements.Prestige(world, ruler) == 6 &&
            farm.ScoreEarned == 10 && victory.ScoreEarned == 50 &&
            new[] { defense, expand, officers }.All(q => q.ScoreEarned == 0 && q.PrestigeEarned == 0),
            "Quest score only on completion", world.Mode.ToString());
        world.GetFaction(4)!.RulerOfficerId = 67;
        QuestRules.Update(world, true);
        Assert(QuestAchievements.Score(world, 4) == 60 && QuestAchievements.Prestige(world, ruler) == 6 &&
            QuestAchievements.Prestige(world, 67) == 0, "Prestige stays with ruler", world.Mode.ToString());
        Assert(Enumerable.Range(1, 5).Select(n => QuestAchievements.Bonus(new QuestProgress { Difficulty = n }))
            .SequenceEqual(new[] { (10, 1), (25, 2), (50, 5), (100, 10), (200, 20) }),
            "Quest difficulty scale", world.Mode.ToString());
        Assert(new[] { 0, 99, 100, 299, 300, 599, 600, 999, 1000, 1499, 1500, 2499, 2500, 3000 }
            .Select(QuestAchievements.RankIndex).SequenceEqual(new[] { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6 }),
            "Quest rank boundaries", world.Mode.ToString());
    }

    private static void TestStoryLinks(WorldState world, LocalizationService text)
    {
        foreach (var f in world.Factions) f.IsPlayer = f.Id == 4;
        world.Month = 2;
        var speaker = world.GetOfficer(66)!;
        speaker.IsDead = true;
        StoryRules.Collect(world);
        Assert(world.Stories.Count == 0, "Dead speaker blocks chapter", "proclamation");
        speaker.IsDead = false;
        StoryRules.Collect(world);
        StoryRules.Collect(world);
        var chapter = StoryRules.Pending(world, 4)!;
        Assert(world.Stories.Count == 1 && chapter.Id == StoryRules.Proclamation &&
            world.StoryEvents.Count == 0 && StoryRules.Pending(world, 2) == null,
            "Shared story independent of event collection", "one viewing per viewer");
        foreach (var language in Enum.GetValues<GameLanguage>())
        {
            text.SetLanguage(language);
            var scene = StoryDialogue.BuildChapter(world, chapter, text);
            Assert(scene.Lines.Length == 2 && scene.Lines.Last().OfficerId == 66 &&
                scene.Lines.All(l => !l.Text.StartsWith("chapter.")), "Shared chapter localization", language.ToString());
        }
        text.SetLanguage(GameLanguage.TraditionalChinese);
        var city = world.GetCity(5)!;
        city.Food = 900;
        city.Loyalty = 60;
        int before = world.Quests.Count;
        StoryRules.Finish(world, 4, chapter);
        Assert(StoryRules.Pending(world, 4) == null && world.Quests.Count == before && city.Food == 900,
            "Viewing creates no quest or payment", "shared story");
        var extra = new QuestRules.Task("test_walls", "history", 2, 50, Target: 6, Metric: "defense");
        try
        {
            StoryLinks.Install(StoryEventRules.Originals, QuestRules.Originals.Append(extra).ToArray(),
                StoryLinks.OriginalScenes.Where(s => s.Event != "ye_relief").ToArray(),
                StoryLinks.OriginalQuests.Append(new StoryLinks.QuestLink("ye_relief", extra.Id)).ToArray());
            StoryEventRules.Collect(world);
            var entry = StoryEventRules.Pending(world, 4)!;
            Assert(StoryDialogue.Build(world, entry, text) == null && StoryEventRules.Resolve(world, entry, true),
                "Decision works without a scene", "Ye");
            StoryLinks.OnAccepted(world, entry);
            var tasks = world.Quests.Where(q => StoryLinks.Source(q.Id) == entry.EventId).ToList();
            Assert(tasks.Count == 2 && tasks.All(q => q.FactionId == 4 && q.CityId == 5) &&
                tasks.Single(q => q.Id == extra.Id).Goal == Math.Min(100, city.Defense + 6) && city.Food == 700,
                "One event starts multiple tasks once", "two independent metrics");
        }
        finally
        {
            StoryLinks.Install(StoryEventRules.Originals, QuestRules.Originals,
                StoryLinks.OriginalScenes, StoryLinks.OriginalQuests);
        }
    }

    private static void TestStoryEvents(WorldState state)
    {
        state.Month = 2;
        var ruler = state.GetOfficer(66)!;
        var faction = state.GetFaction(4)!;
        var city = state.GetCity(5)!;
        faction.IsPlayer = true;
        state.Mode = CampaignMode.NonHistorical;
        StoryEventRules.Collect(state);
        Assert(state.StoryEvents.Count == 0, "No story in sandbox", "February");
        state.Mode = CampaignMode.Historical;
        ruler.IsDead = true;
        StoryEventRules.Collect(state);
        Assert(state.StoryEvents.Count == 0, "No story for a dead ruler", "Zhang Jiao");
        ruler.IsDead = false;
        state.StoryId = "other";
        StoryEventRules.Collect(state);
        Assert(state.StoryEvents.Count == 0, "No story crossover", "different scenario");
        state.StoryId = "yellow_turban_rebellion";
        state.PendingSuccessionRecords.Add(new WorldState.PendingSuccessionData { FactionId = 4 });
        StoryEventRules.Collect(state);
        StoryEventRules.Collect(state);
        var entry = state.StoryEvents.Single();
        Assert(StoryEventRules.Pending(state, 4) == null && !StoryEventRules.Resolve(state, entry, true),
            "Succession before story", "one pending event");
        state.PendingSuccessionRecords.Clear();
        city.Food = 199;
        city.Loyalty = 98;
        Assert(!StoryEventRules.Resolve(state, entry, true) && city.Food == 199 &&
            entry.Status == StoryEventStatus.Pending, "Cannot overspend", "short one food");
        city.Food = 200;
        Assert(StoryEventRules.Resolve(state, entry, true) && city.Loyalty == 100 && entry.LoyaltyGained == 2 &&
            city.Food == 0 && !StoryEventRules.Resolve(state, entry, true), "Capped relief, single payment", "Ye");
        state.Month = 3;
        var capital = state.GetCity(9)!;
        capital.Defense = 65;
        capital.Gold = 650;
        state.GetFaction(2)!.IsPlayer = false;
        StoryEventRules.Collect(state);
        StoryEventRules.Collect(state);
        Assert(state.StoryEvents.Count == 2 && capital.Defense == 71 && capital.Gold == 500 &&
            state.StoryEvents.Last().GoldSpent == 150, "AI fortifies only once", "Luoyang");
        state.StoryEvents.Clear();
        state.GetFaction(2)!.IsPlayer = true;
        StoryEventRules.Collect(state);
        var guard = state.StoryEvents.Single();
        capital.OwnerFactionId = 0;
        Assert(!StoryEventRules.Resolve(state, guard, true) && guard.Status == StoryEventStatus.Expired &&
            capital.Gold == 500, "Lost city invalidates pending event", "no deduction");
        capital.OwnerFactionId = 2;
        StoryEventRules.Collect(state);
        Assert(state.StoryEvents.Single().Status == StoryEventStatus.Expired,
            "Recapture cannot replay expired event", "Luoyang");
        state.StoryEvents.Clear();
        state.GetFaction(2)!.IsPlayer = false;
        capital.Gold = 449;
        StoryEventRules.Collect(state);
        Assert(state.StoryEvents.Single().ChoiceId == StoryEventRules.Limited && capital.Gold == 374,
            "AI keeps reserve with partial repairs", "Luoyang");
        capital.Gold = 449;
        state.StoryEvents.Clear();
        state.GetFaction(2)!.IsPlayer = true;
        StoryEventRules.Collect(state);
        var turn = new TurnManager();
        turn.Initialize(state);
        turn.AdvanceMonth();
        Assert(state.StoryEvents.Single().Status == StoryEventStatus.Expired &&
            state.ImperialCourt!.LastStatement?.Subsidy is { CityId: 9, Gold: 40 } && capital.Gold == 409,
            "Month change expires unresolved decision", "April");
    }

    private static void TestStoryChains(WorldState world, LocalizationService locale)
    {
        var staged = new HashSet<string>();
        void CheckDialogue(StoryEventRecord entry)
        {
            if (!staged.Add(entry.EventId)) return;
            foreach (var language in new[] { GameLanguage.English, GameLanguage.TraditionalChinese })
            {
                locale.SetLanguage(language);
                var scene = StoryDialogue.Build(world, entry, locale)!;
                Assert(scene.Lines.Length == 3 && scene.Lines[0].OfficerId == 0 &&
                    scene.Lines[2].OfficerId == entry.RulerId &&
                    scene.Lines.All(l => !string.IsNullOrWhiteSpace(l.Text) && !l.Text.Contains("dialogue.") &&
                        !l.Speaker.Contains("dialogue.")), "Localized story dialogue", entry.EventId + " " + language);
            }
        }
        foreach (var (faction, month, cityId, task, success, setback, declined) in new[]
        {
            (4, 2, 5, "ye_fields", "ye_settlement", "ye_shortage", "ye_reserve"),
            (2, 3, 9, "luoyang_walls", "luoyang_watch", "luoyang_repairs", "luoyang_patrol")
        })
        {
            var city = world.GetCity(cityId)!;
            var owner = world.GetFaction(faction)!;
            var original = owner.RulerOfficerId;
            foreach (string route in new[] { "complete", "timeout", "abandon", "decline", "lost", "succession", "ai" })
            {
                world.StoryEvents.Clear();
                world.Quests.Clear();
                foreach (var f in world.Factions) f.IsPlayer = route != "ai" && f.Id == faction;
                world.Month = month;
                city.OwnerFactionId = faction;
                owner.RulerOfficerId = original;
                city.Farm = city.Defense = city.Loyalty = 60;
                city.Gold = city.Food = 1600;
                StoryEventRules.Collect(world);
                var first = world.StoryEvents.Single(e => e.FactionId == faction);
                CheckDialogue(first);
                if (route != "ai") StoryEventRules.Resolve(world, first, route != "decline");
                int openingGold = city.Gold;
                var q = world.Quests.SingleOrDefault(q => q.Id == task);
                if (route == "decline")
                {
                    world.Month++;
                    StoryEventRules.Collect(world);
                    Assert(q == null && StoryEventRules.Pending(world, faction)?.EventId == declined,
                        "Declined route without task", task);
                    CheckDialogue(StoryEventRules.Pending(world, faction)!);
                    continue;
                }
                if (q == null) throw new InvalidOperationException("No task for " + task);
                if (route == "abandon") QuestRules.Abandon(world, q);
                if (route == "lost") city.OwnerFactionId = 0;
                if (route == "succession") owner.RulerOfficerId = 0;
                if (route is "complete" or "ai") city.Farm = city.Defense = q.Goal;
                world.Month++;
                QuestRules.Update(world, true);
                StoryEventRules.Collect(world);
                bool early = world.StoryEvents.Count(e => e.FactionId == faction) != 1;
                city.OwnerFactionId = faction;
                owner.RulerOfficerId = original;
                world.Month = month + 3;
                QuestRules.Update(world, true);
                QuestRules.Update(world, true);
                int paid = city.Gold - openingGold;
                StoryEventRules.Collect(world);
                StoryEventRules.Collect(world);
                var next = world.StoryEvents.Where(e => e.FactionId == faction && e != first).ToList();
                if (next.Count == 1) CheckDialogue(next[0]);
                bool correct = route switch
                {
                    "lost" or "succession" => q.Status == QuestStatus.Expired && next.Count == 0 && paid == 0,
                    "complete" or "ai" => q.Status == QuestStatus.Completed && paid == q.Reward &&
                        next.Single().EventId == success && (route != "ai" || next.Single().Status == StoryEventStatus.Accepted),
                    _ => q.Status == (route == "timeout" ? QuestStatus.Failed : QuestStatus.Abandoned) &&
                        paid == 0 && next.Single().EventId == setback
                };
                Assert(!early && correct, "Exclusive story branch", task + " " + route);
            }
        }
        foreach (var d in StoryEventRules.Originals.Where(d => d.Key.Year > 184)) CheckDialogue(d.Key);
        Assert(staged.Count == StoryEventRules.Originals.Length, "All current events staged", staged.Count.ToString());
        var sample = world.StoryEvents.First(e => e.EventId == "luoyang_guard");
        var advisers = world.GetCity(sample.CityId)!.OfficerIds.Where(id => id != sample.RulerId).ToArray();
        foreach (int id in advisers) world.GetOfficer(id)!.IsDead = true;
        Assert(StoryDialogue.Build(world, sample, locale) is { Adviser: 0 } dispatch &&
            dispatch.Lines[1].Speaker == locale.T("dialogue.dispatch"), "Report fallback without living adviser", "Luoyang");
    }

    private static void TestImperialCourt(WorldState world)
    {
        var court = world.ImperialCourt!;
        Assert(court is { Emperor.Id: "liu_hong", SeatCityId: 9, Authority: 85 } &&
            ImperialCourtRules.Protector(world)?.Id == 2 && world.Factions.Count == 10 && world.Officers.Count == 450,
            "Court separate from faction and officer rosters", world.Mode.ToString());
        var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(world, 1, 2);
        relation.RelationScore = -55;
        ImperialCourtRules.AdjustFavor(world, 1, 45);
        Assert(ImperialCourtRules.Standing(world, 1) == new CourtStanding(45, 0) &&
            ImperialCourtRules.Standing(world, 2) == new CourtStanding() && relation.RelationScore == -55,
            "Court favor separate from He Jin", world.Mode.ToString());
        var seat = world.GetCity(9)!;
        seat.OwnerFactionId = 0;
        Assert(ImperialCourtRules.Protector(world) == null && world.ImperialCourt == court,
            "Court survives neutral seat", world.Mode.ToString());
        foreach (var c in world.Cities.Where(c => c.OwnerFactionId == 2)) c.OwnerFactionId = 0;
        world.Factions.Remove(world.GetFaction(2)!);
        seat.OwnerFactionId = 6;
        Assert(ImperialCourtRules.Protector(world)?.Id == 6 && court.Emperor?.Id == "liu_hong" &&
            ImperialCourtRules.Standing(world, 1)?.Favor == 45, "Court survives replacement of protector", world.Mode.ToString());
        ImperialCourtRules.AdjustFavor(world, 1, 120);
        bool upper = ImperialCourtRules.Standing(world, 1)?.Favor == 100;
        ImperialCourtRules.AdjustFavor(world, 1, -220);
        Assert(upper && ImperialCourtRules.Standing(world, 1)?.Favor == -100, "Court favor limits", world.Mode.ToString());
        world.ImperialCourt = null;
        ImperialCourtRules.AdjustFavor(world, 1, 10);
        Assert(ImperialCourtRules.Standing(world, 1) == null && ImperialCourtRules.Protector(world) == null,
            "Optional court in other scenarios", world.Mode.ToString());
    }

    private static void TestCourtProtection(WorldState world)
    {
        var court = world.ImperialCourt!;
        var seat = world.GetCity(court.SeatCityId)!;
        foreach (var f in world.Factions) f.IsPlayer = f.Id == 2;
        string mode = world.Mode.ToString();
        seat.Gold = seat.Food = 5000;
        var initial = new CourtStanding(49, 11);
        court.Standings[2] = initial;
        Assert(!CourtProtection.SetPolicy(world, 1, CourtPolicy.Suspended) &&
            !CourtProtection.SetPolicy(world, 2, (CourtPolicy)99) &&
            CourtProtection.Preview(world) is { Paid: CourtPolicy.Normal, Gold: 40, Food: 30, Favor: 0 },
            "Protector ownership and default policy", mode);
        void Pay()
        {
            if (++world.Month > 12) { world.Month = 1; world.Year++; }
            CourtFinance.Settle(world);
            CourtFinance.Settle(world);
        }
        Pay();
        Assert(seat.Gold == 4960 && seat.Food == 4970 && court.Treasury == 1180 && court.Granary == 790 &&
            court.Standings[2] == initial && court.LastStatement is { GoldIncome: 0, FoodIncome: 0,
                Subsidy: { FactionId: 2, Gold: 40, Food: 30, Favor: 0 } }, "Protector normal payment once, no progression", mode);
        CourtProtection.SetPolicy(world, 2, CourtPolicy.Generous);
        Pay();
        Pay();
        Assert(court.Standings[2] is { Favor: 50, Merit: 11, LastOffering: null } &&
            court.LastStatement?.Subsidy is { Gold: 80, Food: 60, Favor: 0 } && court.Treasury == 1220 &&
            court.Granary == 830, "Protector generous cap and no merit", mode);
        ImperialCourtRules.AdjustFavor(world, 2, 20);
        Pay();
        Assert(court.Standings[2].Favor == 70, "Protector generous preserves favor above cap", mode);
        seat.Gold = 240;
        seat.Food = 330;
        Pay();
        Assert(court.LastStatement?.Subsidy is { Requested: CourtPolicy.Generous, Paid: CourtPolicy.Normal } &&
            seat.Gold == 200 && seat.Food == 300, "Protector exact minimum reserves", mode);
        seat.Gold = 220;
        seat.Food = 315;
        Pay();
        Assert(court.LastStatement?.Subsidy is { Paid: CourtPolicy.Frugal, Favor: -1 } &&
            court.Standings[2].Favor == 69 && seat.Gold == 200 && seat.Food == 300,
            "Protector fallback to frugal", mode);
        seat.InfantryTroops = 20000;
        seat.Gold = 1000;
        seat.Food = CourtProtection.FoodReserve(seat) + 14;
        int food = seat.Food;
        Pay();
        Assert(food > 1000 && seat.Food == food && seat.Gold == 1000 && court.Standings[2].Favor == 66 &&
            court.LastStatement?.Subsidy is { Paid: CourtPolicy.Suspended, Favor: -3 },
            "Protector two-month military reserve blocks both payments", mode);
        seat.Food += 1000;
        Pay();
        Assert(court.LastStatement?.Subsidy is { Paid: CourtPolicy.Generous, Favor: 0 } &&
            court.Standings[2].Merit == 11, "Protector requested policy resumes", mode);
        court.Standings[2] = new(5, 12);
        var first = court.Standings[2];
        Assert(CourtOfficeRules.Qualified(world, 2, first, false) &&
            !CourtOfficeRules.Qualified(world, 2, first with { Merit = 11 }, false) &&
            !CourtOfficeRules.Qualified(world, 1, first, false) &&
            CourtOfficeRules.TreatyBonus(world, 2, DiplomacyActionType.Truce) == 5 &&
            CourtOfficeRules.TreatyBonus(world, 2, DiplomacyActionType.Demand) == 0,
            "Protector reduced favor only and peaceful treaty bonus", mode);
        seat.OwnerFactionId = 1;
        Assert(CourtOfficeRules.TreatyBonus(world, 1, DiplomacyActionType.Alliance) == 5 &&
            CourtOfficeRules.TreatyBonus(world, 2, DiplomacyActionType.Alliance) == 0 &&
            !CourtProtection.SetPolicy(world, 2, CourtPolicy.Suspended) &&
            !CourtProtection.SetPolicy(world, 1, CourtPolicy.Generous), "Protector transfer immediate, AI policy locked", mode);
        Pay();
        Assert(court.LastStatement?.Subsidy is { FactionId: 1, Paid: CourtPolicy.Normal } &&
            court.Standings[2] == first, "Protector new AI pays next month", mode);
        seat.OwnerFactionId = 0;
        int balance = seat.Gold;
        Pay();
        Assert(seat.Gold == balance && court.LastStatement?.Subsidy == null &&
            !CourtProtection.IsProtector(world, 1), "Protector neutral seat has no obligation", mode);
        seat.OwnerFactionId = 2;
        CourtProtection.SetPolicy(world, 2, CourtPolicy.Suspended);
        Pay();
        Assert(court.Standings[2].Favor == 2 && seat.Gold == balance, "Protector voluntary suspension", mode);
    }

    private static void TestCourtDefense(WorldState world)
    {
        Assert(Enumerable.Range(0, CourtSecurity.Capacity + 1).All(n =>
        {
            var units = CourtSecurity.Muster(n);
            return units.Sum(c => c.Count) == n && units.All(c => c.Count >= 0);
        }), "Guard allocation conserves every strength", world.Mode.ToString());
        Assert(CourtSecurity.Muster(3000).Select(c => c.Count).SequenceEqual(new[] {500, 800, 600, 500, 400, 200}),
            "Full guard roster", world.Mode.ToString());
        var court = world.ImperialCourt!;
        var seat = world.GetCity(court.SeatCityId)!;
        string mode = world.Mode.ToString();
        var battle = new ActiveBattleCampaignData { TargetCityId = seat.Id, DefenderFactionId = seat.OwnerFactionId,
            Stage = CampaignStage.FieldBattle };
        world.ActiveBattleCampaigns.Add(battle);
        Assert(CourtSecurity.CanDefend(world, battle) && !CourtSecurity.Deploy(world, battle),
            "Guards stay inside during interception", mode);
        battle.Stage = CampaignStage.CityBattle;
        battle.IsCaravanEscortBattle = true;
        Assert(!CourtSecurity.Deploy(world, battle), "Guards never escort", mode);
        battle.IsCaravanEscortBattle = false;
        battle.TargetCityId = world.Cities.First(c => c.Id != seat.Id).Id;
        Assert(!CourtSecurity.Deploy(world, battle), "Guards never reinforce other cities", mode);
        battle.TargetCityId = seat.Id;
        int cityTroops = seat.Troops;
        Assert(CourtSecurity.Deploy(world, battle) && !CourtSecurity.Deploy(world, battle) &&
            battle.Teams.Count == 0 && cityTroops == seat.Troops, "Guard deployment independent of city roster", mode);
        CourtSecurity.RecordDefense(world, battle, 1700);
        CourtSecurity.RecordDefense(world, battle, 1700);
        CourtFinance.Settle(world);
        Assert(court is { ImperialGuards: 1700, PalaceDefense: 87 } && seat.Troops == cityTroops &&
            court.LastStatement?.Palace is { GuardChange: 0, DefenseChange: 0 }, "Live siege no double attrition", mode);
        world.ActiveBattleCampaigns.Remove(battle);
        var combat = new CombatResult { AttackerLosses = 100 };
        Assert(CourtSecurity.ResolveBreach(world, seat.Id, 500, combat) == 0, "Unbroken walls protect guards", mode);
        combat.AttackerWon = true;
        Assert(CourtSecurity.ResolveBreach(world, seat.Id + 1, 500, combat) == 0 &&
            CourtSecurity.ResolveBreach(world, seat.Id, 500, combat) == 1700 && !combat.AttackerWon &&
            combat.AttackerLosses == 500 && court.ImperialGuards == 1387, "Only survivors face palace defense", mode);
        combat = new CombatResult { AttackerWon = true };
        Assert(CourtSecurity.ResolveBreach(world, seat.Id, 5000, combat) == 1387 && combat.AttackerWon &&
            combat.AttackerLosses > 1387 && court.ImperialGuards == 0 && seat.Troops == cityTroops,
            "Automatic palace breach separate losses", mode);
    }

    private static void TestCourtSecurity(WorldState world)
    {
        var court = world.ImperialCourt!;
        var seat = world.GetCity(court.SeatCityId)!;
        string mode = world.Mode.ToString();
        var battle = new ActiveBattleCampaignData { TargetCityId = seat.Id, Stage = CampaignStage.SiegePreparation,
            IsCaravanEscortBattle = true };
        world.ActiveBattleCampaigns.Add(battle);
        Assert(CourtSecurity.Assess(world, true) is { Guards: 3000, Defense: 100, Security: 100 },
            "Palace ignores escort", mode);
        battle.IsCaravanEscortBattle = false;
        seat.Raided = true;
        var forecast = CourtSecurity.Assess(world, true);
        Assert(forecast is { Guards: 2400, Defense: 88, Security: 51 } && court.ImperialGuards == 3000,
            "Palace siege takes priority over raid, preview read-only", mode);
        CourtFinance.Settle(world);
        CourtFinance.Settle(world);
        Assert(court.LastStatement?.Palace == forecast && court.ImperialGuards == 2400 && court.PalaceDefense == 88,
            "Palace settles forecast once", mode);
        world.Month++;
        court.ImperialGuards = 100;
        battle.Stage = CampaignStage.CityBattle;
        CourtFinance.Settle(world);
        Assert(court is { ImperialGuards: 0, PalaceDefense: 51, Authority: 83 } &&
            court.LastStatement?.Palace is { Security: 0, AuthorityLost: 2 }, "Palace breach with depleted guard", mode);
        world.ActiveBattleCampaigns.Remove(battle);
        Assert(CourtSecurity.Assess(world, true) is { DefenseChange: -14 }, "Palace raid hits exposed defenses", mode);
        seat.Raided = false;
        world.Month++;
        CourtFinance.Settle(world);
        Assert(court is { ImperialGuards: 200, PalaceDefense: 59 }, "Palace recovers in peace", mode);
        seat.OwnerFactionId = 0;
        court.Treasury = court.Granary = 0;
        court.Authority = 3;
        world.Month++;
        CourtFinance.Settle(world);
        Assert(court is { ImperialGuards: 0, PalaceDefense: 54, Authority: 0 } &&
            court.LastStatement is { AuthorityLost: 3, Palace.AuthorityLost: 1 }, "Palace shortages and capped loss", mode);
        world.Month++;
        court.Emperor = null;
        CourtFinance.Settle(world);
        Assert(CourtSecurity.Assess(world) == null && court.PalaceDefense == 54, "Vacant court skips defense", mode);
        Assert(JsonSerializer.Deserialize<ImperialCourtData>("{}") is { ImperialGuards: 3000, PalaceDefense: 100 },
            "Palace legacy defaults", mode);
    }

    private static void TestCourtFinance(WorldState world)
    {
        var court = world.ImperialCourt!;
        var seat = world.GetCity(court.SeatCityId)!;
        var turn = new TurnManager();
        turn.Initialize(world);
        foreach (var f in world.Factions) f.IsPlayer = f.Id == 2;
        string mode = world.Mode.ToString();
        Assert(court is { Treasury: 1200, Granary: 800, MonthlyGoldCost: 60, MonthlyFoodCost: 40,
            LastStatement: null }, "Finance starts independently", mode);
        seat.Food = 0;
        seat.Gold = CourtProtection.GoldReserve;
        int gold = seat.Gold;
        DynamicEdicts.Collect(world, 2);
        Assert(!court.Edicts.Any(), "Finance empty city does not trigger imperial shortage", mode);
        world.Month = 12;
        turn.AdvanceMonth();
        CourtFinance.Settle(world);
        Assert(court is { Treasury: 1140, Granary: 760, Authority: 85 } && seat.Gold == gold && seat.Food == 0,
            "Finance January costs once and no seat deduction", mode);
        seat.OwnerFactionId = 0;
        turn.AdvanceMonth();
        var report = MonthlyReportSnapshot.Capture(world, 2, new MonthlyEconomyResult());
        Assert(court.Treasury == 1080 && court.Granary == 720 && report.CourtAccounts is { FoodPaid: 40, GoldPaid: 60 },
            "Finance unprotected court pays own upkeep", mode);
        court.Treasury = 12;
        court.Granary = 5;
        seat.OwnerFactionId = 2;
        seat.Food = 9000;
        turn.AdvanceMonth();
        Assert(court is { Treasury: 0, Granary: 0, Authority: 83, LastStatement: { GoldShort: 48, FoodShort: 35 } } &&
            seat.Food == 9000 && seat.Gold == gold && report.CourtAccounts?.Granary == 720,
            "Finance partial payment, authority loss and immutable history", mode);
        DynamicEdicts.Collect(world, 2);
        var stock = court.Edicts.Single(e => DynamicEdicts.Key(e.Id) == DynamicEdicts.Stock);
        Assert(EdictRules.Reply(world, stock, true) && world.Quests.Single(q => q.Id == stock.Id).Current == 0,
            "Finance full city does not satisfy court grain quest", mode);
        CourtFinance.Deposit(court, new(world.Year, world.Month, 10, 1, 0, 400, 0, 0));
        court.Authority = 0;
        turn.AdvanceMonth();
        Assert(stock.Status == EdictStatus.Completed && court is { Granary: 360, Treasury: 0, Authority: 0 } &&
            court.LastStatement is { FoodIncome: 400, FoodPaid: 40, FoodShort: 0 } && seat.Food == 9000,
            "Finance checks 400 grain before upkeep, no negative authority", mode);
        var repository = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        string file = Path.Combine(Path.GetTempPath(), $"court-finance-{Guid.NewGuid():N}.json");
        try
        {
            repository.SaveGame(file, world);
            var loaded = repository.LoadSavedGame(file)!;
            CourtFinance.Settle(loaded);
            Assert(loaded.ImperialCourt is { Granary: 360, Treasury: 0, ImperialGuards: 2550, PalaceDefense: 95 } &&
                loaded.ImperialCourt.LastStatement == court.LastStatement, "Finance save reload does not bill twice", mode);
        }
        finally { if (File.Exists(file)) File.Delete(file); }
        court.Standings[1] = new(10, 12);
        court.Standings[2] = new(10, 12);
        world.Month = 6;
        court.Granary = 101;
        court.Treasury = 60;
        turn.AdvanceMonth();
        Assert(court.Standings[1].LastAward?.GrainPaid == 30 && court.Standings[2].LastAward?.GrainPaid == 30 &&
            court.Granary == 1 && court.LastStatement is { Awards: 60, FoodPaid: 40, GoldPaid: 60, GoldShort: 0 },
            "Finance prorates concurrent awards after upkeep", mode);
        court.Standings[1] = new CourtStanding(100, 500) { Rank = 1 };
        world.Month = 9;
        turn.AdvanceMonth();
        Assert(court.Standings[1] is { Rank: 2, Title: 0, LastAward.GrainPaid: 0 } && court.Granary == 0,
            "Finance empty stores allow promotion without minting grain", mode);
    }

    private static void TestCourtOffices(Func<WorldState> create)
    {
        var w = create();
        var turn = new TurnManager();
        turn.Initialize(w);
        var standings = w.ImperialCourt!.Standings;
        w.ImperialCourt.Granary = 6000;
        var faction = w.GetFaction(2)!;
        var ruler = w.GetOfficer(faction.RulerOfficerId)!;
        var city = w.GetCity(ruler.CityId)!;
        int home = ruler.CityId;
        ruler.CityId = 0;
        Assert(CourtOfficeRules.RewardCity(w, faction)?.Id == 9, "Court fallback to lowest owned city", "");
        ruler.CityId = home;
        int food = city.Food;
        foreach (var item in w.Factions) item.IsPlayer = item.Id == 1;
        standings[1] = new(10, 50);
        standings[2] = new(100, 500);
        w.Month = 12;
        int year = w.Year;
        Assert(CourtOfficeRules.NextReview(w, false) == (year + 1, 1) &&
            CourtOfficeRules.NextReview(w, true) == (year + 1, 1), "Court next January", "");
        turn.AdvanceMonth();
        CourtOfficeRules.Settle(w);
        Assert(standings[1] is { Rank: 1, Title: 1 } &&
            standings[2] is { Rank: 1, Title: 1, Favor: 100, Merit: 500 } &&
            city.Food == food + 100 && QuestAchievements.Prestige(w, ruler.Id) == 5,
            "Court simultaneous player and AI grants once", $"home={home} grant={standings[2].LastAward?.CityId} food={city.Food - food}");
        var report = MonthlyReportSnapshot.Capture(w, 1, new MonthlyEconomyResult());
        Assert(report.Award is { Rank: 1, Title: 1 } && CourtOfficeRules.NextReview(w, false) == (w.Year, 4) &&
            CourtOfficeRules.NextReview(w, true) == (w.Year, 7), "Court award in report and next dates", "");
        void Review(int month)
        {
            if (month < w.Month) w.Year++;
            w.Month = month;
            CourtOfficeRules.Settle(w);
        }
        Review(2);
        Review(3);
        Assert(standings[2] is { Rank: 1, Title: 1 } && CourtOfficeRules.ThisMonth(w, 2) == null,
            "Court no off-cycle promotion", "");
        Review(4);
        Assert(standings[2] is { Rank: 2, Title: 1, LastAward.Title: 0 } && city.Food == food + 300,
            "Court April office only", "");
        ruler.CaptiveFactionId = 1;
        Review(7);
        Assert(standings[2] is { Rank: 2, Title: 1 }, "Court skips captive ruler", "");
        ruler.CaptiveFactionId = 0;
        Review(10);
        Assert(standings[2] is { Rank: 3, Title: 1 }, "Court October office only", "");
        standings[2] = standings[2] with { Favor = 0 };
        Review(1);
        Assert(standings[2] is { Rank: 3, Title: 2, LastAward.Rank: 0 } && city.Food == food + 700,
            "Court independent title without demotion", "");
        standings[2] = standings[2] with { Favor = 100 };
        var cities = w.Cities.OrderByDescending(c => c.Id == city.Id).Take(8).ToArray();
        foreach (var c in w.Cities) c.OwnerFactionId = c == city ? 2 : 0;
        for (int rank = 4; rank <= 10; rank++)
        {
            int need = rank switch { 7 or 8 => 3, 9 => 5, 10 => 8, _ => 1 };
            if (need > 1)
            {
                cities[need - 1].OwnerFactionId = 0;
                Review(1);
                Assert(standings[2].Rank == rank - 1, "Court city requirement", rank.ToString());
            }
            foreach (var c in cities.Take(need)) c.OwnerFactionId = 2;
            Review(w.Month == 1 ? 7 : 1);
            Assert(standings[2].Rank == rank && CourtOfficeRules.TaxBonus(w, 2) == rank,
                "Court sequential promotion", rank.ToString());
        }
        int finalFood = city.Food;
        Review(7);
        Review(1);
        Assert(standings[2] is { Rank: 10, Title: 5 } && city.Food == finalFood &&
            QuestAchievements.Prestige(w, ruler.Id) == 75 &&
            CourtOfficeRules.TreatyBonus(w, 2, DiplomacyActionType.Alliance) ==
                (w.GetCity(9)!.OwnerFactionId == 2 ? 10 : 5) &&
            CourtOfficeRules.TreatyBonus(w, 2, DiplomacyActionType.Surrender) == 0,
            "Court caps, personal prestige and treaty bonus", "");
        faction.RulerOfficerId = faction.OfficerIds.First(i => i != ruler.Id);
        Assert(QuestAchievements.Prestige(w, faction.RulerOfficerId) == 0 &&
            CourtOfficeRules.TaxBonus(w, 2) == 10, "Court succession retains only faction benefits", "");
        var old = new ImperialCourtData();
        old.Standings[1] = new CourtStanding { Rank = 4 };
        var repository = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        string file = Path.Combine(Path.GetTempPath(), $"court-ranks-{Guid.NewGuid():N}.json");
        try
        {
            var previous = create();
            previous.ImperialCourt!.Standings = old.Standings;
            repository.SaveGame(file, previous);
            var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
            json["World"]!["ImperialCourt"]!.AsObject().Remove("OfficeScale");
            File.WriteAllText(file, json.ToJsonString());
            old = repository.LoadSavedGame(file)!.ImperialCourt!;
            previous.ImperialCourt.Standings[1] = new CourtStanding { Rank = 4, Title = 3 };
            repository.SaveGame(file, previous);
            Assert(repository.LoadSavedGame(file)!.ImperialCourt!.Standings[1] is { Rank: 4, Title: 3 },
                "Court new fourth rank survives reload", "");
        }
        finally { if (File.Exists(file)) File.Delete(file); }
        Assert(old.Standings[1].Rank == 7, "Court prior chariot office", "");
        int Taxes(bool ranked)
        {
            var state = create();
            var manager = new TurnManager();
            manager.Initialize(state);
            state.Month = 4;
            if (ranked) state.ImperialCourt!.Standings[2] = new CourtStanding { Rank = 4 };
            return manager.ApplyMonthlyEconomy().AnnualGoldCollected;
        }
        Assert(Taxes(true) > Taxes(false), "Court office increases April revenue", "");
    }

    private static void TestExpeditionOrders(Func<WorldState> create, LocalizationService locale)
    {
        foreach (var route in ExpeditionOrders.Routes)
        {
            var w = create();
            int id = route.Faction;
            if (route.Stance is { } stance)
            {
                var start = new CustomRulerStart("青川", false, 30, true, 8, 70, 70, 70, 70, 70, 70,
                    CustomRulerStart.DrawStartingOfficers(w), 500, Array.Empty<CustomRelative>());
                if (start.Apply(w) != null) throw new InvalidOperationException("custom expedition");
                id = w.Factions.Single(f => f.IsPlayer).Id;
                w.Month = 2;
                StoryRules.Collect(w);
                StoryRules.Finish(w, id, StoryRules.Pending(w, id)!);
                if (!RulerStanceRules.Choose(w, id, stance)) throw new InvalidOperationException("expedition stance");
            }
            else foreach (var f in w.Factions) f.IsPlayer = f.Id == id;
            w.Month = 3;
            var seat = w.GetCity(9)!;
            seat.Gold = 600;
            seat.Defense = 50;
            EdictRules.Issue(w, id);
            StoryRules.Collect(w);
            StoryEventRules.Collect(w);
            if (id == 2)
            {
                Assert(EdictRules.PendingCount(w, id) == 1 && StoryEventRules.Resolve(w,
                    StoryEventRules.Pending(w, id)!, route.Guard == StoryEventStatus.Accepted),
                    "Expedition awaits Luoyang choice", route.Id);
            }
            StoryEventRules.Collect(w);
            StoryRules.Finish(w, id, StoryRules.Pending(w, id)!);
            ExpeditionOrders.Collect(w);
            Assert(Enum.GetValues<GameLanguage>().All(lang =>
                !locale.TForLanguage(lang, "quest.desc." + route.Id).StartsWith("quest.")) &&
                StoryRules.Find(w, id, StoryRules.Expedition)?.Seen == true,
                "Expedition chapter and localized objective", route.Id);
            if (route.Resistance)
            {
                Assert(!w.ImperialCourt!.Edicts.Any() && w.Quests.Count(q => q.Id == route.Id) == 1,
                    "Expedition resistance without imperial edict", route.Id);
                continue;
            }
            var order = EdictRules.Find(w, id, route.Id);
            Assert(order != null && EdictRules.PendingCount(w, id) == 2 &&
                !w.Quests.Any(q => q.Id == route.Id) && EdictRules.Reply(w, order, true) &&
                !EdictRules.Reply(w, order, false) && EdictRules.PendingCount(w, id) == 1 &&
                EdictRules.Find(w, id)?.Status == EdictStatus.Pending, "Expedition independent edicts", route.Id);
            var task = w.Quests.Single(q => q.Id == route.Id);
            var city = w.GetCity(task.CityId)!;
            int merit = ImperialCourtRules.Standing(w, id)!.Merit;
            switch (route.Metric)
            {
                case "horses": city.Horses += route.Target; break;
                case "troops": city.InfantryTroops += route.Target; break;
                case "officers": w.GetFaction(id)!.OfficerIds.Add(9999); break;
                default: w.BattleReports.Add(new() { Id = 1, AttackerFactionId = id, DefenderFactionId = 4, WinnerFactionId = id }); break;
            }
            QuestRules.Update(w, true);
            QuestRules.Update(w, true);
            Assert(task.Status == QuestStatus.Completed && order!.Status == EdictStatus.Completed &&
                task.ScoreEarned == 100 && ImperialCourtRules.Standing(w, id)!.Merit == merit + 20 &&
                (id != 2 || task.CityId == 9), "Expedition payout once", route.Id);
        }
        var blocked = create();
        foreach (var f in blocked.Factions) f.IsPlayer = f.Id == 1;
        blocked.Month = 3;
        blocked.GetOfficer(127)!.CaptiveFactionId = 4;
        StoryRules.Collect(blocked);
        StoryEventRules.Collect(blocked);
        Assert(EdictRules.PendingCount(blocked, 1) == 0, "Expedition requires chapter", "");
    }

    private static void TestDynamicEdicts(Func<WorldState> create, LocalizationService locale)
    {
        WorldState Start(int id)
        {
            var w = create();
            foreach (var f in w.Factions) f.IsPlayer = f.Id == id;
            w.Month = 5;
            w.GetCity(9)!.Food = 900;
            return w;
        }
        var world = Start(2);
        var seat = world.GetCity(9)!;
        var court = world.ImperialCourt!;
        var siege = new ActiveBattleCampaignData { AttackerFactionId = 1, DefenderFactionId = 2,
            Stage = CampaignStage.SiegePreparation, TargetCityId = 9, IsCaravanEscortBattle = true };
        world.ActiveBattleCampaigns.Add(siege);
        DynamicEdicts.Collect(world, 2);
        Assert(court.Edicts.Count == 0, "Dynamic escort excluded", "");
        siege.IsCaravanEscortBattle = false;
        DynamicEdicts.Collect(world, 2);
        DynamicEdicts.Collect(world, 2);
        var defense = court.Edicts.Single();
        Assert(DynamicEdicts.Key(defense.Id) == DynamicEdicts.Defend && EdictRules.Reply(world, defense, true),
            "Dynamic siege issued once", "");
        QuestRules.Update(world, true);
        Assert(defense.Status == EdictStatus.Accepted, "Dynamic ongoing siege not completed", "");
        siege.Stage = CampaignStage.Resolved;
        world.Month++;
        QuestRules.Update(world, true);
        DynamicEdicts.Collect(world, 2);
        Assert(defense.Status == EdictStatus.Completed && QuestAchievements.Score(world, 2) == 100,
            "Dynamic siege lifted", "");
        siege.Stage = CampaignStage.CityBattle;
        world.Month++;
        DynamicEdicts.Collect(world, 2);
        Assert(court.Edicts.Count == 1, "Dynamic cooldown", "");
        world.Month = 11;
        DynamicEdicts.Collect(world, 2);
        var second = court.Edicts.Last();
        Assert(court.Edicts.Count == 2 && defense.Id != second.Id && EdictRules.Reply(world, second, true),
            "Dynamic new crisis separate ledger", "");
        seat.OwnerFactionId = 1;
        QuestRules.Update(world, true);
        Assert(second.Status == EdictStatus.Failed && QuestAchievements.Score(world, 2) == 100,
            "Dynamic lost seat retains earlier score", "");
        var neutral = Start(2);
        neutral.GetCity(9)!.OwnerFactionId = 0;
        var neighbor = neutral.GetCity(10)!;
        neighbor.ConnectedCityIds.Remove(9);
        DynamicEdicts.Collect(neutral, 2);
        Assert(EdictRules.PendingCount(neutral, 2) == 0, "Dynamic neutral seat requires connection", "");
        neighbor.ConnectedCityIds.Add(9);
        DynamicEdicts.Collect(neutral, 2);
        var secure = neutral.ImperialCourt!.Edicts.Single();
        EdictRules.Reply(neutral, secure, true);
        QuestRules.Update(neutral, true);
        Assert(secure.Status == EdictStatus.Accepted, "Dynamic neutral seat can stay active", "");
        neutral.GetCity(9)!.OwnerFactionId = 2;
        QuestRules.Update(neutral, true);
        Assert(secure.Status == EdictStatus.Completed, "Dynamic throne protected", "");
        var supply = Start(1);
        var city = supply.GetCity(1)!;
        var destination = supply.GetCity(9)!;
        destination.Food = 5000;
        supply.ImperialCourt!.Granary = 0;
        supply.ActiveBattleCampaigns.Add(siege);
        DynamicEdicts.Collect(supply, 1);
        Assert(EdictRules.PendingCount(supply, 1) == 0, "Dynamic aggressor excluded", "");
        supply.ActiveBattleCampaigns.Clear();
        EdictRules.Issue(supply, 1);
        DynamicEdicts.Collect(supply, 1);
        Assert(supply.ImperialCourt!.Edicts.Count == 1, "Dynamic no double grain order", "");
        EdictRules.Reply(supply, EdictRules.Find(supply, 1)!, false);
        DynamicEdicts.Collect(supply, 1);
        var relief = supply.ImperialCourt.Edicts.Last();
        Assert(DynamicEdicts.Key(relief.Id) == DynamicEdicts.Aid && EdictRules.Reply(supply, relief, true),
            "Dynamic foreign aid accepted", "");
        var turn = new TurnManager();
        turn.Initialize(supply);
        var resolver = new CommandResolver();
        resolver.Initialize(turn, new CombatResolver(), locale);
        city.Food = 1000;
        int envoy = city.OfficerIds.First(i => i != supply.GetFaction(1)!.RulerOfficerId &&
            CommandOfficerAssignmentRules.CanReceiveOrder(supply, supply.GetOfficer(i)!));
        var sent = resolver.Execute(new CommandRequest { Type = CommandType.Diplomacy, ActorFactionId = 1,
            SourceCityId = 1, OfficerIds = new() { envoy }, DiplomacyActionType = DiplomacyActionType.CourtGrain, FoodToSend = 600 });
        Assert(sent.Success && supply.ImperialCourt.Granary == 0 && resolver.ResolvePendingCommand(supply.PendingCommands.Single()).Success &&
            city.Food == 400 && destination.Food == 5000 && supply.ImperialCourt.Granary == 600 &&
            supply.Quests.Single(q => q.Id == relief.Id).Current == 400, "Dynamic full court deposit, capped task credit", "");
        QuestRules.Update(supply, true);
        Assert(relief.Status == EdictStatus.Completed && QuestAchievements.Score(supply, 1) == 100,
            "Dynamic foreign aid paid once", "");
        var stock = Start(2);
        var tm = new TurnManager();
        tm.Initialize(stock);
        stock.ImperialCourt!.Granary = 39;
        tm.ApplyMonthlyEconomy();
        var shortage = stock.ImperialCourt!.Edicts.Single();
        stock.ImperialCourt.Granary = 900;
        DynamicEdicts.Collect(stock, 2);
        Assert(shortage.Status == EdictStatus.Expired && shortage.PrestigeChange == 0 &&
            !EdictRules.Reply(stock, shortage, true), "Dynamic resolved before answer voids without penalty", "");
    }

    private static void TestImperialEdicts(Func<WorldState> create, LocalizationService locale)
    {
        (WorldState world, TurnManager manager) Start(int id = 1)
        {
            var state = create();
            foreach (var f in state.Factions) f.IsPlayer = f.Id == id;
            state.Month = 2;
            var manager = new TurnManager();
            manager.Initialize(state);
            manager.AdvanceMonth();
            return (state, manager);
        }
        var (w, turn) = Start();
        var e = EdictRules.Find(w, 1)!;
        int ruler = w.GetFaction(1)!.RulerOfficerId;
        Assert(e is { Status: EdictStatus.Pending } && !EdictRules.Issue(w, 1) &&
            !w.Quests.Any(q => q.Id == EdictRules.Grain) && EdictRules.Find(Start(4).world, 4) == null,
            "Edict one invitation and no Han order for Yellow Turbans", "");
        Assert(!EdictRules.Reply(w, e with { }, true) && EdictRules.Reply(w, e, true) &&
            !EdictRules.Reply(w, e, false) && ImperialCourtRules.Standing(w, 1)?.Favor == 2,
            "Edict single authoritative reply", "");
        var q = w.Quests.Single(q => q.Id == EdictRules.Grain);
        QuestRules.Abandon(w, q);
        var resolver = new CommandResolver();
        resolver.Initialize(turn, new CombatResolver(), locale);
        var city = w.GetCity(1)!;
        int envoy = city.OfficerIds.First(i => i != ruler && CommandOfficerAssignmentRules.CanReceiveOrder(w, w.GetOfficer(i)!));
        city.Food = 1200;
        for (int i = 1; i <= 3; i++)
        {
            var sent = resolver.Execute(new CommandRequest { Type = CommandType.Diplomacy, ActorFactionId = 1,
                SourceCityId = 1, OfficerIds = new() { envoy }, DiplomacyActionType = DiplomacyActionType.CourtGrain,
                FoodToSend = 200 });
            Assert(sent.Success && q.Current == (i - 1) * 200 &&
                resolver.ResolvePendingCommand(w.PendingCommands.Single()).Success && q.Current == i * 200,
                "Edict only settled grain counts", i.ToString());
            w.PendingCommands.Clear();
            turn.AdvanceMonth();
        }
        QuestRules.Update(w, true);
        Assert(e.Status == EdictStatus.Completed && q.Status == QuestStatus.Completed && city.Food == 600 &&
            QuestAchievements.Score(w, 1) == 100 && QuestAchievements.Prestige(w, ruler) == 10 &&
            ImperialCourtRules.Standing(w, 1) is { Favor: 18, Merit: 32 } && !EdictRules.Issue(w, 1),
            "Edict deadline delivery and single payout", "");
        var (failed, months) = Start();
        var accepted = EdictRules.Find(failed, 1)!;
        EdictRules.Reply(failed, accepted, true);
        for (int i = 0; i < 4; i++) months.AdvanceMonth();
        Assert(accepted.Status == EdictStatus.Failed && QuestAchievements.Prestige(failed, ruler) == -3 &&
            ImperialCourtRules.Standing(failed, 1)?.Favor == -3, "Edict failure once", "");
        var (late, clock) = Start();
        var ignored = EdictRules.Find(late, 1)!;
        clock.AdvanceMonth();
        bool inclusive = EdictRules.CanReply(late, ignored);
        clock.AdvanceMonth();
        clock.AdvanceMonth();
        Assert(inclusive && ignored.Status == EdictStatus.Expired && !EdictRules.Reply(late, ignored, true) &&
            QuestAchievements.Prestige(late, ruler) == -5 && ImperialCourtRules.Standing(late, 1)?.Favor == -10,
            "Edict reply deadline inclusive", "");
        var (declined, _) = Start();
        var refusal = EdictRules.Find(declined, 1)!;
        Assert(EdictRules.Reply(declined, refusal, false) && !EdictRules.Reply(declined, refusal, true) &&
            ImperialCourtRules.Standing(declined, 1)?.Favor == -10 && QuestAchievements.Prestige(declined, ruler) == -5 &&
            !declined.Quests.Any(task => task.Id == EdictRules.Grain), "Edict refusal final", "");
    }

    private static void TestCourtOfferings(WorldState w, LocalizationService locale)
    {
        var turn = new TurnManager();
        turn.Initialize(w);
        var resolver = new CommandResolver();
        resolver.Initialize(turn, new CombatResolver(), locale);
        var city = w.GetCity(9)!;
        var other = w.Cities.First(c => c.OwnerFactionId == 2 && c.Id != 9);
        var ruler = w.GetFaction(2)!.RulerOfficerId;
        int envoy = city.OfficerIds.First(id => id != ruler && CommandOfficerAssignmentRules.CanReceiveOrder(w, w.GetOfficer(id)!));
        city.Gold = city.Food = 600;
        CommandRequest Gift(int gold, int food, int id) => new()
        {
            Type = CommandType.Diplomacy, ActorFactionId = 2, SourceCityId = city.Id,
            DiplomacyActionType = gold > 0 ? DiplomacyActionType.CourtTribute : DiplomacyActionType.CourtGrain,
            GoldToSend = gold, FoodToSend = food, OfficerIds = new() { id }
        };
        Assert(!resolver.Execute(Gift(100, 0, ruler)).Success && !resolver.Execute(Gift(101, 0, envoy)).Success &&
            !resolver.Execute(Gift(100, 200, envoy)).Success && !resolver.Execute(Gift(0, 800, envoy)).Success &&
            w.PendingCommands.Count == 0, "Court rejects invalid amounts and ruler", "");
        ImperialCourtRules.AdjustFavor(w, 2, 98);
        Assert(resolver.Execute(Gift(300, 0, envoy)).Success && city.Gold == 600 &&
            CourtOfferingRules.Quote(w, 2, other, envoy, DiplomacyActionType.CourtGrain, 0, 200, out _) == "offering.pending",
            "Court shared quota across cities and resources", "");
        var order = w.PendingCommands.Single();
        city.OwnerFactionId = 1;
        bool lost = !resolver.ResolvePendingCommand(order).Success;
        city.OwnerFactionId = 2;
        city.Gold = 299;
        bool shortfall = !resolver.ResolvePendingCommand(order).Success;
        city.Gold = 600;
        w.GetOfficer(envoy)!.CaptiveFactionId = 1;
        Assert(lost && shortfall && !resolver.ResolvePendingCommand(order).Success &&
            city.Gold == 600 && ImperialCourtRules.Standing(w, 2) == new CourtStanding(98),
            "Court rechecks ownership, stock and envoy before payment", "");
        w.GetOfficer(envoy)!.CaptiveFactionId = 0;
        Assert(resolver.ResolvePendingCommand(order).Success && city.Gold == 300 &&
            ImperialCourtRules.Standing(w, 2) is { Favor: 100, Merit: 6, LastOffering.Favor: 2 } &&
            ImperialCourtRules.Standing(w, 1) == new CourtStanding(), "Court caps favor and credits actual gains", "");
        w.PendingCommands.Remove(order);
        Assert(CourtOfferingRules.Quote(w, 2, city, envoy, DiplomacyActionType.CourtGrain, 0, 200, out _) == "offering.used",
            "Court receipt blocks second offering", "");
        city.Food = 630;
        turn.AdvanceMonth();
        Assert(city.Food == 600 && resolver.Execute(Gift(0, 600, envoy)).Success &&
            resolver.ResolvePendingCommand(w.PendingCommands.Single()).Success &&
            city.Food == 0 && city.Gold == 260 && ImperialCourtRules.Standing(w, 2) is { Favor: 100, Merit: 18 },
            "Court grain next month can earn merit at max favor", "");
    }

    private static void TestRulerStances(Func<WorldState> create)
    {
        WorldState Found()
        {
            var w = create();
            var start = new CustomRulerStart("青川", false, 30, true, 8, 70, 70, 70, 70, 70, 70,
                CustomRulerStart.DrawStartingOfficers(w), 500, Array.Empty<CustomRelative>());
            if (start.Apply(w) is { } error) throw new InvalidOperationException(error);
            w.Month = 2;
            StoryRules.Collect(w);
            FactionMissions.Collect(w);
            var viewer = w.Factions.Single(f => f.IsPlayer).Id;
            if (RulerStanceRules.Pending(w, viewer)) throw new InvalidOperationException("Stance before chapter");
            StoryRules.Finish(w, viewer, StoryRules.Pending(w, viewer)!);
            return w;
        }
        foreach (var choice in Enum.GetValues<RulerStance>())
        {
            var w = Found();
            int id = w.Factions.Single(f => f.IsPlayer).Id;
            var home = w.GetCity(8)!;
            int gold = home.Gold;
            var first = RulerStanceRules.Step(choice, 1).Task;
            var second = RulerStanceRules.Step(choice, 2).Task;
            int delta = choice == RulerStance.Court ? 10 : choice == RulerStance.Yellow ? -10 : 0;
            Assert(RulerStanceRules.Choose(w, id, choice) && !RulerStanceRules.Choose(w, id, RulerStance.Neutral) &&
                (w.GetDiplomacyRelation(id, 2)?.RelationScore ?? 0) == delta &&
                (w.GetDiplomacyRelation(id, 4)?.RelationScore ?? 0) == -delta &&
                !w.Quests.Any(q => q.Id == second.Id), "Stance and diplomacy once", choice.ToString());
            Assert(ImperialCourtRules.Standing(w, id)?.Favor == (choice switch
            {
                RulerStance.Court => 20, RulerStance.Yellow => -40, RulerStance.Independent => -10, _ => 0
            }), "Court stance favor applied once", choice.ToString());
            var q = w.Quests.Single(q => q.Id == first.Id);
            int enemy = RulerStanceRules.Enemy(second.Metric);
            if (enemy != 0) w.BattleReports.Add(new() { Id = 1, AttackerFactionId = id, DefenderFactionId = enemy, WinnerFactionId = id });
            switch (first.Metric)
            {
                case "troops": home.InfantryTroops += first.Target; break;
                case "farm": home.Farm = q.Goal; break;
                case "defense": home.Defense = q.Goal; break;
                case "commerce": home.Commercial = q.Goal; break;
            }
            w.Month++;
            QuestRules.Update(w, true);
            QuestRules.Update(w, true);
            var follow = w.Quests.Single(q => q.Id == second.Id);
            Assert(q.Status == QuestStatus.Completed && follow.Status == QuestStatus.Active && follow.Current == follow.Baseline &&
                home.Gold == gold + first.Reward && follow.Deadline == QuestRules.Date(w) + second.Months,
                "Stance follow-up with fresh baseline", choice.ToString());
            if (enemy != 0)
            {
                w.BattleReports.Add(new() { Id = 2, AttackerFactionId = id, DefenderFactionId = 6, WinnerFactionId = id });
                QuestRules.Update(w, true);
                Assert(follow.Status == QuestStatus.Active, "Unrelated victory excluded", choice.ToString());
                w.BattleReports.Add(new() { Id = 3, AttackerFactionId = enemy, DefenderFactionId = id, WinnerFactionId = id });
            }
            else if (second.Metric == "farm") home.Farm = follow.Goal;
            else w.Cities.First(c => c.OwnerFactionId == 0).OwnerFactionId = id;
            w.Month++;
            QuestRules.Update(w, true);
            QuestRules.Update(w, true);
            Assert(follow.Status == QuestStatus.Completed && home.Gold == gold + first.Reward + second.Reward &&
                w.Quests.Count(x => FactionMissions.For(x.Id)?.Stance != null) == 2,
                "Stance rewards paid once", choice.ToString());
        }
        var inherited = Found();
        var custom = inherited.Factions.Single(f => f.IsPlayer);
        var founder = custom.RulerOfficerId;
        RulerStanceRules.Choose(inherited, custom.Id, RulerStance.Neutral);
        var walls = inherited.Quests.Single(x => x.Id == "neutral_walls");
        custom.RulerOfficerId = custom.OfficerIds.First(id => id != founder);
        FactionMissions.Collect(inherited);
        inherited.GetCity(8)!.Defense = walls.Goal;
        inherited.Month++;
        QuestRules.Update(inherited, true);
        Assert(walls.OriginalRulerId == founder && walls.RewardedRulerId == custom.RulerOfficerId &&
            inherited.CustomStance!.RulerId == founder && !RulerStanceRules.Pending(inherited, custom.Id) &&
            inherited.Quests.Single(q => q.Id == "neutral_fields").AssignedRulerId == custom.RulerOfficerId,
            "Successor continues chosen stance without replay", walls.Id);
        foreach (var reason in new[] { "abandon", "lost city", "timeout" })
        {
            var w = Found();
            var id = w.Factions.Single(f => f.IsPlayer).Id;
            RulerStanceRules.Choose(w, id, RulerStance.Neutral);
            var q = w.Quests.Single(x => x.Id == "neutral_walls");
            if (reason == "abandon") QuestRules.Abandon(w, q);
            else if (reason == "lost city") w.GetCity(8)!.OwnerFactionId = 0;
            else w.Month = 8;
            QuestRules.Update(w, true);
            Assert(q.Status is QuestStatus.Abandoned or QuestStatus.Expired or QuestStatus.Failed &&
                !w.Quests.Any(x => x.Id == "neutral_fields"), "No stance follow-up", reason);
        }
        var sandbox = Found();
        sandbox.Mode = CampaignMode.NonHistorical;
        Assert(!RulerStanceRules.Choose(sandbox, sandbox.Factions.Single(f => f.IsPlayer).Id, RulerStance.Court),
            "No stance in sandbox", "custom ruler");
    }

    private static void TestFactionMissions(Func<WorldState> create, LocalizationService locale)
    {
        string[] expected = { "levies", "suppress", "vanguard", "yellow_realm", "frontier", "muster",
            "remounts", "caravan", "harvest", "recruit_talent" };
        for (int id = 1; id <= expected.Length; id++)
        {
            var w = create();
            foreach (var f in w.Factions) f.IsPlayer = f.Id == id;
            var player = w.GetFaction(id)!;
            w.Month = 2;
            w.BattleReports.Add(new() { Id = 1, AttackerFactionId = id, DefenderFactionId = 4, WinnerFactionId = id });
            QuestRules.Prepare(w);
            FactionMissions.Collect(w);
            Assert(!w.Quests.Any(q => FactionMissions.For(q.Id) != null), "No mission before story unlock", id.ToString());
            StoryRules.Collect(w);
            FactionMissions.Collect(w);
            FactionMissions.Collect(w);
            var q = w.Quests.Single(q => FactionMissions.For(q.Id) != null);
            var route = FactionMissions.For(q.Id)!;
            var home = w.GetCity(q.CityId)!;
            Assert(q.Id == expected[id - 1] && q.FactionId == id && q.AssignedRulerId == player.RulerOfficerId &&
                q.Goal > q.Baseline && q.Deadline == QuestRules.Date(w) + route.Task.Months &&
                Enum.GetValues<GameLanguage>().All(lang => !locale.TForLanguage(lang, "quest.desc." + q.Id).StartsWith("quest.")),
                "Faction mission assigned once", $"{id} {q.Id} {q.Baseline}->{q.Goal}");
            if (id == 2)
                w.BattleReports.Add(new() { Id = 2, AttackerFactionId = id, DefenderFactionId = 6, WinnerFactionId = id });
            QuestRules.Update(w, true);
            Assert(q.Status == QuestStatus.Active, "No unearned mission payout", q.Id);
            switch (route.Task.Metric)
            {
                case "farm": home.Farm = q.Goal; break;
                case "commerce": home.Commercial = q.Goal; break;
                case "defense": home.Defense = q.Goal; break;
                case "horses": home.Horses = q.Goal; break;
                case "troops": home.InfantryTroops += route.Task.Target; break;
                case "expand": w.Cities.First(c => c.OwnerFactionId == 0).OwnerFactionId = id; break;
                case "officers": player.OfficerIds.Add(w.Officers.First(o => !player.OfficerIds.Contains(o.Id)).Id); break;
                default: w.BattleReports.Add(new() { Id = 3, AttackerFactionId = 4, DefenderFactionId = id, WinnerFactionId = id }); break;
            }
            var gold = home.Gold;
            QuestRules.Update(w, true);
            QuestRules.Update(w, true);
            Assert(q.Status == QuestStatus.Completed && home.Gold == gold + q.Reward &&
                QuestAchievements.Score(w, id) == QuestAchievements.Bonus(q).Score &&
                QuestAchievements.Prestige(w, player.RulerOfficerId) == QuestAchievements.Bonus(q).Prestige,
                "Faction mission paid once", q.Id);
            w.Month = 3;
            StoryRules.Collect(w);
            Assert(StoryRules.Find(w, id, StoryRules.Expedition) != null, "Second chapter shared", id.ToString());
        }
        for (int id = 1; id <= expected.Length; id++)
        {
            var w = create();
            foreach (var f in w.Factions) f.IsPlayer = f.Id == id;
            var player = w.GetFaction(id)!;
            int founder = player.RulerOfficerId;
            w.Month = 2;
            StoryRules.Collect(w);
            FactionMissions.Collect(w);
            var q = w.Quests.Single(x => x.Id == expected[id - 1]);
            q.Tracked = true;
            var saved = (q.CityId, q.Baseline, q.Goal, q.Deadline, q.LastReportId, q.Reward);
            player.RulerOfficerId = player.OfficerIds.First(oid => oid != founder && w.GetOfficer(oid)?.IsAliveIn(w.Year) == true);
            FactionMissions.Collect(w);
            FactionMissions.Collect(w);
            QuestRules.Update(w, false);
            Assert(q.Status == QuestStatus.Active && q.Tracked && q.OriginalRulerId == founder && q.HandoverCount == 1 &&
                q.AssignedRulerId == player.RulerOfficerId &&
                saved == (q.CityId, q.Baseline, q.Goal, q.Deadline, q.LastReportId, q.Reward) &&
                w.Quests.Count(x => x.Id == "succession_stability") == 1, "Mission handover without reset", q.Id);
        }
        foreach (bool abandon in new[] { true, false })
        {
            var w = create();
            foreach (var f in w.Factions) f.IsPlayer = f.Id == 1;
            w.Month = 2;
            StoryRules.Collect(w);
            FactionMissions.Collect(w);
            w.GetFaction(1)!.RulerOfficerId = 1;
            FactionMissions.Collect(w);
            var task = w.Quests.Single(q => q.Id == "succession_stability");
            var home = w.GetCity(task.CityId)!;
            home.Food = 500;
            home.Loyalty = 69;
            int gold = home.Gold;
            if (abandon) QuestRules.Abandon(w, task);
            for (int i = 0; i < 6; i++) { w.Month++; QuestRules.Update(w, true); }
            FactionMissions.Collect(w);
            Assert(task.Status == (abandon ? QuestStatus.Abandoned : QuestStatus.Failed) &&
                task.Current == 0 && home.Gold == gold && task.RewardedRulerId == 0 &&
                w.Quests.Count(q => q.Id == task.Id) == 1, "No succession mission replay or payment", task.Status.ToString());
        }
        var state = create();
        foreach (var f in state.Factions) f.IsPlayer = f.Id == 1;
        state.Month = 2;
        state.GetFaction(1)!.RulerOfficerId = 1;
        StoryRules.Collect(state);
        FactionMissions.Collect(state);
        var levy = state.Quests.Single(q => q.Id == "levies");
        var stable = state.Quests.Single(q => q.Id == "succession_stability");
        Assert(levy.AssignedRulerId == 1 && stable.AssignedRulerId == 1, "Succession before chapter", levy.Id);
        state.GetCity(levy.CityId)!.OwnerFactionId = 0;
        QuestRules.Update(state, true);
        Assert(levy.Status == QuestStatus.Expired && stable.Status == QuestStatus.Expired,
            "Losing the mission city still expires both tasks", levy.Id);
        state.Month = 3;
        state.GetOfficer(127)!.IsDead = true;
        StoryRules.Collect(state);
        Assert(StoryRules.Find(state, 1, StoryRules.Expedition) == null, "Dead speaker blocks expedition", "He Jin");
    }

    private static void RunHistoricalRosterTests()
    {
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var scenarios = Path.Combine(data, "scenarios");
        var path = Path.Combine(data, "person", "officer_data.json");
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var world = WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale);
        using (var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(scenarios, "story1_scenario.json"))))
        {
            var openingLoyalty = source.RootElement.GetProperty("initialOfficerLoyalty");
            Assert(world.InitialOfficerLoyalty == null && world.Officers.Count == openingLoyalty.EnumerateObject().Count() &&
                world.Officers.All(o => o.Loyalty == openingLoyalty.GetProperty(o.Id.ToString()).GetInt32()),
                "Story 1 consumes scenario loyalty by officer ID at campaign creation", "all roster entries");
        }
        RunCampaignModeTests(mode => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, mode));
        var opening = WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, CampaignMode.Historical);
        foreach (var courtMode in Enum.GetValues<CampaignMode>())
            TestImperialCourt(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
                Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, courtMode));
        TestExpeditionOrders(() => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, CampaignMode.Historical), locale);
        TestDynamicEdicts(() => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale), locale);
        TestImperialEdicts(() => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale), locale);
        foreach (var financeMode in Enum.GetValues<CampaignMode>())
        {
            TestCourtDefense(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
                Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, financeMode));
            TestCourtSecurity(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
                Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, financeMode));
            TestCourtProtection(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
                Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, financeMode));
            TestCourtFinance(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
                Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, financeMode));
        }
        TestCourtOffices(() => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale));
        TestStoryPlanning(locale);
        TestAnnualCouncilRules(locale);
        TestCourtOfferings(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale), locale);
        TestRulerStances(() => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, CampaignMode.Historical));
        TestFactionMissions(() => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, CampaignMode.Historical), locale);
        TestStoryLinks(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, CampaignMode.Historical), locale);
        TestStoryEvents(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, CampaignMode.Historical));
        TestStoryChains(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, CampaignMode.Historical), locale);
        foreach (var mode in Enum.GetValues<CampaignMode>())
            TestQuests(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
                Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, mode));
        Assert(opening.CityStarts.Count == 15 && opening.CityStarts.All(c => c.Troops == opening.GetCity(c.CityId)!.GetTotalTroops()),
            "Declared garrisons match troop types", "13 occupied cities and two island starts");
        var order = OpeningDeployment.Choices(opening, 4).Single(d => d.ToCityId == 15);
        var ye = opening.GetCity(5)!;
        bool Rejected() => !OpeningDeployment.TryApply(opening, order) && opening.OpeningDecisions.Count == 0 &&
            ye.InfantryTroops == 1000 && opening.GetCity(15)!.InfantryTroops == 500;
        ye.Food = 149;
        Assert(Rejected(), "No deployment on insufficient food", "Ye");
        ye.Food = 1400;
        opening.GetCity(15)!.OwnerFactionId = 2;
        Assert(Rejected(), "No transfer to a lost city", "Runan");
        opening.GetCity(15)!.OwnerFactionId = 4;
        opening.GetFaction(4)!.RulerOfficerId = 67;
        Assert(Rejected(), "No inherited opening decision", "changed ruler");
        opening.GetFaction(4)!.RulerOfficerId = 66;
        opening.GetOfficer(66)!.CityId = 0;
        Assert(Rejected(), "Missing ruler skips deployment", "Zhang Jiao");
        opening.GetOfficer(66)!.CityId = 5;
        opening.Month = 2;
        Assert(Rejected(), "Deployment expires after January", "184");
        opening.Month = 1;
        opening.StoryId = "another_story";
        Assert(Rejected(), "No deployment in unrelated story", "same roster");
        opening.StoryId = order.StoryId;
        Assert(!OpeningDeployment.TryApply(opening, order with { FoodCost = 0 }) &&
            OpeningDeployment.TryApply(opening, order) && !OpeningDeployment.TryApply(opening, order) &&
            ye.Food == 1250 && ye.Troops == 1200 && opening.GetCity(15)!.Troops == 1300,
            "Authored cost and transfer applied once", "Ye to Runan");
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        Assert(locale.GetLegacyCityName("Luoyang") == "洛陽" && locale.GetLegacyCityName("Custom") == "Custom",
            "Legacy map names fall back to authored English for unknown cities", "Luoyang/Custom");
        var roster = world.Officers;
        Assert(json.RootElement.GetProperty("characters").EnumerateArray().All(row =>
            world.GetOfficer(row.GetProperty("id").GetInt32())?.HistoricalDeathYear ==
                (row.TryGetProperty("death_year", out var year) ? year.GetInt32() : 0)),
            "All recorded and missing historical years match the roster", "Story 1");
        Assert(world.GetOfficer(230) is { HistoricalDeathYear: 226 } shang && shang.IsAliveIn(227) &&
            roster.All(o => o.HistoricalDeathYear == 0 || o.HistoricalDeathYear > o.BirthYear) &&
            roster.All(o => !o.IsDead && o.DeathYear == 0), "Historical years never initialize campaign deaths", "450 officers");
        Assert(world.GetOfficer(1)!.HistoricalDeathYear == 223 && world.GetOfficer(21)!.HistoricalDeathYear == 220 &&
            world.GetOfficer(41)!.HistoricalDeathYear == 252 && world.GetOfficer(66)!.IsAliveIn(185) &&
            new[] { 43, 80, 122, 173, 378 }.All(id => world.GetOfficer(id)!.HistoricalDeathYear == 0),
            "Historical rulers and unresolved biographies", "chronology and namesakes");
        var additions = roster.Where(o => o.Id > 212).ToList();
        Assert(roster.Count == json.RootElement.GetProperty("count").GetInt32() &&
            roster.Select(o => o.Id).SequenceEqual(Enumerable.Range(1, 450)) &&
            roster.Select(o => o.NameZhHant).Distinct().Count() == roster.Count,
            "Official officer IDs and unique names", $"count={roster.Count}");
        Assert(json.RootElement.GetProperty("characters").EnumerateArray().Skip(212).All(o =>
            o.GetProperty("sanguozhi_volume").GetInt32() is >= 1 and <= 65 &&
            o.GetProperty("birth_year_estimated").ValueKind is JsonValueKind.True or JsonValueKind.False),
            "Source volume and birth year provenance", "new entries");
        Assert(additions.All(o => !string.IsNullOrWhiteSpace(o.Name) && !string.IsNullOrWhiteSpace(o.NameZhHant) &&
            o.BirthYear > 0 && roster.Count(r => r.Name == o.Name) == 1 &&
            new[] { o.Strength, o.Combat, o.Intelligence, o.Leadership, o.Politics, o.Charm, o.Loyalty, o.Ambition }
                .All(value => value is >= 1 and <= 100)), "Playable attributes and distinct English labels", "IDs 213–450");
        Assert(additions.All(o => o.RelationshipType.All(pair => roster.Any(r => r.Id != o.Id &&
            r.NameZhHant == pair.Key && r.RelationshipType.GetValueOrDefault(o.NameZhHant) == pair.Value))) &&
            OfficerRelationshipRules.HasFamilyRelationship(world.GetOfficer(57), world.GetOfficer(350)) &&
            OfficerRelationshipRules.HasFamilyRelationship(world.GetOfficer(54), world.GetOfficer(372)),
            "New family links resolve in both directions", "Zhuge Jin and Zhuge Ke, Ling Tong and Ling Cao");
        var assigned = world.Factions.SelectMany(f => f.OfficerIds).ToList();
        Assert(world.Cities.Count == 48 && world.Cities.Select(c => c.StartingBonus).Distinct().Count() == 48 &&
            world.Cities.All(c => c.StartingBonus is { } b && b.Farm + b.Commercial + b.Defense == 12 &&
                c.Farm == 60 + b.Farm && c.Commercial == 60 + b.Commercial && c.Defense == 55 + b.Defense),
            "Every city receives its distinct starting bonus once", $"cities={world.Cities.Count}");
        var north = world.GetCity(41)!;
        var south = world.GetCity(48)!;
        Assert(north.NameZhHant == "北夷城" && south.NameZhHant == "南夷城" &&
            north.MapY < south.MapY && north.OwnerFactionId == 0 && south.OwnerFactionId == 0 &&
            north.OfficerIds.Count == 0 && south.OfficerIds.Count == 0 &&
            north.ResourceDeposits.Single().Type == StrategicResourceType.Wood &&
            north.Commercial > south.Commercial && south.Farm > north.Farm && south.Food > north.Food &&
            north.ConnectedCityIds.Order().SequenceEqual(new[] { 47, 48 }) &&
            south.ConnectedCityIds.SequenceEqual(new[] { 41 }) && world.GetCity(47)!.ConnectedCityIds.Contains(41) &&
            north.RoadTerrains[47] == RoadTerrain.Sea && south.RoadTerrains[41] == RoadTerrain.Plain,
            "Two neutral island cities with distinct economies", "Shanyue to Northern Yizhou to Southern Yizhou");
        var rebels = world.Cities.Where(c => c.OwnerFactionId == 4).ToList();
        Assert(rebels.Select(c => c.Id).Order().SequenceEqual(new[] { 5, 15, 16 }) &&
            rebels.Sum(c => c.Troops) == 3500 && rebels.Sum(c => c.Gold) == 1500 &&
            rebels.Sum(c => c.Food) == 3400 && rebels.Sum(c => c.OfficerIds.Count) == 17 &&
            rebels.SelectMany(c => c.OfficerIds).Order().SequenceEqual(world.GetFaction(4)!.OfficerIds.Order()) &&
            new[] { 6, 7, 8, 11, 12 }.All(id => world.GetCity(id)?.OwnerFactionId == 0),
            "Yellow Turban starting positions and reserves", $"cities={rebels.Count}");
        Assert(assigned.Count == 65 && assigned.All(id => id <= 212) &&
            world.Cities.SelectMany(c => c.OfficerIds).Order().SequenceEqual(assigned.Order()),
            "Original starting appointments retained", $"assigned={assigned.Count}");
        var available = additions.Count(o => FreeOfficerMovement.IsFreeOfficer(world, o));
        Assert(available == 89 && roster.Count(o => FreeOfficerMovement.IsFreeOfficer(world, o)) == 144 &&
            additions.Where(o => o.BirthYear > 170).All(o => o.CityId == 0),
            "Adult newcomers enter the free pool", $"eligible={available}");
        var xuShu = world.GetOfficer(409)!;
        var startYear = world.Year;
        world.Year = 186;
        var tooYoung = !FreeOfficerMovement.IsFreeOfficer(world, xuShu);
        world.Year++;
        Assert(xuShu.NameZhHant == "徐庶" && tooYoung && FreeOfficerMovement.IsFreeOfficer(world, xuShu),
            "New officer enters free pool at age 14", "Xu Shu in 187");
        world.Year = startYear;
        var capital = world.GetCity(1)!;
        Assert(world.Cities.All(c => c.ConnectedCityIds.All(id => c.RoadTerrains.ContainsKey(id) &&
            world.GetCity(id)!.RoadTerrains[c.Id] == c.RoadTerrains[id])) &&
            world.Cities.SelectMany(c => c.RoadTerrains.Values).Distinct().Count() == 4,
            "All official road terrains are symmetric", "plain, mountain, river and sea");
        capital.DevelopmentDirection = CityDevelopmentDirection.Logistics;
        capital.HasMerchant = true;
        MarketRules.EnsureMarketInitialized(capital);
        capital.Parts = 8;
        capital.PartsProgress = 3;
        capital.Raided = true;
        capital.PendingMarketTrades.Add(new(1, MarketProductType.Food, false, 100, 700));
        var repo = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        var save = Path.Combine(Path.GetTempPath(), $"roster-{Guid.NewGuid():N}.json");
        try
        {
            foreach (var (size, lastName) in new[] { (450, "留贊"), (350, "諸葛恪"), (212, "曹豹") })
            {
                roster.RemoveAll(o => o.Id > size);
                var loaded = repo.SaveGame(save, world, "Roster", 1) ? repo.LoadSavedGame(save) : null;
                Assert(loaded?.GetCity(1) is { Raided: true } restored && restored.StartingBonus == capital.StartingBonus &&
                    restored.Farm == capital.Farm && restored.DevelopmentDirection == CityDevelopmentDirection.Logistics &&
                    restored.RoadTerrains[4] == RoadTerrain.Mountain && restored.MarketPriceReasons.Count == 6 &&
                    restored.Parts == 8 && restored.PartsProgress == 3 && restored.LastPartsBuyPrice == capital.LastPartsBuyPrice &&
                    restored.MerchantPartsStock == capital.MerchantPartsStock && restored.LastFoodBuyPrice == capital.LastFoodBuyPrice && restored.PendingMarketTrades.SequenceEqual(capital.PendingMarketTrades),
                    "Save retains trade, raid and starting values without reapplying bonuses", $"size={size}");
                Assert(loaded?.Officers.Count == size && loaded.GetOfficer(212)?.NameZhHant == "曹豹" &&
                    loaded.GetOfficer(size)?.NameZhHant == lastName && loaded.GetOfficer(size + 1) == null,
                    "Save preserves campaign roster", $"size={size}");
            }
        }
        finally { File.Delete(save); }

        RunOfficerLifeTests(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale));
    }

    private static void RunCampaignModeTests(Func<CampaignMode, WorldState> load)
    {
        var repo = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        var file = Path.Combine(Path.GetTempPath(), $"campaign-mode-{Guid.NewGuid():N}.json");
        try
        {
            Assert(repo.LoadSaveSlotSummary(file, 1) is { Exists: false, Incompatible: false, CanLoad: false },
                "Absent slot is empty", "not incompatible");
            foreach (var mode in Enum.GetValues<CampaignMode>())
            {
                foreach (var offset in new int?[] { null, -1, 0, 1, 2, 3 })
                {
                    var campaign = load(mode);
                    var faction = campaign.Factions.First(f => !f.IsPlayer && f.OfficerIds.Count >= 3);
                    var ruler = campaign.GetOfficer(faction.RulerOfficerId)!;
                    ruler.BirthYear = campaign.Year - 40;
                    ruler.HistoricalDeathYear = (campaign.Year + offset) ?? 0;
                    foreach (var id in faction.OfficerIds)
                        campaign.GetOfficer(id)!.Loyalty = id == ruler.Id ? 50 : 100;
                    CreateServices(campaign).Ai.RunFactionAppointmentDecisions(faction.Id);
                    var expected = mode == CampaignMode.Historical && offset is >= 0 and <= 2;
                    Assert((faction.RulerOfficerId != ruler.Id) == expected &&
                        ruler.IsAliveIn(campaign.Year + 4) && ruler.DeathYear == 0,
                        "Historical year only affects early AI abdication", $"{mode}, offset={offset}");
                }
                var world = load(mode);
                Assert(world.Mode == mode && world.Factions.Sum(f => f.OfficerIds.Count) == 65 &&
                    world.Cities.Count(c => c.OwnerFactionId > 0) == 13, "Scenario mode and initial ownership", mode.ToString());
                world.Year = 186;
                world.Month = 1;
                var liao = world.GetOfficer(94)!;
                liao.HistoricalDeathYear = 185;
                var ye = world.GetCity(5)!;
                Assert(CampaignModeRules.PreferredDebutCity(world, liao)?.Id ==
                    (mode == CampaignMode.Historical ? 5 : (int?)null), "Scenario debut preference", mode.ToString());
                ye.OwnerFactionId = 1;
                Assert(CampaignModeRules.PreferredDebutCity(world, liao) == null, "Conquest cancels preference", mode.ToString());
                ye.OwnerFactionId = 4;
                // Keep the city's free slots open without depending on random initial placement.
                foreach (var o in world.Officers.Where(o => o.Id != liao.Id && !FreeOfficerMovement.IsEmployed(world, o)))
                {
                    o.CityId = 0;
                    o.FreeOfficerStayMonths = 5;
                }
                FreeOfficerMovement.Advance(world);
                Assert(FreeOfficerMovement.IsFreeOfficer(world, liao) &&
                    (mode != CampaignMode.Historical || liao.CityId == 5), "Debut remains free", mode.ToString());
                world.ActiveBattleCampaigns.Add(new() { Id = 7, BattleSnapshotJson = "{}" });
                foreach (bool battle in new[] { false, true })
                {
                    if (!repo.SaveGame(file, world, "Mode", 1, battle, battle ? 7 : 0)) throw new IOException(file);
                    var doc = repo.LoadSaveDocument(file);
                    var slot = repo.LoadSaveSlotSummary(file, 1);
                    Assert(doc?.FormatVersion == SaveGameData.CurrentVersion && doc.World.Mode == mode &&
                        slot.CanLoad && slot.Mode == mode && slot.IsCampaignBattleSave == battle,
                        "Mode persists in world and slot", $"{mode}, battle={battle}");
                }
            }
            foreach (var invalid in new[] { "{}", "{broken", """{"World":{"Mode":"Historical"}}""",
                """{"FormatVersion":999,"World":{"Mode":"Historical"}}""",
                """{"FormatVersion":1,"World":{}}""", """{"FormatVersion":1,"World":{"Mode":"Other"}}""" })
            {
                File.WriteAllText(file, invalid);
                Assert(repo.LoadSaveDocument(file) == null && repo.LoadSaveSlotSummary(file, 1) is
                    { Exists: true, Incompatible: true, CanLoad: false } && File.ReadAllText(file) == invalid,
                    "Unsupported save blocked without rewriting", invalid);
            }
        }
        finally { File.Delete(file); }
    }

    private static void RunOfficerLifeTests(WorldState world)
    {
        Assert(world.GetOfficer(138)!.Name == "Yan Pu" && world.GetOfficer(209)!.Name == "Liang Xing" &&
            world.GetOfficer(210)!.Name == "Cheng Yin" && world.GetOfficer(208)!.Name == "Yan Gang" &&
            new[] { 125, 126, 145, 149, 150, 173, 174 }.All(id => world.GetOfficer(id)!.Sex == "Female"),
            "Story 1 identity corrections", "three names, seven sex fields");
        var names = world.Officers.ToDictionary(o => o.NameZhHant);
        var wu = world.GetOfficer(173)!;
        Assert(world.GetOfficer(150)!.NameZhHant == "卞夫人" && !names.ContainsKey("卞氏") &&
            wu.NameZhHant == "吳夫人" && wu.Name == "Lady Wu" &&
            wu.RelationshipType.GetValueOrDefault("孫堅") == "family,non-blood" &&
            new[] { 41, 42, 58, 328, 425 }.All(id =>
                wu.RelationshipType.GetValueOrDefault(world.GetOfficer(id)!.NameZhHant) == "family,blood") &&
            FreeOfficerMovement.IsFreeOfficer(world, wu),
            "Lady Wu replaces the duplicate Lady Bian", "Story 1 #173, Sun family");
        Assert(world.Officers.All(o => o.RelationshipType.All(pair =>
            names.TryGetValue(pair.Key, out var related) && related.Id != o.Id &&
            related.RelationshipType.GetValueOrDefault(o.NameZhHant) == pair.Value)) &&
            world.GetOfficer(4)!.RelationshipType.GetValueOrDefault("諸葛瑾") == "family,blood",
            "All family links are reciprocal", "entire roster");

        // Hit Huang Zhong's natural death roll through the actual month transition.
        world.Year = 200;
        world.RandomSeed = Enumerable.Range(1, 100000).First(seed =>
            new Random(HashCode.Combine(seed, 200, 2, 7, 4703)).NextDouble() < 0.0015);
        var (turn, resolver, _) = CreateServices(world);
        var succession = TestHelpers.World(year: 200, month: 1);
        succession.RandomSeed = world.RandomSeed;
        succession.Cities.Add(TestHelpers.City(1, "Capital", 1, 1000, 1000, 1000, new[] { 7, 8 }, Array.Empty<int>()));
        succession.Factions.Add(TestHelpers.Faction(1, "Old", false, 7, new[] { 7, 8 }));
        var ruler = TestHelpers.Officer(7, "Old", 1);
        ruler.BirthYear = 148;
        var heir = TestHelpers.Officer(8, "Heir", 1);
        heir.BirthYear = 170;
        heir.NameZhHant = "繼任者";
        succession.Officers.AddRange(new[] { ruler, heir });
        CreateServices(succession).Turn.AdvanceMonth();
        Assert(ruler.IsDead && succession.GetFaction(1) is { RulerOfficerId: 8, NameEn: "Heir", NameZhHant: "繼任者" } &&
            OfficerAppointmentRules.HasAppointment(heir, OfficerAppointmentRules.Lord),
            "Natural ruler death updates lord and both faction names", "200/2");
        var huang = world.GetOfficer(7)!;
        Assert(FreeOfficerMovement.IsFreeOfficer(world, huang), "Natural death setup", "free before February");
        turn.AdvanceMonth();
        Assert(huang.IsDead && huang.DeathYear == 200 && huang.CityId == 0 &&
            !FreeOfficerMovement.IsFreeOfficer(world, huang), "Natural death immediately excludes free movement", "200/2");
        var faction = world.GetFaction(1)!;
        faction.OfficerIds.Add(huang.Id);
        Assert(!CommandOfficerAssignmentRules.CanReceiveOrder(world, huang) &&
            !OfficerSuccessionAndPrefectRules.GetSuccessionCandidates(world, faction, null).Contains(huang.Id),
            "Dead officer cannot take orders or succeed", "even with stale membership");
        faction.OfficerIds.Remove(huang.Id);
        var captive = world.GetOfficer(5)!;
        captive.CaptiveFactionId = 1;
        captive.JailedCityId = 1;
        captive.DisplacedRulerFactionId = 2;
        world.PendingCapturedOfficerRecords.Add(new() { OfficerId = 5, WinnerFactionId = 1, WinnerCityId = 1 });
        Assert(resolver.ResolveCapturedOfficerDisposition(1, 5, CapturedOfficerDisposition.Kill).Success &&
            captive.IsDead && captive.CaptiveFactionId == 0 && captive.DisplacedRulerFactionId == 0 &&
            !world.PendingCapturedOfficerRecords.Any(r => r.OfficerId == 5) &&
            !resolver.ResolveCapturedOfficerDisposition(1, 5, CapturedOfficerDisposition.Free).Success,
            "Executed captive cannot be released or reclaim a city", "pending decision cleared");
        var historical = world.GetOfficer(6)!;
        historical.HistoricalDeathYear = world.Year;
        var repo = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        var file = Path.Combine(Path.GetTempPath(), $"officer-life-{Guid.NewGuid():N}.json");
        try
        {
            if (!repo.SaveGame(file, world)) throw new IOException(file);
            var loaded = repo.LoadSavedGame(file)!;
            Assert(loaded.GetOfficer(7)!.IsDead && loaded.GetOfficer(5)!.IsDead &&
                FreeOfficerMovement.IsFreeOfficer(loaded, loaded.GetOfficer(6)!),
                "Save distinguishes actual deaths from biographical reference", "200");
            var services = CreateServices(loaded);
            for (int i = 0; i < 11; i++) services.Turn.AdvanceMonth();
            Assert(loaded.Year == 201 && new[] { 5, 7 }.All(id => loaded.GetOfficer(id)!.CityId == 0 &&
                !FreeOfficerMovement.IsFreeOfficer(loaded, loaded.GetOfficer(id)!)) &&
                loaded.GetOfficer(6)!.HistoricalDeathYear == 200 && loaded.GetOfficer(6)!.IsAliveIn(201),
                "Only campaign deaths affect survival across years", "201/1");

            loaded.GetOfficer(209)!.Name = "Yan Gang";
            loaded.GetOfficer(210)!.Name = "custom";
            loaded.GetOfficer(125)!.Sex = "Male";
            loaded.GetOfficer(4)!.RelationshipType.Clear();
            loaded.GetOfficer(7)!.HistoricalDeathYear = 0;
            WorldRepository.RefreshOfficerReferences(loaded, world.Officers);
            Assert(loaded.GetOfficer(209)!.Name == "Liang Xing" && loaded.GetOfficer(210)!.Name == "custom" &&
                loaded.GetOfficer(125)!.Sex == "Female" && loaded.GetOfficer(4)!.RelationshipType.ContainsKey("諸葛瑾") &&
                loaded.GetOfficer(7) is { IsDead: true, DeathYear: 200, HistoricalDeathYear: 220 },
                "Reference refresh preserves custom names and deaths", "Story 1");
        }
        finally { File.Delete(file); }
    }
}
