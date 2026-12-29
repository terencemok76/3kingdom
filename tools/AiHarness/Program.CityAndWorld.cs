using System.IO;
using System.Reflection;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;
using ThreeKingdom.UI;

namespace AiHarness;

internal static partial class Program
{
    private static void RunCampaignHistoryTests()
    {
        var world = CreateBattleCampaignWorld();
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var player = world.GetFaction(1)!;
        var unknown = UnificationEnding.Build(world, player, locale).Zh;
        Assert(unknown.WinRate == null && unknown.ElapsedMonths == null && unknown.StartDate == "—",
            "record unknown opening and no decisions", unknown.StartDate);
        world.Month = 12;
        world.CampaignStartMonth = world.Year * 12 + 12;
        CampaignHistory.Begin(world);
        var history = world.History!;
        var turn = CreateServices(world).Turn;
        turn.Initialize(world);
        Assert(history.Months.Count == 1 && history.Opening is { Cities: 2, RulerId: 101 } &&
            history.Opening.Month == world.CampaignStartMonth, "history opening and repeat binding", $"months={history.Months.Count}");
        world.GetCity(2)!.OwnerFactionId = 1;
        turn.AdvanceMonth();
        player.QuickWins = 2;
        player.QuickLosses = 1;
        var record = UnificationEnding.Build(world, player, locale).Zh;
        Assert(record.ElapsedMonths == 1 && record.MonthsInPower == 2 && record.Battles == 3 &&
            record.WinRate is > 66 and < 67 && record.StartDate == locale.FormatYearMonth(world.Year - 1, 12),
            "record December to January and quick battles", record.StartDate);
        var archive = Path.Combine(Path.GetTempPath(), $"hall-{Guid.NewGuid():N}");
        var data = UnificationEnding.Build(world, player, locale);
        var entry = HallOfFame.Create(world, data, false);
        RunMeritTests(world, entry);
        try
        {
            var old = entry with { Merit = null, Finished = entry.Finished.AddDays(-1) };
            Assert(HallOfFame.Save(archive, old, history) && HallOfFame.Save(archive, entry, history) &&
                HallOfFame.Load(archive, FameGroup.Standard, out _).Single() == (entry with { Finished = old.Finished }),
                "hall upgrades unscored entry without changing date", old.Finished.ToString());
            entry = entry with { Finished = old.Finished };
            Assert(entry.Group == FameGroup.Standard && HallOfFame.Save(archive, entry, history) &&
                HallOfFame.Save(archive, entry with { Defeat = true }, history) &&
                HallOfFame.Load(archive, FameGroup.Standard, out _).Single() == entry,
                "hall keeps first ending across reloads", entry.Id.ToString());
            history.DebugRun = true;
            var debug = HallOfFame.Create(world, data, true);
            history.ModId = "test-mod";
            var mod = HallOfFame.Create(world, data, true);
            history.Automated = true;
            var test = HallOfFame.Create(world, data, true);
            Assert(debug.Group == FameGroup.Debug && mod.Group == FameGroup.Mod && test.Group == FameGroup.Test &&
                new[] { debug, mod, test }.All(e => HallOfFame.Save(archive, e, history) &&
                    HallOfFame.Load(archive, e.Group, out _).Single() == e) &&
                HallOfFame.Load(archive, FameGroup.Standard, out _).Single() == entry,
                "hall isolated categories", "standard, debug, mod, test");
            File.WriteAllText(Path.Combine(archive, "Standard", "corrupt.json"), "{");
            Assert(HallOfFame.Load(archive, FameGroup.Standard, out int skipped).Single() == entry && skipped == 1,
                "hall skips corrupt sibling", $"skipped={skipped}");
            Assert(!HallOfFame.Delete(archive, debug with { Finished = debug.Finished.AddMinutes(1) }) &&
                HallOfFame.Delete(archive, debug) && !HallOfFame.Delete(archive, debug) &&
                HallOfFame.Load(archive, FameGroup.Debug, out _).Count == 0 &&
                new[] { entry, mod, test }.All(e => HallOfFame.Load(archive, e.Group, out _).Single() == e),
                "hall delete rejects stale and missing records and isolates same ID across groups", debug.Id.ToString());
        }
        finally
        {
            if (Directory.Exists(archive)) Directory.Delete(archive, true);
        }
        Assert(history.Months.Count == 2 && history.Months[1].Month == history.Months[0].Month + 1 &&
            history.Months[0].Cities == 3 && history.Opening!.CityOwners[2] == 2,
            "history December close and January rollover", $"months={history.Months.Count}");
        world.Cities.Reverse();
        foreach (var city in world.Cities) city.OwnerFactionId = 0;
        CampaignHistory.Record(world);
        CampaignHistory.Record(world);
        Assert(history.Months.Count == 2 && history.Months[0].CityOwners[2] == 1 &&
            history.Months[1] is { Cities: 0, Food: 0, Gold: 0 } && history.Months[1].CityOwners[2] == 0,
            "history ending and replay", $"cities={history.Months[^1].Cities}");
        var repo = new WorldRepository(false);
        var path = Path.Combine(Path.GetTempPath(), $"history-{Guid.NewGuid():N}.json");
        try
        {
            world.GetCity(2)!.OwnerFactionId = 1;
            repo.SaveGame(path, world);
            var loaded = repo.LoadSavedGame(path)!;
            Assert(loaded.History!.Months[^1].CityOwners[2] == 1 && loaded.History.Months[^1].Cities == 1,
                "history mid-month save", $"cities={loaded.History.Months[^1].Cities}");
            turn.Initialize(loaded);
            Assert(loaded.History!.CampaignId == history.CampaignId && loaded.History.Months.Count == 2 &&
                loaded.History.Opening!.CityOwners[2] == 2 && loaded.History.Months[0].Cities == 3,
                "history save round trip", $"months={loaded.History.Months.Count}");
            world.History = null;
            repo.SaveGame(path, world);
            var legacy = repo.LoadSavedGame(path)!;
            turn.Initialize(legacy);
            Assert(legacy.History is { Opening: null, Months.Count: 1 } &&
                legacy.History.CampaignId == repo.LoadSavedGame(path)!.History!.CampaignId &&
                legacy.History.Months[0].Month == world.CampaignStartMonth + 1,
                "history legacy resume", $"months={legacy.History?.Months.Count}");
            CampaignHistory.Begin(world);
            Assert(world.History!.CampaignId != history.CampaignId, "history fresh campaign", $"distinct={world.History.CampaignId != history.CampaignId}");
        }
        finally { File.Delete(path); }
    }

    private static void RunMeritTests(WorldState world, FameEntry entry)
    {
        int[] thresholds = [0, 3000, 5000, 6000, 7000, 8000, 9000, 9500];
        string[] grades = ["E", "D", "C", "B", "A", "S", "SS", "SSS"];
        for (int i = 0; i < thresholds.Length; i++)
        {
            int last = i == 7 ? 10000 : thresholds[i+1] - 1;
            Assert(CampaignMerit.GradeFor(thresholds[i]) == grades[i] && CampaignMerit.GradeFor(last) == grades[i],
                "merit threshold " + grades[i], $"{thresholds[i]}–{last}");
        }
        var perfect = new CampaignMerit(1, 2000, 1500, 1000, 1000, 1000, 1000, 1000, 1500, true, false);
        Assert(perfect.Valid && perfect.Total == 10000 && perfect.TitleKey(false) == "merit.SSS" &&
            perfect.TitleKey(true) != "merit.SSS" && !(perfect with { Military = 2001 }).Valid,
            "merit caps and victory title", perfect.Grade);
        var original = entry.Merit!;
        var history = world.History!;
        var before = System.Text.Json.JsonSerializer.Serialize(history);
        var loss = CampaignMerit.Calculate(world, entry.Zh, true);
        Assert(original.Valid && original.Total == entry.Score && original.Achievement > loss.Achievement &&
            CampaignMerit.Calculate(world, entry.En, false) == original &&
            System.Text.Json.JsonSerializer.Serialize(history) == before, "merit language and replay stable", original.Total.ToString());
        var aged = CampaignMerit.Calculate(world, entry.Zh with { ElapsedMonths = 60 }, true);
        Assert(aged == CampaignMerit.Calculate(world, entry.Zh with { ElapsedMonths = 600 }, true),
            "merit survival capped", aged.Achievement.ToString());
        var reports = world.BattleReports;
        reports.Add(new() { AttackerFactionId = 1, AttackerCommittedTroops = 100, AttackerLostTroops = 100 });
        var costly = CampaignMerit.Calculate(world, entry.Zh, false);
        reports[^1].AttackerLostTroops = 0;
        Assert(costly.Military < CampaignMerit.Calculate(world, entry.Zh, false).Military,
            "merit casualty cost", costly.Military.ToString());
        reports.RemoveAt(reports.Count - 1);
        var mode = world.Mode;
        var options = world.StoryOptions;
        world.Mode = CampaignMode.Historical;
        world.StoryOptions = StoryPreferences.Full;
        world.Quests.Add(new() { FactionId = 1, Status = QuestStatus.Failed });
        var failed = CampaignMerit.Calculate(world, entry.Zh, false);
        world.Quests[^1].Status = QuestStatus.Completed;
        var done = CampaignMerit.Calculate(world, entry.Zh, false);
        world.StoryOptions = StoryPreferences.Strategy;
        var strategy = CampaignMerit.Calculate(world, entry.Zh, false);
        Assert(failed.Objectives && done.History > failed.History && !strategy.Objectives &&
            strategy.History == original.History, "merit no disabled mission penalty", strategy.History.ToString());
        world.Quests.RemoveAt(world.Quests.Count - 1);
        world.Mode = mode;
        world.StoryOptions = options;
    }

    private static void RunPrewarDispatchValidationTest()
    {
        foreach (var change in new[] { "ownership", "route", "capture", "automatic source", "lost posting" })
        foreach (var duringReply in new[] { false, true })
        {
            // A campaign envoy may already have left the home city's roster.
            if (duringReply && change == "lost posting") continue;
            var world = CreateBattleCampaignWorld();
            var source = TestHelpers.City(4, "Ally", 3, 1500, 4000, 4000, new[] { 301 }, new[] { 2 });
            world.Cities.Add(source);
            world.Officers.Add(TestHelpers.Officer(301, "AllyOfficer", 4));
            world.Factions.Add(TestHelpers.Faction(3, "Ally", false, 301, new[] { 301 }));
            world.DiplomacyRelations.Add(new DiplomacyRelationData
            {
                FactionAId = 1, FactionBId = 3, Status = DiplomacyStatusType.Alliance, RemainingMonths = 12, RelationScore = 100
            });
            var request = new PrewarAllianceRequestData
            {
                InviterFactionId = 1, AllyFactionId = 3, TargetCityId = 2, EnvoyOfficerId = 102,
                SourceCityId = change == "automatic source" ? 0 : 4, RequestedTroops = 100, RequestedGold = 30, RequestedFood = 40
            };
            var scheduled = BattleCampaignService.TrySchedulePrewarAlliance(world, request);
            CreateServices(world).Turn.AdvanceMonth();
            var accepted = scheduled && !request.IsPending && world.PrewarAllianceRequests.Contains(request);
            var envoy = world.GetOfficer(102)!;
            var campaign = BattleCampaignService.CreateCampaign(world, CreateBattleCampaignAttack(), DefenderBattlePlan.FieldIntercept);
            var before = world.Cities.Select(c => (c.Id, c.Troops, c.Gold, c.Food)).ToArray();
            if (duringReply) BattleCampaignService.DispatchPrewarAllies(world, campaign);
            switch (change)
            {
                case "ownership": source.OwnerFactionId = 2; break;
                case "capture": envoy.CaptiveFactionId = 2; break;
                case "lost posting": world.GetCity(3)!.OfficerIds.Remove(envoy.Id); break;
                default: source.ConnectedCityIds.Clear(); break;
            }
            BattleCampaignService.DispatchPrewarAllies(world, campaign);
            var timing = duringReply
                ? campaign.Invitations.SingleOrDefault() is { Status: BattleInvitationStatus.Pending, ResponseBattleDays: > 0 }
                : campaign.Invitations.SingleOrDefault() is { Status: BattleInvitationStatus.Declined, ResponseBattleDays: 0 };
            BattleCampaignService.DispatchPrewarAllies(world, campaign);
            BattleCampaignService.AdvanceInvitationResponses(world, campaign, 10);
            Assert(accepted && timing && campaign.Invitations.SingleOrDefault() is { Status: BattleInvitationStatus.Declined } &&
                   campaign.Reinforcements.Count == 0 && world.PrewarAllianceRequests.Count == 0 &&
                   (duringReply || !BattleCampaignService.IsOfficerCommitted(world, envoy.Id)) &&
                   (change != "capture" || envoy.CaptiveFactionId == 2) &&
                   before.SequenceEqual(world.Cities.Select(c => (c.Id, c.Troops, c.Gold, c.Food))),
                $"prewar dispatch {change} duringReply={duringReply}", $"accepted={accepted}, timing={timing}, orders={campaign.Reinforcements.Count}");
        }
    }

    private static void RunPrewarAllianceRequestTest()
    {
        var world = CreateBattleCampaignWorld();
        var ally = TestHelpers.City(4, "Ally", 3, 1500, 4000, 4000, new[] { 301 }, new[] { 2 });
        world.Cities.Add(ally);
        world.Officers.Add(TestHelpers.Officer(301, "AllyOfficer", 4));
        world.Factions.Add(TestHelpers.Faction(3, "Ally", false, 301, new[] { 301 }));
        world.DiplomacyRelations.Add(new DiplomacyRelationData { FactionAId = 1, FactionBId = 3, Status = DiplomacyStatusType.Alliance, RemainingMonths = 12, RelationScore = 80 });
        var request = new PrewarAllianceRequestData { InviterFactionId = 1, AllyFactionId = 3, TargetCityId = 2, EnvoyOfficerId = 102, RequestedTroops = 600, PromisedGold = 100 };
        var accepted = BattleCampaignService.TrySchedulePrewarAlliance(world, request);
        var pendingBeforeBattle = request.IsPending && request.AcceptedMonth == 0;
        var envoyLocked = BattleCampaignService.IsOfficerCommitted(world, request.EnvoyOfficerId);
        var sourceGold = world.GetCity(3)!.Gold;
        var competingCommand = CreateServices(world).Resolver.Execute(new CommandRequest
        {
            Type = CommandType.Develop, ActorFactionId = 1, SourceCityId = 3, OfficerIds = new List<int> { 102 }
        });
        Assert(!competingCommand.Success && world.GetCity(3)!.Gold == sourceGold &&
               !world.PendingCommands.Any(item => item.Type == CommandType.Develop && item.OfficerIds.Contains(102)),
            "prewar envoy command lock", "a waiting envoy cannot be assigned to development or spend city resources");
        var duplicateRejected = !BattleCampaignService.TrySchedulePrewarAlliance(world, request);
        world.Cities.Add(TestHelpers.City(6, "Other target", 2, 500, 500, 1000, Array.Empty<int>(), new[] { 4 }));
        ally.ConnectedCityIds.Add(6);
        var secondRequest = new PrewarAllianceRequestData { InviterFactionId = 1, AllyFactionId = 3, TargetCityId = 6, SourceCityId = 4, EnvoyOfficerId = 102, RequestedTroops = 100 };
        var busyEnvoyRejected = !BattleCampaignService.TrySchedulePrewarAlliance(world, secondRequest);
        secondRequest.EnvoyOfficerId = 301;
        var foreignEnvoyRejected = !BattleCampaignService.TrySchedulePrewarAlliance(world, secondRequest);
        Assert(busyEnvoyRejected && foreignEnvoyRejected && world.PrewarAllianceRequests.Count == 1,
            "prewar envoy availability", "a committed or foreign officer cannot be reused for another agreement");
        var campaign = BattleCampaignService.CreateCampaign(world, CreateBattleCampaignAttack(), DefenderBattlePlan.FieldIntercept);
        BattleCampaignService.DispatchPrewarAllies(world, campaign);
        var earlyBattlePending = campaign.Invitations.Count == 0 && campaign.Reinforcements.Count == 0 && request.IsPending && world.PrewarAllianceRequests.Contains(request);
        CreateServices(world).Turn.AdvanceMonth();
        var replyNextMonth = !request.IsPending && request.AcceptedMonth == world.Month;
        BattleCampaignService.DispatchPrewarAllies(world, campaign);
        var notAppliedToExistingBattle = campaign.Invitations.Count == 0 && campaign.Reinforcements.Count == 0 && world.PrewarAllianceRequests.Contains(request);
        campaign.Stage = CampaignStage.Resolved;
        var laterCampaign = BattleCampaignService.CreateCampaign(world, CreateBattleCampaignAttack(), DefenderBattlePlan.FieldIntercept);
        BattleCampaignService.DispatchPrewarAllies(world, laterCampaign);
        ResolveScheduledAiReplies(world, laterCampaign);
        var order = laterCampaign.Reinforcements.SingleOrDefault(item => item.FactionId == 3);
        BattleCampaignService.DispatchPrewarAllies(world, laterCampaign);
        Assert(accepted && pendingBeforeBattle && earlyBattlePending && replyNextMonth && notAppliedToExistingBattle && envoyLocked && duplicateRejected &&
               order != null && order.Side == CampaignBattleSide.Attacker && order.Status == ReinforcementStatus.Traveling &&
               order.SourceCityId == 4 && order.Teams.Count > 0 && world.PrewarAllianceRequests.Count == 0 && laterCampaign.Reinforcements.Count == 1 && laterCampaign.Invitations.Single().PromisedGold == 100,
            "prewar reply and battle timing", $"pending={earlyBattlePending}, reply={replyNextMonth}, oldBattleExcluded={notAppliedToExistingBattle}, laterOrder={order?.Status}");

        var expiryWorld = CreateBattleCampaignWorld();
        expiryWorld.Year = 200; expiryWorld.Month = 10;
        expiryWorld.Cities.Add(TestHelpers.City(4, "Ally", 3, 1500, 4000, 4000, new[] { 301 }, new[] { 2 }));
        expiryWorld.Officers.Add(TestHelpers.Officer(301, "AllyOfficer", 4));
        expiryWorld.Factions.Add(TestHelpers.Faction(3, "Ally", false, 301, new[] { 301 }));
        expiryWorld.DiplomacyRelations.Add(new DiplomacyRelationData { FactionAId = 1, FactionBId = 3, Status = DiplomacyStatusType.Alliance, RemainingMonths = 12, RelationScore = 80 });
        var expiring = new PrewarAllianceRequestData { InviterFactionId = 1, AllyFactionId = 3, TargetCityId = 2, EnvoyOfficerId = 102, RequestedTroops = 600 };
        var expiryAccepted = BattleCampaignService.TrySchedulePrewarAlliance(expiryWorld, expiring);
        expiring = System.Text.Json.JsonSerializer.Deserialize<PrewarAllianceRequestData>(System.Text.Json.JsonSerializer.Serialize(expiring))!;
        expiryWorld.PrewarAllianceRequests[0] = expiring;
        var expiryTurn = CreateServices(expiryWorld).Turn;
        var initiallyPending = expiring.IsPending && BattleCampaignService.IsOfficerCommitted(expiryWorld, 102);
        expiryTurn.AdvanceMonth();
        var acceptedNextMonth = !expiring.IsPending && expiring.AcceptedYear == 200 && expiring.AcceptedMonth == 11;
        for (var i = 0; i < 5; i++) expiryTurn.AdvanceMonth();
        var beforeExpiry = expiryWorld.PrewarAllianceRequests.Contains(expiring) &&
            BattleCampaignService.GetPrewarAllianceMonthsRemaining(expiryWorld, expiring) == 1 && BattleCampaignService.IsOfficerCommitted(expiryWorld, 102);
        expiryTurn.AdvanceMonth();
        Assert(expiryAccepted && initiallyPending && acceptedNextMonth && beforeExpiry && expiryWorld.Year == 201 && expiryWorld.Month == 5 &&
               !expiryWorld.PrewarAllianceRequests.Contains(expiring) && !BattleCampaignService.IsOfficerCommitted(expiryWorld, 102),
            "prewar alliance expiry", "agreement expires after six months across years and releases envoy after save round trip");

        foreach (var newOwner in new[] { 0, 1, 3, 4 })
        {
            var changedWorld = CreateBattleCampaignWorld();
            changedWorld.Cities.Add(TestHelpers.City(4, "Ally", 3, 1500, 4000, 4000, new[] { 301 }, new[] { 2 }));
            changedWorld.Officers.Add(TestHelpers.Officer(301, "AllyOfficer", 4));
            changedWorld.Factions.Add(TestHelpers.Faction(3, "Ally", false, 301, new[] { 301 }));
            changedWorld.DiplomacyRelations.Add(new DiplomacyRelationData { FactionAId = 1, FactionBId = 3, Status = DiplomacyStatusType.Alliance, RemainingMonths = 12, RelationScore = 80 });
            var changed = new PrewarAllianceRequestData { InviterFactionId = 1, AllyFactionId = 3, TargetCityId = 2, EnvoyOfficerId = 102, RequestedTroops = 600 };
            var scheduled = BattleCampaignService.TrySchedulePrewarAlliance(changedWorld, changed);
            var changedTurn = CreateServices(changedWorld).Turn;
            changedTurn.AdvanceMonth();
            var wasAccepted = !changed.IsPending && BattleCampaignService.IsOfficerCommitted(changedWorld, 102);
            changedWorld.GetCity(2)!.OwnerFactionId = newOwner;
            changedTurn.AdvanceMonth();
            Assert(scheduled && wasAccepted && !changedWorld.PrewarAllianceRequests.Contains(changed) && !BattleCampaignService.IsOfficerCommitted(changedWorld, 102),
                "prewar target ownership changed", $"owner={newOwner}, envoy released");
        }

        var declinedWorld = CreateBattleCampaignWorld();
        declinedWorld.Cities.Add(TestHelpers.City(4, "Ally", 3, 1500, 4000, 4000, new[] { 301 }, new[] { 2 }));
        declinedWorld.Officers.Add(TestHelpers.Officer(301, "AllyOfficer", 4));
        declinedWorld.Factions.Add(TestHelpers.Faction(3, "Ally", false, 301, new[] { 301 }));
        var revoked = new DiplomacyRelationData { FactionAId = 1, FactionBId = 3, Status = DiplomacyStatusType.Alliance, RemainingMonths = 12, RelationScore = 80 };
        declinedWorld.DiplomacyRelations.Add(revoked);
        var declinedRequest = new PrewarAllianceRequestData { InviterFactionId = 1, AllyFactionId = 3, TargetCityId = 2, SourceCityId = 4, EnvoyOfficerId = 102, RequestedTroops = 600 };
        var submitted = BattleCampaignService.TrySchedulePrewarAlliance(declinedWorld, declinedRequest);
        revoked.RemainingMonths = 1;
        CreateServices(declinedWorld).Turn.AdvanceMonth();
        Assert(submitted && !declinedWorld.PrewarAllianceRequests.Contains(declinedRequest) && !BattleCampaignService.IsOfficerCommitted(declinedWorld, 102),
            "prewar delayed reply", "an alliance expiring at the next month declines the request and releases the envoy");
    }

    private static void RunDefenderPlanOverrideTest()
    {
        var world = CreateBattleCampaignWorld();
        var services = CreateServices(world);
        var scheduled = services.Resolver.Execute(new CommandRequest
        {
            Type = CommandType.Attack,
            ActorFactionId = 1,
            SourceCityId = 1,
            TargetCityId = 2,
            GoldToSend = 100,
            FoodToSend = 500,
            DefenderBattlePlanOverride = DefenderBattlePlan.FieldIntercept,
            OfficerIds = new List<int> { 101 },
            AttackOfficerDeployments = new List<AttackOfficerDeploymentData>
            {
                new() { OfficerId = 101, TroopType = TroopType.Infantry, TroopCount = 1000 }
            }
        });
        var pending = world.PendingCommands.Single(command => command.Type == CommandType.Attack);
        var resolved = services.Turn.ResolvePendingCommands(services.Resolver).Single();
        var campaign = world.ActiveBattleCampaigns.Single();
        Assert(
            scheduled.Success && resolved.Success &&
            pending.DefenderBattlePlanOverride == DefenderBattlePlan.FieldIntercept &&
            campaign.DefenderPlan == DefenderBattlePlan.FieldIntercept && campaign.Stage == CampaignStage.FieldBattle,
            "Debug defender plan override",
            $"scheduled={scheduled.Success}, override={pending.DefenderBattlePlanOverride}, stage={campaign.Stage}");
    }

    private static void RunAiReliefTests()
    {
        foreach (var troops in new[] { 1998, 1999 })
        {
            var border = TestHelpers.World();
            border.Cities.Add(TestHelpers.City(1, "Border", 1, 2000, 5000, troops, [101], [2]));
            border.Cities.Add(TestHelpers.City(2, "Neighbor", 2, 1000, 1000, 300, [201], [1]));
            border.Officers.Add(TestHelpers.Officer(101, "Ruler", 1));
            border.Officers.Add(TestHelpers.Officer(201, "Neighbor", 2));
            border.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101]));
            border.Factions.Add(TestHelpers.Faction(2, "Neighbor", false, 201, [201]));
            border.UpsertCityIntel(1, 2, 2);
            CreateServices(border).Ai.RunSingleCityDecision(1, 1);
            var attack = border.PendingCommands.SingleOrDefault(c => c.Type == CommandType.Attack);
            Assert(troops == 1998 ? attack == null : attack?.TroopsToSend == 999,
                "Expansion leaves minimum garrison", $"troops={troops}, sent={attack?.TroopsToSend}");
        }

        var world = TestHelpers.World();
        var source = TestHelpers.City(1, "Depot", 1, 150, 600, 1100, [], [2]);
        var target = TestHelpers.City(2, "Outpost", 1, 0, 0, 0, [], [1]);
        source.Wood = 900;
        target.Wood = 460;
        source.Horses = 51;
        target.Horses = 50;
        world.Cities.AddRange([source, target]);
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 0, []));
        var services = CreateServices(world);
        services.Ai.RunSingleCityDecision(1, 1);
        var move = world.PendingCommands.Single(c => c.Type == CommandType.Move);
        Assert(move.TroopsToSend == 100 && move.GoldToSend == 50 && move.FoodToSend == 100,
            "Depot retains minimum stocks", $"{move.TroopsToSend}/{move.GoldToSend}/{move.FoodToSend}");
        Assert(move.WoodToSend == 40 && move.HorsesToSend == 0, "Storage limit and tiny gap",
            $"wood={move.WoodToSend}, horses={move.HorsesToSend}");

        world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(1, "Depot", 1, 500, 1000, 1800, [], [2, 3]));
        world.Cities.Add(TestHelpers.City(2, "Border", 1, 500, 1000, 1200, [], [1, 4]));
        world.Cities.Add(TestHelpers.City(3, "Outpost", 1, 500, 1000, 200, [], [1]));
        world.Cities.Add(TestHelpers.City(4, "Enemy", 2, 500, 1000, 1200, [], [2]));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 0, []));
        world.Factions.Add(TestHelpers.Faction(2, "Enemy", false, 0, []));
        services = CreateServices(world);
        services.Ai.RunSingleCityDecision(1, 1);
        move = world.PendingCommands.Single(c => c.Type == CommandType.Move);
        Assert(move.TargetCityId == 3 && move.TroopsToSend == 800, "Fill deficient garrison before routine border delivery",
            $"target={move.TargetCityId}, troops={move.TroopsToSend}");

        world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(1, "Capital", 1, 900, 1000, 2200, [101, 102, 103], [2]));
        world.Cities.Add(TestHelpers.City(2, "Vacant", 1, 500, 1000, 2200, [], [1, 3]));
        world.Cities.Add(TestHelpers.City(3, "Second", 1, 700, 1000, 2200, [104, 105], [2]));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101, 102, 103, 104, 105]));
        foreach (var city in world.Cities)
            foreach (var id in city.OfficerIds)
                world.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", city.Id));
        OfficerAppointmentRules.AddAppointment(world.GetOfficer(102)!, OfficerAppointmentRules.Governor);
        services = CreateServices(world);
        services.Ai.RunSingleCityDecision(1, 1);
        services.Ai.RunSingleCityDecision(1, 3);
        var orders = world.PendingCommands.Where(c => c.Type == CommandType.Move && c.TargetCityId == 2).ToList();
        Assert(orders.Count == 1 && orders[0].GoldToSend == 200 && orders[0].OfficerIds.SequenceEqual(new[] { 103 }),
            "One relief officer and half the gold gap, no duplicate delivery", $"orders={orders.Count}");
        services.Resolver.ResolvePendingCommand(orders.First());
        Assert(world.GetCity(2)!.OfficerIds.Contains(103) && !world.GetCity(1)!.OfficerIds.Contains(103) &&
            world.GetOfficer(103)!.CityId == 2, "Relief officer arrives through normal move", $"city={world.GetOfficer(103)!.CityId}");
    }

    private static void RunAiMultiCityLogisticsTest()
    {
        var world = TestHelpers.World();
        var source = TestHelpers.City(31, "AiDepot", 2, 600, 900, 1200, Array.Empty<int>(), new[] { 32 });
        var relay = TestHelpers.City(32, "AiRelay", 2, 700, 700, 900, Array.Empty<int>(), new[] { 31, 33 });
        var frontline = TestHelpers.City(33, "AiFrontline", 2, 500, 100, 100, Array.Empty<int>(), new[] { 32, 34 });
        var enemy = TestHelpers.City(34, "EnemyBorder", 3, 500, 500, 500, Array.Empty<int>(), new[] { 33 });
        source.Horses = 90;
        source.Wood = 90;
        source.Metal = 60;
        source.Stone = 30;
        world.Cities.AddRange(new[] { source, relay, frontline, enemy });
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(3, "Enemy", false, 0, Array.Empty<int>()));
        var services = CreateServices(world);

        _ = services.Ai.RunSingleCityDecision(2, source.Id);

        var order = world.PendingCommands.SingleOrDefault(command => command.Type == CommandType.Move && command.SourceCityId == source.Id);
        Assert(
            order?.TargetCityId == frontline.Id && order.RouteCityIds.SequenceEqual(new[] { source.Id, relay.Id, frontline.Id }) &&
            order.TroopsToSend > 0 && order.GoldToSend > 0 && order.FoodToSend > 0 &&
            order.HorsesToSend > 0 && order.WoodToSend > 0 && order.MetalToSend > 0 && order.StoneToSend > 0,
            "AI schedules multi-city logistics without the old 800-troop gap",
            $"target={order?.TargetCityId}, route={string.Join('>', order?.RouteCityIds ?? new List<int>())}, troops={order?.TroopsToSend}, gold={order?.GoldToSend}, food={order?.FoodToSend}, raw={order?.WoodToSend}/{order?.MetalToSend}/{order?.StoneToSend}");
    }

    private static void RunTestCityOwnerSwitchTest()
    {
        var world = TestHelpers.World();
        var city = TestHelpers.City(21, "Relay", 1, 0, 0, 0, Array.Empty<int>(), Array.Empty<int>());
        var aiCity = TestHelpers.City(22, "AiCity", 2, 0, 0, 0, Array.Empty<int>(), Array.Empty<int>());
        world.Cities.AddRange(new[] { city, aiCity });
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 0, Array.Empty<int>()));
        world.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { Id = 1, CityId = city.Id, State = InternalAffairsScheduleState.Active });

        var switched = TestCityOwnershipRules.TrySwitchToNextActiveFaction(world, city, out var previousFactionId, out var nextFactionId);
        Assert(
            switched && previousFactionId == 1 && nextFactionId == 2 && city.OwnerFactionId == 2 && world.InternalAffairsSchedules.Count == 0,
            "Test city ownership switch cycles to the next active faction and clears city schedules",
            $"switched={switched}, owner={city.OwnerFactionId}, previous={previousFactionId}, next={nextFactionId}, schedules={world.InternalAffairsSchedules.Count}");
    }

    private static void RunCityPanelTests()
    {
        var world = TestHelpers.World(month: 3);
        var city = TestHelpers.City(1, "Home", 1, 120, 85, 2400, [], []);
        var enemy = TestHelpers.City(2, "Foreign", 2, 10, 10, 100, [], []);
        var other = TestHelpers.City(3, "Other", 1, 0, 0, 0, [], []);
        world.Cities.AddRange([other, enemy, city]);
        Assert(CityPanelRules.AdjacentOwnedCity(world, 1, city, false) == other &&
            CityPanelRules.AdjacentOwnedCity(world, 1, other, true) == city &&
            CityPanelRules.AdjacentOwnedCity(world, 1, enemy, true) == city, "Cycle cities", "wrap and skip foreign cities");
        Assert(CityPanelRules.Budget(world, enemy, 1) == null && CityPanelRules.Budget(world, city, 0) == null &&
            CityPanelRules.AdjacentOwnedCity(world, 2, enemy, true) == null, "City panel visibility", "no enemy budget or single-city loop");
        Assert(CityPanelRules.Budget(world, city, 1) is { Upkeep: 60, LowFood: true } &&
            CityPanelRules.Budget(world, other, 1) is { LowFood: false, MissingFood: 0 }, "Garrison coverage", "one month and no garrison");
        world.PendingCommands.Add(new() { ActorFactionId = 1, SourceCityId = 1, Type = CommandType.Move, GoldToSend = 50, FoodToSend = 30 });
        world.InternalAffairsSchedules.Add(new() { CityId = 1, InvestedGold = 100, TotalMonths = 3, RemainingMonths = 2 });
        var budget = CityPanelRules.Budget(world, city, 1);
        Assert(budget is { MissingGold: 30, MissingFood: 5, LowFood: false } && city.Gold == 120 && city.Food == 85,
            "Pending resources", "shortfalls after reservations without mutating stock");
        world.PendingCommands[0].IsTraveling = true;
        world.InternalAffairsSchedules[0].SkipExecutionYear = world.Year;
        world.InternalAffairsSchedules[0].SkipExecutionMonth = world.Month;
        city.Food = 180;
        Assert(CityPanelRules.Budget(world, city, 1) is { WorkCost: 0, Gold: 120, Food: 180, LowFood: false },
            "No double charge", "skip dispatched cargo, skipped work and three-month food warning");
        city.Food = 3749;
        var below = CityPanelRules.NearCapacity(city, MarketProductType.Food);
        city.Food = 3750;
        Assert(!below && CityPanelRules.NearCapacity(city, MarketProductType.Food), "Capacity threshold", "75 percent");
    }

    private static void RunCityBudgetTests()
    {
        var world = TestHelpers.World(month: 3);
        RunCityPanelTests();
        var city = TestHelpers.City(1, "Budget", 1, 800, 1400, 1500, [101], []);
        world.Cities.Add(city);
        world.Officers.Add(TestHelpers.Officer(101, "Ruler", 1));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101]));
        CityBudget Budget(DomesticPolicy style) => CityBudget.Calculate(world, city, FactionPolicyRules.Resolve(world, 1, style));
        Assert(Budget(DomesticPolicy.Prosperity).DiscretionaryGold == 320, "March reserves one month", "800 - 400 - 80");
        world.Month = 4;
        Assert(Budget(DomesticPolicy.Prosperity).DiscretionaryGold == 0 &&
            Budget(DomesticPolicy.Expansion).DiscretionaryGold == 220, "April budgets through next tax", "12 months");
        world.Month = 1;
        Assert(Budget(DomesticPolicy.Expansion).RecruitCount(city) == 200 &&
            Budget(DomesticPolicy.Prosperity).RecruitCount(city) == 133 &&
            Budget(DomesticPolicy.Defense).RecruitCount(city) == 0, "Policy changes affordable recruits", "same starting stock");
        world.PendingCommands.Add(new PendingCommandData { Type = CommandType.Move, ActorFactionId = 1, SourceCityId = 1,
            GoldToSend = 200, FoodToSend = 300 });
        world.InternalAffairsSchedules.Add(new InternalAffairsScheduleData { CityId = 1, IsAuthorizedPlan = true,
            State = InternalAffairsScheduleState.Active, InvestedGold = 100, TotalMonths = 5, RemainingMonths = 5 });
        city.PrefectPlanRemainingMonths = 5;
        city.PrefectPlanInvestedGold = 100;
        Assert(Budget(DomesticPolicy.Balanced) is { FreeGold: 300, FreeFood: 1100, DiscretionaryGold: 200 },
            "Outstanding work counted once until April", Budget(DomesticPolicy.Balanced).ToString());
        world.PendingCommands[0].IsTraveling = true;
        Assert(Budget(DomesticPolicy.Balanced).FreeGold == 500, "Dispatched cargo already deducted", "no second deduction");
        world.PendingCommands.Clear();
        world.InternalAffairsSchedules.Clear();
        city.PrefectPlanRemainingMonths = 0;
        city.Food = 500;
        Assert(Budget(DomesticPolicy.Balanced).RecruitCount(city) == 0, "Normal recruitment preserves grain", "500 food");
        city.InfantryTroops = 950;
        Assert(Budget(DomesticPolicy.Balanced).RecruitCount(city) == 50, "Emergency reserve covers only shortfall", "950 + 50");
        city.InfantryTroops = 1500;
        // Isolate the merchant from work assignments between the two decisions.
        city.OfficerIds.Clear();
        var services = CreateServices(world);
        city.HasMerchant = true;
        MarketRules.EnsureMarketInitialized(city);
        var lotCost = MarketRules.GetBuyUnitPrice(city, MarketProductType.Food) * MarketRules.GetTradeLotSize(MarketProductType.Food);
        city.Gold = lotCost;
        world.Factions[0].DomesticPolicy = DomesticPolicy.Balanced;
        services.Ai.RunSingleCityDecision(1, 1);
        Assert(city.Gold == lotCost && city.Food == 500, "Routine purchase protects reserves", $"gold={city.Gold}");
        city.Food = 400;
        services.Ai.RunSingleCityDecision(1, 1);
        Assert(city.Gold == 0 && city.Food == 500, "Emergency food may draw on reserves", $"gold={city.Gold}");

        foreach (var player in new[] { true, false })
        {
            var local = TestHelpers.World();
            var town = TestHelpers.City(1, "Prefect", 1, 480, 2400, 1500, [101, 102], []);
            local.Cities.Add(town);
            local.Factions.Add(TestHelpers.Faction(1, "Local", player, 101, town.OfficerIds));
            local.Factions[0].DomesticPolicy = DomesticPolicy.Prosperity;
            local.Officers.Add(TestHelpers.Officer(101, "Lord", 1));
            local.Officers.Add(TestHelpers.Officer(102, "Governor", 1));
            OfficerAppointmentRules.AddAppointment(local.GetOfficer(102)!, OfficerAppointmentRules.Governor);
            var result = CreateServices(local).Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Full);
            Assert(result.Success && town.PrefectPlanTotalMonths == 1 && town.PrefectPlanInvestedGold == 70,
                $"Short prefect plan player={player}", $"months={town.PrefectPlanTotalMonths}");
        }
    }

    private static void RunCoreActionsTest()
    {
        var world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(2, "CoreCity", 2, 600, 1500, 1500, new[] { 201, 202, 203 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(201, "A1", 2, 70, 80, 75, 70));
        world.Officers.Add(TestHelpers.Officer(202, "A2", 2, 65, 88, 60, 68));
        world.Officers.Add(TestHelpers.Officer(203, "A3", 2, 60, 70, 85, 72));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 201, new[] { 201, 202, 203 }));
        var services = CreateServices(world);

        _ = services.Ai.RunSingleCityDecision(2, 2);

        var recruitPending = world.PendingCommands.Count(x => x.Type == CommandType.Recruit);
        var internalAffairsCount = world.InternalAffairsSchedules.Count(x => x.State == InternalAffairsScheduleState.Active);
        var searchPending = world.PendingCommands.Count(x => x.Type == CommandType.Search);
        var city = world.GetCity(2)!;
        Assert(recruitPending == 1, "AI recruit scheduling", $"pending={recruitPending}");
        Assert(internalAffairsCount == 1, "AI internal affairs scheduling", $"active={internalAffairsCount}");
        Assert(searchPending == 1, "AI search scheduling", $"pending={searchPending}");
        Assert(city.LastSearchYear == world.Year && city.LastSearchMonth == world.Month, "AI search marked used", $"lastSearch={city.LastSearchYear}/{city.LastSearchMonth}");
        // Search resolves at month end, and internal affairs does not consume resources immediately.
        var expectedGold = 600 - RecruitRules.GetRecruitGoldCost(TroopType.Infantry, 200);
        var expectedFood = 1500 - RecruitRules.GetRecruitFoodCost(TroopType.Infantry, 200);
        Assert(city.Gold == expectedGold && city.Food == expectedFood, "AI core action immediate costs", $"gold={city.Gold}/{expectedGold}, food={city.Food}/{expectedFood}");
        Assert(RecruitRules.PendingRequests(world, city, 2) == 200 && RecruitRules.PendingRequests(world, city, 1) == 0,
            "Pending recruits visible only to owner", "200 requested");
        var recruit = world.PendingCommands.Single(x => x.Type == CommandType.Recruit);
        var officer = world.GetOfficer(recruit.OfficerIds.Single())!;
        var estimate = RecruitRules.Estimate(200, CommandResolver.RecruitCharm(world, officer), city, recruit.RecruitTroopType);
        int before = city.Troops;
        services.Turn.ResolvePendingCommands(services.Resolver);
        int added = city.Troops - before;
        Assert(added >= estimate.Min && added <= estimate.Max && RecruitRules.PendingRequests(world, city, 2) == 0,
            "Month end replaces pending count with actual recruits", $"{added} within {estimate}");
        city.Horses = 5;
        Assert(RecruitRules.Estimate(100, 70, city, TroopType.Cavalry) == (5, 5), "Recruit forecast respects horses", "5 mounts");
    }

    private static void RunMainCityRulesTest()
    {
        var world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(4, "Fallback", 1, 0, 0, 0, Array.Empty<int>(), Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(8, "RulerCity", 1, 0, 0, 0, new[] { 101 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "Ruler", 8));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        Assert(MainCityRules.FindMainCity(world, 1)?.Id == 8, "Main city follows ruler", "ruler present");
        world.Cities.Add(TestHelpers.City(9, "Border", 2, 500, 100, 5000, Array.Empty<int>(), new[] { 4, 8 }));
        world.Cities.Add(TestHelpers.City(10, "Vacant", 0, 500, 100, 5000, Array.Empty<int>(), new[] { 4, 8 }));
        world.GetCity(4)!.ConnectedCityIds.AddRange(new[] { 8, 9, 10 });
        world.GetCity(8)!.ConnectedCityIds.AddRange(new[] { 4, 9, 10 });
        world.GetCity(4)!.Gold = 800;
        world.GetCity(8)!.Food = 1200;
        var preview = LordPreview.Create(world, world.GetFaction(1)!);
        Assert(preview.MainCity?.Id == 8 && preview.Cities.Length == 2 && preview.Cities[0].Id == 8 &&
            preview.Gold == 800 && preview.Food == 1200 && preview.Troops == 0, "Lord preview owned totals", "two cities");
        Assert(preview.VacantCities == 1 && preview.Neighbors.Length == 1 && preview.Neighbors[0] == 2 &&
            preview.KeyOfficers.Length == 0, "Lord preview unique borders and ruler exclusion", "shared roads");
        world.GetCity(4)!.Troops = 8000;
        var reinforced = LordPreview.Create(world, world.GetFaction(1)!);
        Assert(reinforced.Difficulty >= 1 && reinforced.Difficulty < preview.Difficulty && preview.Difficulty <= 5,
            "Lord preview difficulty decreases with reinforcements", "border pressure");
        world.GetOfficer(101)!.CaptiveFactionId = 2;
        Assert(MainCityRules.FindMainCity(world, 1)?.Id == 4, "Main city falls back when ruler captive", "captive");
        world.GetCity(4)!.OwnerFactionId = 2;
        world.GetCity(8)!.OwnerFactionId = 2;
        Assert(MainCityRules.FindMainCity(world, 1) == null, "Main city unavailable without owned cities", "no city");
    }

    private static void RunSeasonalGoldTest()
    {
        var world = TestHelpers.World(month: 4);
        world.Cities.Add(TestHelpers.City(2, "AiGoldCity", 2, 1000, 1000, 1200, new[] { 201 }, Array.Empty<int>()));
        world.GetCity(2)!.DisasterPrevention = 120;
        world.Officers.Add(TestHelpers.Officer(201, "A1", 2));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 201, new[] { 201 }));
        world.RandomSeed = FindSeedForWorldWithoutMonthlyEvents(world);
        var services = CreateServices(world);

        var result = services.Turn.ApplyMonthlyEconomy();
        var city = world.GetCity(2)!;

        Assert(result.AnnualGoldCollected == 1872, "AI seasonal gold total", $"annualGold={result.AnnualGoldCollected}");
        Assert(city.Gold == 2872, "AI seasonal gold applied", $"gold={city.Gold}");
    }

    private static void RunSeasonalFoodTest()
    {
        var world = TestHelpers.World(month: 8);
        world.Cities.Add(TestHelpers.City(2, "AiFoodCity", 2, 1000, 1000, 2000, new[] { 201 }, Array.Empty<int>()));
        world.GetCity(2)!.DisasterPrevention = 120;
        world.Officers.Add(TestHelpers.Officer(201, "A1", 2));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 201, new[] { 201 }));
        world.RandomSeed = FindSeedForWorldWithoutMonthlyEvents(world);
        var services = CreateServices(world);

        var result = services.Turn.ApplyMonthlyEconomy();
        var city = world.GetCity(2)!;

        Assert(result.AnnualFoodCollected == 2736, "AI seasonal food total", $"annualFood={result.AnnualFoodCollected}");
        Assert(city.Food == 3686, "AI seasonal food applied with upkeep", $"food={city.Food}");
    }

    private static void RunResourceDepotStorageTest()
    {
        var world = TestHelpers.World(month: 2);
        var playerCity = TestHelpers.City(1, "PlayerCity", 1, 1000, 12000, 0, Array.Empty<int>(), Array.Empty<int>());
        var aiCity = TestHelpers.City(2, "AiCity", 2, 1000, 1000, 0, Array.Empty<int>(), Array.Empty<int>());
        playerCity.GranaryLevel = 1;
        playerCity.HorseStableLevel = 1;
        playerCity.Horses = 600;
        playerCity.Metal = 1200;
        playerCity.Wood = 1200;
        playerCity.Stone = 1200;
        aiCity.Metal = 1200;
        aiCity.Wood = 1200;
        aiCity.Stone = 1200;
        aiCity.ResourceDepotLevel = 1;
        world.Cities.Add(playerCity);
        world.Cities.Add(aiCity);
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 0, Array.Empty<int>()));
        world.RandomSeed = FindSeedForWorldWithoutMonthlyEvents(world);

        var result = CreateServices(world).Turn.ApplyMonthlyEconomy();
        var playerReport = result.PlayerCityEconomyReports.SingleOrDefault(report => report.CityId == playerCity.Id);
        var aiDepotChosen = AiConstructionRules.ChooseConstructionProjectType(world, aiCity) == ConstructionProjectType.ResourceDepot;
        var granaryCity = new CityData { GranaryLevel = 4, Food = 19000, Wood = 100, Stone = 100 };
        var horseStableCity = new CityData { HorseStableLevel = 4, Horses = 750, Wood = 100, Stone = 100 };
        var pastureCity = new CityData { BowWorkshopLevel = 1, SiegeWorkshopLevel = 3, HorsePastureLevel = 4, Wood = 100, Metal = 100, Stone = 100 };
        var workshopCity = new CityData
        {
            Id = 4,
            OwnerFactionId = 1,
            BowWorkshopLevel = 1,
            SiegeWorkshopLevel = 2,
            HorsePastureLevel = 5,
            GranaryLevel = 5,
            HorseStableLevel = 5,
            ResourceDepotLevel = 5,
            Wood = 100,
            Metal = 100,
            Stone = 100,
            ConnectedCityIds = new List<int> { 5 }
        };
        var enemyCity = new CityData { Id = 5, OwnerFactionId = 2 };
        world.Cities.Add(workshopCity);
        world.Cities.Add(enemyCity);
        var aiGranaryChosen = AiConstructionRules.ChooseConstructionProjectType(world, granaryCity) == ConstructionProjectType.Granary;
        var aiHorseStableChosen = AiConstructionRules.ChooseConstructionProjectType(world, horseStableCity) == ConstructionProjectType.HorseStable;
        var aiPastureChosen = AiConstructionRules.ChooseConstructionProjectType(world, pastureCity) == ConstructionProjectType.HorsePasture;
        var aiWorkshopChosen = AiConstructionRules.ChooseConstructionProjectType(world, workshopCity) == ConstructionProjectType.SiegeWorkshop;
        var strategist = new OfficerData { Id = 901, CityId = playerCity.Id, Intelligence = 90 };
        world.Officers.Add(strategist);
        var playerFaction = world.GetFaction(1)!;
        playerFaction.OfficerIds.Add(strategist.Id);
        playerFaction.ChiefStrategistOfficerId = strategist.Id;
        var plannedSupplyCity = new CityData { Food = 2500, Wood = 100, Stone = 100 };
        var strategistPlan = AiConstructionRules.ChooseCityDevelopmentPlan(world, plannedSupplyCity, playerFaction);
        var strategistProject = AiConstructionRules.ChooseConstructionProjectType(world, plannedSupplyCity, strategistPlan);
        var basicPlan = AiConstructionRules.ChooseCityDevelopmentPlan(world, plannedSupplyCity, world.GetFaction(2));

        var productionCity = TestHelpers.City(6, "WorkshopCity", 1, 1000, 1000, 3000, new[] { 902 }, new[] { 7 });
        productionCity.SiegeWorkshopLevel = 1;
        productionCity.Wood = 100;
        productionCity.Metal = 100;
        productionCity.Stone = 100;
        var frontlineCity = TestHelpers.City(7, "FrontlineCity", 1, 1000, 1000, 500, Array.Empty<int>(), new[] { 6, 8 });
        var enemyFrontierCity = TestHelpers.City(8, "EnemyFrontier", 2, 1000, 1000, 500, Array.Empty<int>(), new[] { 7 });
        enemyFrontierCity.Defense = 85;
        var workshopGovernor = new OfficerData { Id = 902, CityId = productionCity.Id, Intelligence = 60, Politics = 90, Appointments = new List<string> { OfficerAppointmentRules.Governor } };
        var chancellor = new OfficerData { Id = 903, CityId = playerCity.Id, Intelligence = 70, Politics = 90 };
        world.Cities.AddRange(new[] { productionCity, frontlineCity, enemyFrontierCity });
        world.Officers.AddRange(new[] { workshopGovernor, chancellor });
        playerFaction.OfficerIds.AddRange(new[] { workshopGovernor.Id, chancellor.Id });
        playerFaction.ChancellorOfficerId = chancellor.Id;
        world.UpsertCityIntel(1, enemyFrontierCity.Id, 3);
        var equipmentPlan = AiConstructionRules.ChooseSiegeEquipmentPlan(world, productionCity, playerFaction);
        var logisticsServices = CreateServices(world);
        productionCity.Wood = 49;
        logisticsServices.Ai.RunSingleCityDecision(playerFaction.Id, productionCity.Id);
        var machining = world.InternalAffairsSchedules.Any(s => s.CityId == productionCity.Id &&
            s.JobType == InternalAffairsJobType.Manufacturing && s.ConstructionProjectType == ConstructionProjectType.Parts);
        logisticsServices.Turn.ResolvePendingCommands(logisticsServices.Resolver);
        Assert(machining && productionCity.Parts == 1 && productionCity.PartsProgress == 0 &&
            productionCity.Wood == 48 && productionCity.Metal == 99,
            "AI processes materials to cover a small wood shortage", $"parts={productionCity.Parts}");
        logisticsServices.Turn.AdvanceMonth();
        var manufacturingResult = logisticsServices.Ai.RunSingleCityDecision(playerFaction.Id, productionCity.Id);
        var manufacturingScheduled = world.InternalAffairsSchedules.Any(schedule =>
            schedule.CityId == productionCity.Id &&
            schedule.JobType == InternalAffairsJobType.Manufacturing &&
            schedule.ConstructionProjectType == ConstructionProjectType.Ram);
        productionCity.RamCount = 1;
        var deliveryResult = logisticsServices.Ai.RunSingleCityDecision(playerFaction.Id, productionCity.Id);
        var shipment = logisticsServices.Ai.LastLogisticsDecisionResult;
        Assert(shipment is { Success: true, IsLogisticsOrder: true } && shipment.MessageEn.Length > 0 &&
            logisticsServices.Ai.LastPublicDecisionResult?.MessageEn.Contains(shipment.MessageEn) != true,
            "AI shipment details stay separate from public city decisions", "siege delivery");
        var deliveryScheduled = world.PendingCommands.Any(command =>
            command.Type == CommandType.Move && command.SourceCityId == productionCity.Id && command.TargetCityId == frontlineCity.Id &&
            command.SiegeEngineAllocation.Ram == 1 && command.WoodToSend == 0 && command.MetalToSend == 0 && command.StoneToSend == 0);

        var materialCity = TestHelpers.City(12, "MaterialWorkshop", 1, 1000, 1000, 3000, new[] { 904 }, new[] { 13 });
        materialCity.SiegeWorkshopLevel = 1;
        materialCity.Wood = 40;
        materialCity.ResourceDeposits.Add(new CityResourceDepositData
        {
            Type = StrategicResourceType.Metal,
            MonthlyYield = 30,
            RemainingReserve = 300
        });
        var materialFrontline = TestHelpers.City(13, "MaterialFrontline", 1, 1000, 1000, 500, Array.Empty<int>(), new[] { 12, 14 });
        var materialEnemy = TestHelpers.City(14, "MaterialEnemy", 2, 1000, 1000, 500, Array.Empty<int>(), new[] { 13 });
        materialEnemy.Defense = 85;
        var materialOfficer = new OfficerData { Id = 904, CityId = materialCity.Id, Intelligence = 70, Politics = 80 };
        world.Cities.AddRange(new[] { materialCity, materialFrontline, materialEnemy });
        world.Officers.Add(materialOfficer);
        playerFaction.OfficerIds.Add(materialOfficer.Id);
        _ = logisticsServices.Ai.RunSingleCityDecision(playerFaction.Id, materialCity.Id);
        var materialExtractionScheduled = world.InternalAffairsSchedules.Any(schedule =>
            schedule.CityId == materialCity.Id && schedule.JobType == InternalAffairsJobType.Extraction && schedule.RemainingMonths == 1);

        var poorWorkshop = TestHelpers.City(15, "PoorWorkshop", 1, 1000, 1000, 3000, Array.Empty<int>(), new[] { 17 });
        poorWorkshop.SiegeWorkshopLevel = 1;
        poorWorkshop.Wood = 40;
        var richWorkshop = TestHelpers.City(16, "RichWorkshop", 1, 1000, 1000, 3000, Array.Empty<int>(), new[] { 17 });
        richWorkshop.SiegeWorkshopLevel = 2;
        richWorkshop.Wood = 100;
        richWorkshop.Metal = 100;
        var coordinatedFrontline = TestHelpers.City(17, "CoordinatedFrontline", 1, 1000, 1000, 500, Array.Empty<int>(), new[] { 15, 16, 18 });
        var coordinatedEnemy = TestHelpers.City(18, "CoordinatedEnemy", 2, 1000, 1000, 500, Array.Empty<int>(), new[] { 17 });
        coordinatedEnemy.Defense = 85;
        world.Cities.AddRange(new[] { poorWorkshop, richWorkshop, coordinatedFrontline, coordinatedEnemy });
        world.UpsertCityIntel(1, coordinatedEnemy.Id, 3);
        var poorWorkshopPlan = AiConstructionRules.ChooseSiegeEquipmentPlan(world, poorWorkshop, playerFaction);
        var richWorkshopPlan = AiConstructionRules.ChooseSiegeEquipmentPlan(world, richWorkshop, playerFaction);
        var coordinatedProduction = !poorWorkshopPlan.IsValid && richWorkshopPlan.IsValid &&
                                    richWorkshopPlan.TargetCityId == coordinatedFrontline.Id && richWorkshopPlan.ProjectType == ConstructionProjectType.Ram;

        var horseWorld = TestHelpers.World(month: 1);
        var horseCity = TestHelpers.City(3, "HorseCity", 1, 1000, 1000, 0, Array.Empty<int>(), Array.Empty<int>());
        horseCity.Horses = 399;
        horseCity.HorseStableLevel = 1;
        horseWorld.Cities.Add(horseCity);
        horseWorld.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        horseWorld.RandomSeed = FindSeedForWorldWithoutMonthlyEvents(horseWorld);
        var horseResult = CreateServices(horseWorld).Turn.ApplyMonthlyEconomy();
        var constrainedBirths = horseResult.PlayerCityHorseBirths.SingleOrDefault(entry => entry.CityId == horseCity.Id).Amount;

        Assert(
            playerCity.Food == 10000 && playerCity.Horses == 400 && playerCity.Metal == 500 && playerCity.Wood == 500 && playerCity.Stone == 500 &&
            aiCity.Metal == 1000 && aiCity.Wood == 1000 && aiCity.Stone == 1000 &&
            playerReport != null &&
            playerReport.FoodCapacity == 10000 && playerReport.HorseCapacity == 400 && playerReport.MetalCapacity == 500 && playerReport.WoodCapacity == 500 && playerReport.StoneCapacity == 500 &&
            playerReport.StorageLoss.Food == 2000 && playerReport.StorageLoss.Horse == 200 && playerReport.StorageLoss.Metal == 700 && playerReport.StorageLoss.Wood == 700 && playerReport.StorageLoss.Stone == 700 &&
            aiDepotChosen && aiGranaryChosen && aiHorseStableChosen && aiPastureChosen && aiWorkshopChosen &&
            strategistPlan == AiCityDevelopmentPlan.Supply && strategistProject == ConstructionProjectType.Granary && basicPlan == AiCityDevelopmentPlan.None &&
            equipmentPlan.IsValid && equipmentPlan.TargetCityId == frontlineCity.Id && equipmentPlan.ProjectType == ConstructionProjectType.Ram &&
            manufacturingResult.Success && manufacturingScheduled && deliveryResult.Success && deliveryScheduled &&
            materialExtractionScheduled && coordinatedProduction &&
            horseCity.Horses == 400 && constrainedBirths == 1,
            "Fixed storage capacity, shared overflow loss, stable-limited horse births, AI facility upgrades, strategist plans, and siege-equipment logistics",
            $"player food/horse={playerCity.Food}/{playerCity.Horses}, raw={playerCity.Metal}/{playerCity.Wood}/{playerCity.Stone}, ai={aiCity.Metal}/{aiCity.Wood}/{aiCity.Stone}, choices=depot:{aiDepotChosen}/granary:{aiGranaryChosen}/stable:{aiHorseStableChosen}/pasture:{aiPastureChosen}/workshop:{aiWorkshopChosen}, plans=strategist:{strategistPlan}/{strategistProject}, equipment:{equipmentPlan.ProjectType}->{equipmentPlan.TargetCityId}/manufacturing:{manufacturingScheduled}/delivery:{deliveryScheduled}/extraction:{materialExtractionScheduled}/coordinated:{coordinatedProduction}, basic:{basicPlan}, births={constrainedBirths}, loss={playerReport?.StorageLoss}");
    }

    private static void RunResourceGatedConstructionTest()
    {
        var city = new CityData { Wood = 34, Metal = 15, Stone = 3 };
        var blocked = ConstructionRules.ApplyProgress(city, ConstructionProjectType.BowWorkshop, 100);
        var defenseGain = ConstructionRules.ApplyDefenseRepair(city, 4);
        city.Wood = 1;
        city.Stone = 3;
        var preventionGain = ConstructionRules.ApplyDisasterPrevention(city, 4);

        Assert(
            blocked.ValuesGained == 0 && blocked.CurrentProgress == 100 && blocked.WaitingForMaterials &&
            city.BowWorkshopLevel == 0 && defenseGain == 1 && preventionGain == 1 &&
            city.Wood >= 0 && city.Metal >= 0 && city.Stone >= 0,
            "Construction holds progress for materials and repairs never overspend",
            $"level={city.BowWorkshopLevel}, progress={blocked.CurrentProgress}, waiting={blocked.WaitingForMaterials}, defenseGain={defenseGain}, preventionGain={preventionGain}, wood/metal/stone={city.Wood}/{city.Metal}/{city.Stone}");
    }

    private static void RunConstructionAndManufacturingScheduleTest()
    {
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "WorkshopCity", 1, 1000, 1000, 1000, new[] { 101, 102 }, Array.Empty<int>());
        city.SiegeWorkshopLevel = 1;
        city.Wood = 100;
        city.Metal = 100;
        city.Stone = 100;
        world.Cities.Add(city);
        world.Officers.Add(TestHelpers.Officer(101, "Builder", 1, intelligence: 80, charm: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Maker", 1, intelligence: 75, charm: 65));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101, 102 }));
        var services = CreateServices(world);

        var build = services.Resolver.ScheduleInternalAffairs(1, city.Id, 101, InternalAffairsJobType.Construction, 1, ConstructionProjectType.BowWorkshop);
        var manufacture = services.Resolver.ScheduleInternalAffairs(1, city.Id, 102, InternalAffairsJobType.Manufacturing, 1, ConstructionProjectType.Ram);
        var constructionScheduled = world.InternalAffairsSchedules.Any(schedule =>
            schedule.JobType == InternalAffairsJobType.Construction &&
            schedule.ConstructionProjectType == ConstructionProjectType.BowWorkshop);
        var manufacturingScheduled = world.InternalAffairsSchedules.Any(schedule =>
            schedule.JobType == InternalAffairsJobType.Manufacturing &&
            schedule.ConstructionProjectType == ConstructionProjectType.Ram);
        var results = services.Turn.ResolvePendingCommands(services.Resolver);
        var repairCity = new CityData { SiegeWorkshopLevel = 2, Stone = 6 };
        var repairGain = ConstructionRules.ApplyDefenseRepair(repairCity, 1);
        var preventionCity = new CityData { SiegeWorkshopLevel = 2, Wood = 3, Stone = 6 };
        var preventionGain = ConstructionRules.ApplyDisasterPrevention(preventionCity, 1);
        var maximumWorkshopCity = new CityData { SiegeWorkshopLevel = 2, Wood = 200, Metal = 200, Stone = 200 };
        var levelUpToMaximum = ConstructionRules.ApplyProgress(maximumWorkshopCity, ConstructionProjectType.SiegeWorkshop, 1000);
        var levelUpPastMaximum = ConstructionRules.ApplyProgress(maximumWorkshopCity, ConstructionProjectType.SiegeWorkshop, 1000);
        var maximumGranaryCity = new CityData { GranaryLevel = 4, Wood = 100, Stone = 100 };
        var levelUpGranaryToMaximum = ConstructionRules.ApplyProgress(maximumGranaryCity, ConstructionProjectType.Granary, 1000);
        var levelUpGranaryPastMaximum = ConstructionRules.ApplyProgress(maximumGranaryCity, ConstructionProjectType.Granary, 1000);
        var maximumBowWorkshopCity = new CityData { Wood = 100, Metal = 100 };
        var levelUpBowWorkshopToMaximum = ConstructionRules.ApplyProgress(maximumBowWorkshopCity, ConstructionProjectType.BowWorkshop, 1000);
        var levelUpBowWorkshopPastMaximum = ConstructionRules.ApplyProgress(maximumBowWorkshopCity, ConstructionProjectType.BowWorkshop, 1000);
        var maximumHorsePastureCity = new CityData { HorsePastureLevel = 4, Wood = 100, Stone = 100 };
        var levelUpHorsePastureToMaximum = ConstructionRules.ApplyProgress(maximumHorsePastureCity, ConstructionProjectType.HorsePasture, 1000);
        var levelUpHorsePasturePastMaximum = ConstructionRules.ApplyProgress(maximumHorsePastureCity, ConstructionProjectType.HorsePasture, 1000);

        Assert(
            build.Success && manufacture.Success && results.Count >= 2 &&
            constructionScheduled && manufacturingScheduled &&
            city.BowWorkshopProgress > 0 && city.RamProgress > city.BowWorkshopProgress &&
            repairGain == 3 && repairCity.Stone == 0 &&
            preventionGain == 3 && preventionCity.Wood == 0 && preventionCity.Stone == 0 &&
            ConstructionRules.GetSiegeWorkshopDisasterPreventionBonus(4) == ConstructionRules.MaximumSiegeWorkshopLevel &&
            levelUpToMaximum.ValuesGained == 1 && levelUpToMaximum.CurrentValue == ConstructionRules.MaximumSiegeWorkshopLevel && levelUpToMaximum.CurrentProgress == 0 &&
            levelUpPastMaximum.ValuesGained == 0 && ConstructionRules.IsAtMaximumLevel(maximumWorkshopCity, ConstructionProjectType.SiegeWorkshop) &&
            levelUpGranaryToMaximum.ValuesGained == 1 && levelUpGranaryToMaximum.CurrentValue == ConstructionRules.MaximumStorageFacilityLevel && levelUpGranaryToMaximum.CurrentProgress == 0 &&
            levelUpGranaryPastMaximum.ValuesGained == 0 && ConstructionRules.IsAtMaximumLevel(maximumGranaryCity, ConstructionProjectType.Granary) &&
            levelUpBowWorkshopToMaximum.ValuesGained == 1 && levelUpBowWorkshopToMaximum.CurrentValue == ConstructionRules.MaximumBowWorkshopLevel && levelUpBowWorkshopPastMaximum.ValuesGained == 0 &&
            levelUpHorsePastureToMaximum.ValuesGained == 1 && levelUpHorsePastureToMaximum.CurrentValue == ConstructionRules.MaximumHorsePastureLevel && levelUpHorsePasturePastMaximum.ValuesGained == 0 &&
            ConstructionRules.IsAtMaximumLevel(maximumBowWorkshopCity, ConstructionProjectType.BowWorkshop) && ConstructionRules.IsAtMaximumLevel(maximumHorsePastureCity, ConstructionProjectType.HorsePasture),
            "Facilities stop at their configured maximum levels",
            $"build={build.Success}, manufacture={manufacture.Success}, scheduled={constructionScheduled}/{manufacturingScheduled}, bow/ramProgress={city.BowWorkshopProgress}/{city.RamProgress}, repair={repairGain}, prevention={preventionGain}, workshop={maximumWorkshopCity.SiegeWorkshopLevel}/{ConstructionRules.MaximumSiegeWorkshopLevel}, granary={maximumGranaryCity.GranaryLevel}/{ConstructionRules.MaximumStorageFacilityLevel}, bow={maximumBowWorkshopCity.BowWorkshopLevel}/{ConstructionRules.MaximumBowWorkshopLevel}, pasture={maximumHorsePastureCity.HorsePastureLevel}/{ConstructionRules.MaximumHorsePastureLevel}, results={results.Count}");
    }

    private static void RunProcessingTest()
    {
        const ConstructionProjectType parts = ConstructionProjectType.Parts;
        RunPartsBatchTest();
        static int MonthlyOutput(bool siege, bool raid)
        {
            var state = TestHelpers.World(month: 2);
            var works = TestHelpers.City(1, "Works", 1, 2000, 1000, 0, [101], []);
            works.SiegeWorkshopLevel = 1;
            works.Wood = works.Metal = 100;
            works.Raided = raid;
            state.Cities.Add(works);
            state.Officers.Add(TestHelpers.Officer(101, "Maker", 1, intelligence: 80, charm: 70));
            state.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, [101]));
            var services = CreateServices(state);
            services.Resolver.ScheduleInternalAffairs(1, 1, 101, InternalAffairsJobType.Manufacturing, 1, parts);
            if (siege) state.ActiveBattleCampaigns.Add(new() { TargetCityId = 1, Stage = CampaignStage.CityBattle });
            services.Resolver.ResolveInternalAffairsSchedules();
            return works.Parts * 5 + works.PartsProgress;
        }
        var normal = MonthlyOutput(false, false);
        Assert(normal > 0 && MonthlyOutput(true, false) == normal / 2 && MonthlyOutput(false, true) == normal * 3 / 4,
            "Siege and raid reduce workshop processing after bonuses", $"normal={normal}");

        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "Works", 1, 2000, 1000, 0, [101], [2]);
        var depot = TestHelpers.City(2, "Depot", 1, 1000, 1000, 0, [], [1]);
        // Isolate the parts transfer from random caravan losses.
        city.Defense = depot.Defense = CaravanRoadRiskRules.DefenseSafetyThreshold;
        city.Loyalty = depot.Loyalty = CaravanRoadRiskRules.LoyaltySafetyThreshold;
        world.Cities.AddRange([city, depot]);
        world.Officers.Add(TestHelpers.Officer(101, "Maker", 1, intelligence: 80, charm: 70));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, [101]));
        var (turn, resolver, _) = CreateServices(world);
        city.Wood = 12;
        city.Metal = 5;
        Assert(!resolver.ScheduleInternalAffairs(1, 1, 101, InternalAffairsJobType.Manufacturing, 1, parts).Success,
            "Parts need a workshop", "schedule");
        city.SiegeWorkshopLevel = 1;
        var batch = ConstructionRules.ApplyProgress(city, parts, 17);
        Assert(batch.ValuesGained == 3 && city.PartsProgress == 2 && city.Parts == 3 && city.Wood == 9 && city.Metal == 2,
            "Workshop processes wood and metal, banking progress", $"parts={city.Parts}");
        var cart = ConstructionRules.ApplyProgress(city, ConstructionProjectType.SupplyCart, 100);
        Assert(cart.MaterialsSpent.Parts == 3 && city.SupplyCartCount == 1 && city.Wood + city.Metal + city.Parts == 0,
            "Cart uses parts and remaining raw materials", $"spent={cart.MaterialsSpent}");
        city.HasMerchant = true;
        CommandResult Trade(MerchantTradeMode mode, int amount) => resolver.Execute(new CommandRequest
        {
            Type = CommandType.Merchant, ActorFactionId = 1, SourceCityId = 1, FoodToSend = amount, MerchantTradeMode = mode
        });
        var buy = Trade(MerchantTradeMode.BuyParts, 4);
        var sell = Trade(MerchantTradeMode.SellParts, 1);
        Assert(buy.Success && sell.Success && city.Parts == 3 && city.Gold == 2000 - city.LastPartsBuyPrice * 4 +
            MarketRules.GetSellUnitPrice(city, MarketProductType.Parts), "Parts trade both ways", $"gold={city.Gold}");
        var move = resolver.Execute(new CommandRequest
        {
            Type = CommandType.Move, ActorFactionId = 1, SourceCityId = 1, TargetCityId = 2, PartsToSend = 2
        });
        turn.ResolvePendingCommands(resolver);
        Assert(move.Success && city.Parts == 1 && depot.Parts == 2, "Move parts alone", $"stock={city.Parts}/{depot.Parts}");
        var activity = EconomyActivity.Capture(city, 2);
        var report = turn.ApplyMonthlyEconomy().PlayerCityEconomyReports.Single(r => r.CityId == 1);
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var columns = EconomyHeader(locale, GameLanguage.English).Split(',')
            .Skip(locale.TForLanguage(GameLanguage.English, "csv.scenario_economy.header").Split(',').Length);
        var values = columns.Zip(activity.Fields(city, 0, true, 0)).ToDictionary(pair => pair.First, pair => pair.Second);
        Assert(values["Parts produced"] is 3 && values["Parts used"] is 3 && values["Parts change"] is 1 &&
            values["Parts scheduled outbound"] is 2 && values["Wood used"] is 12 && values["Metal used"] is 5 &&
            values["Workshop parts bought"] is 4 && values["Workshop parts sold"] is 1 &&
            (int)values["Net trade income"] == city.Gold - 2000 &&
            EconomyActivity.Capture(city, 0) is { Produced: 0, Used: 0, Trades.Length: 0 },
            "Economy CSV retains parts activity across settlement exactly once", $"net={values["Net trade income"]}");
        Assert(report.PartsProduced == 3 && report.PartsUsed == 3 && report.PartsAmount == 1 &&
            report.Trades.Count(t => t.Product == MarketProductType.Parts) == 2 && city.PartsProducedThisMonth + city.PartsUsedThisMonth == 0,
            "Parts activity recorded once alongside trades", $"trades={report.Trades.Count}");
        city.Wood = 38;
        city.Metal = 34;
        city.Stone = 24;
        var blocked = ConstructionRules.ApplyProgress(city, ConstructionProjectType.Catapult, 100);
        Assert(blocked.WaitingForMaterials && city.Parts == 1 && city.Wood == 38 && city.Metal == 34 && city.Stone == 24,
            "Short stone never consumes parts or other inputs", $"spent={blocked.MaterialsSpent}");
        city.Parts = 99;
        ConstructionRules.ApplyProgress(city, parts, 20);
        Assert(city.Parts == 100 && city.Wood == 37 && city.Metal == 33 && city.PartsProgress == 0 &&
            !Trade(MerchantTradeMode.BuyParts, 1).Success, "Workshop and market respect capacity", $"parts={city.Parts}");
        city.Parts = 1;
        city.Metal = 0;
        var empty = ConstructionRules.ApplyProgress(city, parts, 10);
        Assert(empty.WaitingForMaterials && city.Wood == 37 && city.Parts == 1, "Missing metal preserves wood", "processing");
        city.Wood = 28;
        city.Metal = 9;
        var carts = ConstructionRules.ApplyProgress(city, ConstructionProjectType.SupplyCart, 200);
        Assert(carts.ValuesGained == 2 && city.Parts + city.Wood + city.Metal == 0,
            "Batch reverts to raw recipe after using last part", $"spent={carts.MaterialsSpent}");
    }

    private static void RunPartsBatchTest()
    {
        const ConstructionProjectType parts = ConstructionProjectType.Parts;
        const ConstructionProjectType ram = ConstructionProjectType.Ram;
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "Works", 1, 2000, 1000, 0, [101], []);
        city.SiegeWorkshopLevel = 1;
        city.Wood = 45;
        city.Metal = 28;
        city.Parts = 2;
        city.PartsProgress = 4;
        world.Cities.Add(city);
        world.Officers.Add(TestHelpers.Officer(101, "Maker", 1, intelligence: 80, charm: 70));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, [101]));
        var services = CreateServices(world);
        Assert(ConstructionRules.PartsNeededForAssembly(city, ram) == 1 &&
            ConstructionRules.PartsNeededForAssembly(city, ConstructionProjectType.Catapult) == 0,
            "Assembly estimate accounts for existing parts and missing stone", "ram");
        var order = services.Resolver.ScheduleInternalAffairs(1, 1, 101, InternalAffairsJobType.Manufacturing,
            6, parts, investedGold: 100, partsLimit: 1);
        var saved = System.Text.Json.JsonSerializer.Serialize(world.InternalAffairsSchedules.Single());
        world.InternalAffairsSchedules[0] = System.Text.Json.JsonSerializer.Deserialize<InternalAffairsScheduleData>(saved)!;
        services.Resolver.ResolveInternalAffairsSchedules();
        Assert(order.Success && world.InternalAffairsSchedules.Count == 0 && city.Gold == 1900 &&
            city.Parts == 3 && city.Wood == 44 && city.Metal == 27 && city.PartsProgress == 0,
            "A reloaded batch stops after one new part without extra months or banked points",
            $"parts={city.Parts}, gold={city.Gold}");
        var completed = ConstructionRules.ApplyProgress(city, ram, 100);
        Assert(completed.ValuesGained == 1 && city.Wood + city.Metal + city.Parts == 0 &&
            city.PartsProducedThisMonth == 1 && city.PartsUsedThisMonth == 3,
            "One new part and two stocked parts finish a ram", "assembly");
        var waiting = ConstructionRules.ApplyProgress(city, parts, 5);
        city.Wood = city.Metal = 1;
        var resumed = ConstructionRules.ApplyProgress(city, parts, 0);
        Assert(waiting.WaitingForMaterials && resumed.ValuesGained == 1 && city.PartsProgress == 0 &&
            ConstructionRules.ApplyProgress(city, parts, 0).ValuesGained == 0,
            "Restocking completes banked progress exactly once", "parts");

        services.Turn.AdvanceMonth();
        city.Wood = city.Metal = 1;
        var limited = services.Resolver.ScheduleInternalAffairs(1, 1, 101, InternalAffairsJobType.Manufacturing,
            6, parts, investedGold: 100, partsLimit: 2);
        services.Resolver.ResolveInternalAffairsSchedules();
        Assert(limited.Success && world.InternalAffairsSchedules.SingleOrDefault()?.RemainingPartsToProduce == 1 &&
            city.Parts == 2, "Only completed units reduce an order when materials run out", "parts");
        services.Turn.AdvanceMonth();
        city.Wood = city.Metal = 10;
        city.Parts = 0;
        services.Resolver.ResolveInternalAffairsSchedules();
        Assert(city.Parts == 1 && city.Wood == 9 && city.Metal == 9 && city.PartsProgress == 0 &&
            world.InternalAffairsSchedules.Count == 0, "Shipping inventory does not enlarge a batch", "parts");
    }

    private static void RunMonthlyLedgerTest()
    {
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "Ledger", 1, 10000, 5000, 0, [], []);
        city.Commercial = 60;
        city.Population = 100000;
        city.Wood = city.Metal = city.Stone = 100;
        city.SiegeWorkshopLevel = 1;
        world.Cities.Add(city);
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, []));
        var (turn, resolver, _) = CreateServices(world);
        city.HasMerchant = true;
        MarketRules.EnsureMarketInitialized(city);
        const MarketProductType food = MarketProductType.Food;
        var limit = MarketRules.GetPurchaseLimit(city, food);
        CommandResult Trade(MerchantTradeMode mode, int amount) => resolver.Execute(new CommandRequest
        {
            Type = CommandType.Merchant, ActorFactionId = 1, SourceCityId = 1,
            FoodToSend = amount, MerchantTradeMode = mode
        });
        var first = Trade(MerchantTradeMode.SellFood, limit - 1);
        var gold = city.Gold;
        Assert(first.Success && !Trade(MerchantTradeMode.SellFood, 2).Success &&
            city.Gold == gold && city.Food == 5001 - limit && city.PendingMarketTrades.Count == 1,
            "Split sales cannot exceed the posted quota or partially debit stocks", $"limit={limit}");
        Assert(Trade(MerchantTradeMode.BuyFood, 10).Success && Trade(MerchantTradeMode.SellFood, 1).Success &&
            MarketRules.GetMaxSale(city, food) == 0 && MarketRules.GetMaxSale(city, MarketProductType.Wood) > 0,
            "Buying back goods does not restore quota and other products stay available", "market");

        city.ResourceDeposits.Clear();
        city.ResourceDeposits.Add(new CityResourceDepositData
            { Type = StrategicResourceType.Metal, MonthlyYield = 20, RemainingReserve = 100 });
        ResourceRules.ApplyExtraction(city, 0);
        ConstructionRules.ApplyProgress(city, ConstructionProjectType.Parts, 10);
        ConstructionRules.ApplyProgress(city, ConstructionProjectType.SupplyCart, 100);
        ConstructionRules.ApplyDefenseRepair(city, 1);
        city = System.Text.Json.JsonSerializer.Deserialize<CityData>(System.Text.Json.JsonSerializer.Serialize(city))!;
        world.Cities[0] = city;
        Assert(MarketRules.GetRemainingPurchases(city, food) == 0 && !Trade(MerchantTradeMode.SellFood, 1).Success,
            "Reload preserves exhausted merchant quota", "market");
        var report = turn.ApplyMonthlyEconomy().PlayerCityEconomyReports.Single();
        Assert(report.MetalProduced == 20 && report.MetalUsed == 5 && report.MetalDelta == 15 &&
            report.WoodUsed == 13 && report.WoodDelta == -13 && report.StoneUsed == 4 && report.StoneDelta == -4 &&
            report.PartsProduced == 2 && report.PartsUsed == 2 && report.PartsDelta == 0,
            "Monthly ledger reconciles mining, processing, carts and repair after reload",
            $"metal={report.MetalProduced}/{report.MetalUsed}, wood={report.WoodUsed}, stone={report.StoneUsed}");
        Assert(report.FoodUpkeep == 0 && report.TradeDelta(food) == 10 - limit &&
            report.FoodDelta == city.Food - 5000 && report.GoldDelta == city.Gold - 10000 &&
            MarketRules.GetRemainingPurchases(city, food) == limit,
            "Population does not draw official grain and settlement renews quota", $"food={report.FoodDelta}");
        city.Food = 3;
        city.InfantryTroops = 400;
        var next = turn.ApplyMonthlyEconomy().PlayerCityEconomyReports.Single();
        Assert(next.MetalProduced == 0 && next.MetalUsed == 0 && next.Trades.Count == 0 &&
            next.FoodUpkeep == 3 && next.FoodShortage == 7,
            "Fresh month counts only issued grain and separates shortage", $"issued={next.FoodUpkeep}");
        ResourceRules.ApplyExtraction(city, 0);
        city.OwnerFactionId = 2;
        Assert(city.CurrentEconomyMonth.Metal == city.Metal && city.CurrentEconomyMonth.MetalProduced == 0,
            "Ownership changes reset production history", "ledger");
    }

    private static void RunMarketMonthlySnapshotAndTradeTest()
    {
        RunMonthlyLedgerTest();
        var city = TestHelpers.City(1, "MarketCity", 1, 2000, 1000, 0, Array.Empty<int>(), Array.Empty<int>());
        city.HasMerchant = true;
        MarketRules.EnsureMarketInitialized(city, 5);
        var expensivePrice = MarketRules.GetBuyUnitPrice(city, MarketProductType.Food);
        MarketRules.RefreshMonthlyMarket(city);
        var refreshedPrice = MarketRules.GetBuyUnitPrice(city, MarketProductType.Food);

        var world = TestHelpers.World();
        world.Cities.Add(city);
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        var (turn, resolver, _) = CreateServices(world);
        var buy = resolver.Execute(new CommandRequest
        {
            Type = CommandType.Merchant,
            ActorFactionId = 1,
            SourceCityId = city.Id,
            FoodToSend = 100,
            MerchantTradeMode = MerchantTradeMode.BuyFood
        });
        var sell = resolver.Execute(new CommandRequest
        {
            Type = CommandType.Merchant,
            ActorFactionId = 1,
            SourceCityId = city.Id,
            FoodToSend = 100,
            MerchantTradeMode = MerchantTradeMode.SellFood
        });

        Assert(
            city.PreviousFoodBuyPrice == expensivePrice && refreshedPrice < expensivePrice &&
            buy.Success && sell.Success && city.Food == 1000 && city.Gold > 0,
            "Monthly market snapshot and buy/sell use the shared market rules",
            $"previous/current={city.PreviousFoodBuyPrice}/{refreshedPrice}, buy={buy.Success}, sell={sell.Success}, food={city.Food}, gold={city.Gold}");

        var failed = resolver.Execute(new CommandRequest
        {
            Type = CommandType.Merchant, ActorFactionId = 1, SourceCityId = city.Id,
            FoodToSend = 5000, MerchantTradeMode = MerchantTradeMode.BuyFood
        });
        Assert(!failed.Success && city.PendingMarketTrades.Count == 2, "Failed purchase has no ledger entry", "over capacity");
        var ledger = System.Text.Json.JsonSerializer.Deserialize<CityData>(
            System.Text.Json.JsonSerializer.Serialize(city))!;
        Assert(ledger.PendingMarketTrades.Count == 2 &&
            ledger.PendingMarketTrades[0] is { Sold: false, Quantity: 100 } &&
            ledger.PendingMarketTrades[1] is { Sold: true, Quantity: 100 } &&
            ledger.PendingMarketTrades[1].Gold - ledger.PendingMarketTrades[0].Gold == city.Gold - 2000,
            "Buy and sale survive serialization and reconcile gold", $"gold={city.Gold}");
        var fullStock = city.MerchantFoodStock;
        city.MerchantFoodStock = 100;
        world.Month = 4;
        var campaign = new ActiveBattleCampaignData { TargetCityId = city.Id, Stage = CampaignStage.SiegePreparation };
        world.ActiveBattleCampaigns.Add(campaign);
        var income = (int)((30 + city.Commercial * 2.0f) * (0.8f + city.Loyalty / 200.0f)) * 12;
        city.ResourceDeposits.Clear();
        var mine = new CityResourceDepositData { Type = StrategicResourceType.Metal, MonthlyYield = 30, RemainingReserve = 100 };
        city.ResourceDeposits.Add(mine);
        var extraction = ResourceRules.ApplyExtraction(city, 2, CityDisruption.Get(world, city).Percent);
        Assert(extraction.Amount == 16 && mine.RemainingReserve == 84,
            "Siege reduces extraction without wasting deposits", $"output={extraction.Amount}");
        var result = turn.ApplyMonthlyEconomy();
        var report = result.PlayerCityEconomyReports.Single();
        Assert(report.MetalProduced == 16 && report.MetalDelta == 16 &&
            report.Trades.Count == 2 && report.Quotes.Count == 6 &&
            report.Quotes.Single(q => q.Product == MarketProductType.Food) is var quote &&
            quote.Previous == refreshedPrice && quote.Current == MarketRules.GetBuyUnitPrice(city, MarketProductType.Food) &&
            report.Disruption.Percent == 50 && city.MerchantFoodStock == 100 + (fullStock - 100) / 2 &&
            result.AnnualGoldCollected == income / 2,
            "Siege halves income and replenishment, retains stock and reports quotes", $"stock={city.MerchantFoodStock}");
        campaign.Stage = CampaignStage.Resolved;
        city.Raided = true;
        city.MerchantFoodStock = 0;
        world.Month = 5;
        var raid = turn.ApplyMonthlyEconomy().PlayerCityEconomyReports.Single();
        Assert(raid.Disruption.Percent == 75 && raid.Trades.Count == 0 && city.MerchantFoodStock == fullStock * 75 / 100,
            "Raid reduces one replenishment and trades do not repeat", $"stock={city.MerchantFoodStock}");
        var enemy = TestHelpers.City(2, "Enemy", 2, 500, 500, 100, Array.Empty<int>(), new[] { 1 });
        world.Cities.Add(enemy);
        city.ConnectedCityIds.Add(2);
        city.HorsePastureLevel = city.SiegeWorkshopLevel = city.BowWorkshopLevel = 3;
        city.Food = city.Metal = city.Wood = city.Horses = city.Stone = 0;
        enemy.Defense = 10;
        int Threat() => DiplomacyScoreRules.CalculateThreatScore(world, 1, 2, viewer: 1);
        var blind = Threat();
        var project = AiConstructionRules.ChooseConstructionProjectType(world, city);
        enemy.Defense = 99;
        enemy.InfantryTroops = 9000;
        Assert(blind == Threat() && project == AiConstructionRules.ChooseConstructionProjectType(world, city),
            "Hidden defenses and troops cannot affect military or diplomatic planning", $"project={project}");
        world.UpsertCityIntel(1, 2, 2);
        Assert(Threat() > blind && AiConstructionRules.ChooseConstructionProjectType(world, city) == ConstructionProjectType.Ram,
            "Reconnaissance reveals the threat and need for a ram", $"threat={Threat()}");
    }

    private static void RunMonthlyAdvisorRetrospectiveTest()
    {
        var month = new MonthlyEconomyResult();
        month.PlayerCityEvents.Add(new MonthlyCityEvent { CityId = 2, PopulationDelta = -1 });
        month.PlayerCityEvents.Add(new MonthlyCityEvent { CityId = 3, FoodDelta = 100 });
        var order = new[] {
            new MonthlyCityEconomyReport { CityId = 3 },
            new MonthlyCityEconomyReport { CityId = 2 },
            new MonthlyCityEconomyReport { CityId = 4, Disruption = new CityDisruption(false, true) },
            new MonthlyCityEconomyReport { CityId = 1, FoodShortage = 5 },
            new MonthlyCityEconomyReport { CityId = 5 },
            new MonthlyCityEconomyReport { CityId = 6, StorageLoss = new MarketStorageLoss(0, 0, 0, 0, 0, 3) }
        }.OrderBy(r => HudController.GetMonthlyPriority(r, month, r.CityId == 5)).Select(r => r.CityId).ToArray();
        Assert(order.SequenceEqual(new[] { 1, 4, 2, 6, 5, 3 }), "Monthly report prioritizes shortage, raids, losses and storage", string.Join(",", order));
        var quote = new MarketQuote(MarketProductType.Food, 10, 11, "");
        Assert(HudController.HasPriceChange(quote) && HudController.HasPriceChange(quote with { Current = 9 }) &&
            !HudController.HasPriceChange(quote with { Previous = 0 }) && !HudController.HasPriceChange(quote with { Previous = 11 }),
            "Monthly summary excludes first and unchanged quotes", "buy prices");
        MonthlyAdvisorRetrospectiveSummary? Select(MonthlyCityEconomyReport report, MonthlyCityEvent? cityEvent = null)
        {
            var result = new MonthlyEconomyResult();
            result.PlayerCityEconomyReports.Add(report);
            if (cityEvent != null)
            {
                result.PlayerCityEvents.Add(cityEvent);
            }
            return MonthlyAdvisorRetrospectiveRules.SelectPriority(result);
        }

        var storage = Select(new MonthlyCityEconomyReport { CityId = 1, FoodCapacity = 100, FoodAmount = 90, StorageLoss = new MarketStorageLoss(10, 0, 0, 0, 0) });
        var cityEvent = Select(new MonthlyCityEconomyReport { CityId = 2, FoodCapacity = 100, FoodAmount = 90 }, new MonthlyCityEvent { CityId = 2, FoodDelta = -10 });
        var food = Select(new MonthlyCityEconomyReport { CityId = 3, FoodCapacity = 100, FoodAmount = 20, FoodDelta = -10, FoodUpkeep = 5 });
        var resource = Select(new MonthlyCityEconomyReport { CityId = 4, FoodCapacity = 100, FoodAmount = 90, MetalDelta = 25 });
        var stable = Select(new MonthlyCityEconomyReport { CityId = 5, FoodCapacity = 100, FoodAmount = 90 });

        Assert(
            storage?.Focus == MonthlyAdvisorRetrospectiveFocus.StorageLoss &&
            cityEvent?.Focus == MonthlyAdvisorRetrospectiveFocus.CityEvent &&
            food?.Focus == MonthlyAdvisorRetrospectiveFocus.FoodPressure &&
            resource?.Focus == MonthlyAdvisorRetrospectiveFocus.ResourceOpportunity &&
            stable?.Focus == MonthlyAdvisorRetrospectiveFocus.Stable,
            "Monthly advisor retrospective prioritizes the most actionable causal outcome",
            $"storage={storage?.Focus}, event={cityEvent?.Focus}, food={food?.Focus}, resource={resource?.Focus}, stable={stable?.Focus}");
    }

    private static void RunMonthlyAdvisorSpeakerSelectionTest()
    {
        var world = TestHelpers.World();
        var ruler = TestHelpers.Officer(101, "Ruler", 1, intelligence: 70);
        var chief = TestHelpers.Officer(102, "Chief", 1, intelligence: 80);
        var strategist = TestHelpers.Officer(103, "Strategist", 1, intelligence: 85);
        strategist.Appointments.Add(OfficerAppointmentRules.Strategist);
        var substitute = TestHelpers.Officer(104, "Substitute", 1, intelligence: 90);
        ruler.Politics = 70;
        chief.Politics = 70;
        strategist.Politics = 75;
        substitute.Politics = 80;
        world.Officers.AddRange(new[] { ruler, chief, strategist, substitute });
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, ruler.Id, new[] { ruler.Id, chief.Id, strategist.Id, substitute.Id }));
        var faction = world.GetFaction(1)!;
        faction.ChiefStrategistOfficerId = chief.Id;

        var chiefSelection = MonthlyAdvisorSpeakerRules.Select(world, faction.Id);
        faction.ChiefStrategistOfficerId = 0;
        var strategistSelection = MonthlyAdvisorSpeakerRules.Select(world, faction.Id);
        strategist.Appointments.Clear();
        var officerSelection = MonthlyAdvisorSpeakerRules.Select(world, faction.Id);

        Assert(
            chiefSelection.OfficerId == chief.Id && chiefSelection.Role == MonthlyAdvisorSpeakerRole.ChiefStrategist &&
            strategistSelection.OfficerId == strategist.Id && strategistSelection.Role == MonthlyAdvisorSpeakerRole.Strategist &&
            officerSelection.OfficerId == substitute.Id && officerSelection.Role == MonthlyAdvisorSpeakerRole.Officer,
            "Monthly advisor speaker labels chief strategist, strategist, and suitable officer correctly",
            $"chief={chiefSelection.OfficerId}/{chiefSelection.Role}, strategist={strategistSelection.OfficerId}/{strategistSelection.Role}, officer={officerSelection.OfficerId}/{officerSelection.Role}");
    }

    private static void RunMonthlyCityEventsTest()
    {
        foreach (var eventType in Enum.GetValues<MonthlyCityEventType>())
        {
            var seed = FindSeedForMonthlyCityEvent(eventType);
            Assert(seed > 0, $"Monthly city event seed found for {eventType}", $"seed={seed}");
            if (seed <= 0)
            {
                continue;
            }

            var world = CreateMonthlyEventTestWorldForEventType(eventType, seed, disasterPrevention: 0);
            var services = CreateServices(world);

            var result = services.Turn.ApplyMonthlyEconomy();
            var cityEvent = result.PlayerCityEvents.SingleOrDefault();
            Assert(cityEvent != null, $"Monthly city event resolves for {eventType}", $"count={result.PlayerCityEvents.Count}");
            Assert(cityEvent != null && cityEvent.EventType == eventType, $"Monthly city event type matches {eventType}", cityEvent == null ? "event=null" : $"type={cityEvent.EventType}");
            if (cityEvent == null)
            {
                continue;
            }

            switch (eventType)
            {
                case MonthlyCityEventType.Flooding:
                    Assert(cityEvent.FoodDelta < 0 && cityEvent.FarmDelta < 0 && cityEvent.PopulationDelta < 0 && cityEvent.TroopDelta < 0, "Flooding lowers food farm population and troops", $"food={cityEvent.FoodDelta}, farm={cityEvent.FarmDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
                case MonthlyCityEventType.Drought:
                    Assert(cityEvent.FoodDelta < 0 && cityEvent.FarmDelta < 0 && cityEvent.PopulationDelta < 0 && cityEvent.TroopDelta < 0, "Drought lowers food farm population and troops", $"food={cityEvent.FoodDelta}, farm={cityEvent.FarmDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
                case MonthlyCityEventType.Earthquake:
                    Assert(cityEvent.GoldDelta < 0 && cityEvent.DefenseDelta < 0 && cityEvent.PopulationDelta < 0 && cityEvent.TroopDelta < 0, "Earthquake lowers gold defense population and troops", $"gold={cityEvent.GoldDelta}, defense={cityEvent.DefenseDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
                case MonthlyCityEventType.InsectDisaster:
                    Assert(cityEvent.FoodDelta < 0 && cityEvent.FarmDelta < 0, "Insect disaster lowers food and farm", $"food={cityEvent.FoodDelta}, farm={cityEvent.FarmDelta}");
                    break;
                case MonthlyCityEventType.Plague:
                    Assert(cityEvent.FoodDelta < 0 && cityEvent.LoyaltyDelta < 0 && cityEvent.PopulationDelta < 0 && cityEvent.TroopDelta < 0, "Plague lowers food loyalty population and troops", $"food={cityEvent.FoodDelta}, loyalty={cityEvent.LoyaltyDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
                case MonthlyCityEventType.Rebellion:
                    Assert(cityEvent.GoldDelta < 0 && cityEvent.LoyaltyDelta < 0, "Rebellion lowers gold and loyalty", $"gold={cityEvent.GoldDelta}, loyalty={cityEvent.LoyaltyDelta}");
                    break;
                case MonthlyCityEventType.Bandit:
                    Assert(cityEvent.GoldDelta < 0 && cityEvent.FoodDelta < 0, "Bandit lowers gold and food", $"gold={cityEvent.GoldDelta}, food={cityEvent.FoodDelta}");
                    break;
                case MonthlyCityEventType.Snow:
                    Assert(cityEvent.FoodDelta < 0 && cityEvent.DefenseDelta < 0 && cityEvent.PopulationDelta < 0 && cityEvent.TroopDelta < 0, "Snow lowers food defense population and troops", $"food={cityEvent.FoodDelta}, defense={cityEvent.DefenseDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
                case MonthlyCityEventType.Typhoon:
                    Assert(cityEvent.FoodDelta < 0 && cityEvent.FarmDelta < 0 && cityEvent.DefenseDelta < 0 && cityEvent.PopulationDelta < 0 && cityEvent.TroopDelta < 0, "Typhoon lowers food farm defense population and troops", $"food={cityEvent.FoodDelta}, farm={cityEvent.FarmDelta}, defense={cityEvent.DefenseDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
                case MonthlyCityEventType.BumperHarvest:
                    Assert(cityEvent.FoodDelta > 0 && cityEvent.LoyaltyDelta > 0 && cityEvent.PopulationDelta == 0 && cityEvent.TroopDelta == 0, "Bumper harvest raises food and loyalty only", $"food={cityEvent.FoodDelta}, loyalty={cityEvent.LoyaltyDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
                case MonthlyCityEventType.Fire:
                    Assert(cityEvent.GoldDelta < 0 && cityEvent.DefenseDelta < 0 && cityEvent.PopulationDelta < 0 && cityEvent.TroopDelta < 0, "Fire lowers gold defense population and troops", $"gold={cityEvent.GoldDelta}, defense={cityEvent.DefenseDelta}, population={cityEvent.PopulationDelta}, troops={cityEvent.TroopDelta}");
                    break;
            }
        }
    }

    private static void RunMonthlyCityEventSeasonRulesTest()
    {
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Flooding, 5), "Flooding blocked outside rainy season", "month=5");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Flooding, 6), "Flooding allowed in rainy season", "month=6");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Fire, 8), "Fire blocked outside dry season", "month=8");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Fire, 11), "Fire allowed in dry season", "month=11");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.BumperHarvest, 7), "Bumper harvest blocked before harvest season", "month=7");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.BumperHarvest, 9), "Bumper harvest allowed in harvest season", "month=9");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.InsectDisaster, 8), "Insect disaster blocked outside insect season", "month=8");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.InsectDisaster, 5), "Insect disaster allowed in insect season", "month=5");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Drought, 9), "Drought blocked outside drought season", "month=9");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Drought, 6), "Drought allowed in drought season", "month=6");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Plague, 10), "Plague blocked outside plague season", "month=10");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Plague, 12), "Plague allowed in plague season", "month=12");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Snow, 11), "Snow blocked outside snow season", "month=11");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Snow, 12), "Snow allowed in snow season", "month=12");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Typhoon, 8), "Typhoon blocked outside typhoon season", "month=8");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Typhoon, 10), "Typhoon allowed in typhoon season", "month=10");
    }

    private static void RunMonthlyCityEventPreventionSeverityTest()
    {
        var month = 6;
        var seed = FindComparableMonthlyCityEventSeed(MonthlyCityEventType.Flooding, month, lowPrevention: 0, highPrevention: 60);
        Assert(seed > 0, "Monthly city event prevention seed found", $"seed={seed}");
        if (seed <= 0)
        {
            return;
        }

        var lowPrevention = CreateMonthlyEventTestWorld(month, seed, disasterPrevention: 0);
        var highPrevention = CreateMonthlyEventTestWorld(month, seed, disasterPrevention: 60);

        var lowServices = CreateServices(lowPrevention);
        var highServices = CreateServices(highPrevention);
        var lowEvent = lowServices.Turn.ApplyMonthlyEconomy().PlayerCityEvents.SingleOrDefault();
        var highEvent = highServices.Turn.ApplyMonthlyEconomy().PlayerCityEvents.SingleOrDefault();

        Assert(lowEvent != null && highEvent != null, "Monthly city event prevention produced comparable events", $"low={(lowEvent != null ? lowEvent.EventType : null)}, high={(highEvent != null ? highEvent.EventType : null)}");
        Assert(lowEvent != null && highEvent != null && lowEvent.EventType == highEvent.EventType, "Monthly city event prevention keeps event type stable", $"low={(lowEvent != null ? lowEvent.EventType : null)}, high={(highEvent != null ? highEvent.EventType : null)}");
        if (lowEvent == null || highEvent == null)
        {
            return;
        }

        var lowDamage = System.Math.Abs(lowEvent.FoodDelta) + System.Math.Abs(lowEvent.GoldDelta) + System.Math.Abs(lowEvent.FarmDelta) + System.Math.Abs(lowEvent.DefenseDelta) + System.Math.Abs(lowEvent.LoyaltyDelta);
        var highDamage = System.Math.Abs(highEvent.FoodDelta) + System.Math.Abs(highEvent.GoldDelta) + System.Math.Abs(highEvent.FarmDelta) + System.Math.Abs(highEvent.DefenseDelta) + System.Math.Abs(highEvent.LoyaltyDelta);
        Assert(highDamage < lowDamage, "Monthly city event prevention reduces damage", $"low={lowDamage}, high={highDamage}");
    }

    private static void RunMonthlyCityEventConditionRulesTest()
    {
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Rebellion, 6, loyalty: 70), "Rebellion blocked when loyalty is not low", "loyalty=70");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Rebellion, 6, loyalty: 40), "Rebellion allowed when loyalty is low", "loyalty=40");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Bandit, 6, loyalty: 80, defense: 20), "Bandit blocked when loyalty is not low", "loyalty=80, defense=20");
        Assert(!CanMonthlyCityEventOccur(MonthlyCityEventType.Bandit, 6, loyalty: 40, defense: 70), "Bandit blocked when defense is not low", "loyalty=40, defense=70");
        Assert(CanMonthlyCityEventOccur(MonthlyCityEventType.Bandit, 6, loyalty: 40, defense: 20), "Bandit allowed when loyalty and defense are both low", "loyalty=40, defense=20");
    }

    private static void RunMonthlyCityEventAllCitiesRecordedTest()
    {
        var seed = FindSeedForSpecificCityMonthlyEvent(MonthlyCityEventType.Earthquake, month: 4, cityId: 2);
        Assert(seed > 0, "Monthly all-city event seed found", $"seed={seed}");
        if (seed <= 0)
        {
            return;
        }

        var world = TestHelpers.World(month: 4);
        world.RandomSeed = seed;
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 1000, 1000, 0, new[] { 101 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "NeutralCity", 0, 1000, 1000, 0, Array.Empty<int>(), Array.Empty<int>()));
        world.GetCity(1)!.Farm = 80;
        world.GetCity(1)!.Defense = 70;
        world.GetCity(1)!.Loyalty = 85;
        world.GetCity(1)!.DisasterPrevention = 120;
        world.GetCity(2)!.Farm = 80;
        world.GetCity(2)!.Defense = 70;
        world.GetCity(2)!.Loyalty = 85;
        world.Officers.Add(TestHelpers.Officer(101, "P1", 1));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        var services = CreateServices(world);

        var result = services.Turn.ApplyMonthlyEconomy();

        Assert(result.AllCityEvents.Count >= result.PlayerCityEvents.Count, "Monthly all-city events include player subset", $"all={result.AllCityEvents.Count}, player={result.PlayerCityEvents.Count}");
        Assert(result.AllCityEvents.Any(item => item.CityId == 2), "Monthly all-city events include neutral city", $"neutralCount={result.AllCityEvents.Count(item => item.CityId == 2)}");
    }

    private static void RunUpkeepShortageTest()
    {
        var world = TestHelpers.World(month: 5);
        world.RandomSeed = 999;
        world.Cities.Add(TestHelpers.City(2, "AiShortageCity", 2, 1000, 10, 2000, new[] { 201 }, Array.Empty<int>()));
        world.GetCity(2)!.DisasterPrevention = 120;
        world.Officers.Add(TestHelpers.Officer(201, "A1", 2));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 0, Array.Empty<int>()));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 201, new[] { 201 }));
        var services = CreateServices(world);

        // Monthly disasters are applied after upkeep. Check the exact shortage penalty independently.
        var settlement = services.Turn.ApplyMonthlyEconomy();
        var city = world.GetCity(2)!;
        var incident = settlement.AllCityEvents.SingleOrDefault(e => e.CityId == city.Id);
        Assert(city.Food == 0, "AI upkeep shortage food clamp", $"food={city.Food}");
        Assert(city.Troops - (incident?.TroopDelta ?? 0) == 1920, "AI upkeep shortage desertion",
            $"troops={city.Troops}, event={incident?.TroopDelta}");
        Assert(city.Loyalty - (incident?.LoyaltyDelta ?? 0) == 78, "AI upkeep shortage loyalty penalty",
            $"loyalty={city.Loyalty}, event={incident?.LoyaltyDelta}");
    }

    private static void RunInternalAffairsScheduleTest()
    {
        RunConstructionPreviewTest();
        var world = TestHelpers.World(month: 2);
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 1000, 1000, 1000, new[] { 101 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "P1", 1, intelligence: 80, charm: 70));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        var services = CreateServices(world);

        var scheduled = services.Resolver.ScheduleInternalAffairs(1, 1, 101, InternalAffairsJobType.Farm, 2);
        int gain = CommandResolver.MonthlyDomesticGains(world, world.GetOfficer(101)!, InternalAffairsJobType.Farm,
            world.InternalAffairsSchedules.Single().InvestedGold).Primary;
        var firstResolve = services.Turn.ResolvePendingCommands(services.Resolver);
        var city = world.GetCity(1)!;
        var remaining = world.InternalAffairsSchedules.FirstOrDefault()?.RemainingMonths ?? -1;
        var terminated = services.Resolver.TerminateInternalAffairsSchedule(1, world.InternalAffairsSchedules.First().Id);

        Assert(scheduled.Success, "Internal affairs scheduling", $"success={scheduled.Success}");
        Assert(city.Farm > 50, "Internal affairs monthly effect", $"farm={city.Farm}");
        Assert(city.Farm == 50 + gain, "Domestic forecast equals first settlement", $"farm={city.Farm}");
        Assert(firstResolve.Any(result => result.Success), "Internal affairs month-end result", $"results={firstResolve.Count}");
        Assert(remaining == 1, "Internal affairs remaining month", $"remaining={remaining}");
        Assert(terminated.Success && world.InternalAffairsSchedules.First().State == InternalAffairsScheduleState.Terminated, "Internal affairs termination", $"state={world.InternalAffairsSchedules.First().State}");
    }

    private static void RunConstructionPreviewTest()
    {
        var world = TestHelpers.World(month: 2);
        var city = TestHelpers.City(1, "Bow", 1, 1200, 1000, 1000, new[] { 101 }, Array.Empty<int>());
        city.Wood = 35;
        city.Metal = 15;
        world.Cities.Add(city);
        var officer = TestHelpers.Officer(101, "Builder", 1);
        world.Officers.Add(officer);
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        var services = CreateServices(world);
        const ConstructionProjectType bow = ConstructionProjectType.BowWorkshop;
        const InternalAffairsJobType build = InternalAffairsJobType.Construction;
        var result = services.Resolver.ScheduleInternalAffairs(1, 1, 101, build, 3, bow, 100);
        var plan = world.InternalAffairsSchedules.Single();
        var monthly = InternalAffairsPlanningRules.GetInternalAffairsMonthlyGoldCost(plan);
        var points = CommandResolver.MonthlyConstructionPoints(world, officer, plan);
        Assert(result.Success && monthly * plan.TotalMonths == 300 && city.Gold == 1200 && city.Wood == 35 && city.Metal == 15,
            "Budget is scheduled, not paid upfront", "100 x 3");
        Assert(CommandResolver.HasActiveInternalAffairsJob(world, 1, build, bow) &&
            !CommandResolver.HasActiveInternalAffairsJob(world, 1, build, ConstructionProjectType.Market),
            "Duplicate check distinguishes projects", "bow only");
        services.Resolver.ResolveInternalAffairsSchedules();
        Assert(city.BowWorkshopProgress == points && city.Gold == 1100 && city.Wood == 35 && city.Metal == 15,
            "Monthly progress and cost match preview", $"points={points}");
        var cost = StorageConditionRules.Cost(city, bow);
        ConstructionRules.ApplyProgress(city, bow, ConstructionRules.GetRequiredPointsForNextLevel(0) - points);
        Assert(city.BowWorkshopLevel == 1 && city.Wood == 35 - cost.Wood && city.Metal == 15 - cost.Metal,
            "Completion uses preview materials", $"wood={cost.Wood} metal={cost.Metal}");
    }

    private static void RunCivilReliefTest()
    {
        var world = TestHelpers.World(month: 2);
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 1000, 1000, 1000, new[] { 101 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "P1", 1));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        var services = CreateServices(world);

        var result = services.Resolver.ExecuteCivilRelief(1, 1, 101, 100, 1000);
        var resolved = services.Turn.ResolvePendingCommands(services.Resolver);
        var city = world.GetCity(1)!;

        Assert(result.Success, "Civil relief resolves", $"success={result.Success}");
        Assert(resolved.Count == 1 && resolved[0].Success, "Civil relief month-end resolves", $"count={resolved.Count}");
        Assert(city.Gold == 900 && city.Food == 0, "Civil relief resource cost", $"gold={city.Gold}, food={city.Food}");
        Assert(city.Loyalty == 100, "Civil relief loyalty gain", $"loyalty={city.Loyalty}");
    }

    private static void RunCivilInvestigationTest()
    {
        var world = TestHelpers.World(month: 2);
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 1000, 1000, 1000, new[] { 101 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "P1", 1));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        var services = CreateServices(world);
        var city = world.GetCity(1)!;
        var beforeGold = city.Gold;
        var beforeFood = city.Food;
        var beforeFarm = city.Farm;
        var beforeLoyalty = city.Loyalty;

        var result = services.Resolver.Execute(new CommandRequest
        {
            Type = CommandType.Search,
            ActorFactionId = 1,
            SourceCityId = 1,
            OfficerIds = new List<int> { 101 }
        });
        var resolved = services.Turn.ResolvePendingCommands(services.Resolver);
        var stable = city.Gold >= beforeGold && city.Food >= beforeFood && city.Farm >= beforeFarm && city.Loyalty >= beforeLoyalty;

        Assert(result.Success, "Civil investigation resolves", $"success={result.Success}");
        Assert(resolved.Count == 1 && resolved[0].Success, "Civil investigation month-end resolves", $"count={resolved.Count}");
        Assert(stable, "Civil investigation keeps city state valid", $"gold={city.Gold}, food={city.Food}, farm={city.Farm}, loyalty={city.Loyalty}");
    }

    private static void RunMultiMonthSoakTest()
    {
        var world = TestHelpers.World(year: 200, month: 1);
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 1200, 1600, 1800, new[] { 101 }, new[] { 2 }));
        world.Cities.Add(TestHelpers.City(2, "AiFrontier", 2, 1400, 1800, 2600, new[] { 201 }, new[] { 1, 3 }));
        world.Cities.Add(TestHelpers.City(3, "AiRear", 2, 1300, 1700, 1500, new[] { 202 }, new[] { 2 }));
        world.Officers.Add(TestHelpers.Officer(101, "P1", 1));
        world.Officers.Add(TestHelpers.Officer(201, "A1", 2, 82, 70, 68, 80));
        world.Officers.Add(TestHelpers.Officer(202, "A2", 3, 68, 76, 74, 66));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101 }));
        world.Factions.Add(TestHelpers.Faction(2, "AI", false, 201, new[] { 201, 202 }));
        var services = CreateServices(world);

        var ok = true;
        string detail = "12 months stable";

        try
        {
            // This is a stability test, not a strategy-quality test: state must stay internally valid for 12 months.
            for (var monthIndex = 0; monthIndex < 12; monthIndex++)
            {
                var aiCityIds = world.Cities
                    .Where(city => city.OwnerFactionId == 2)
                    .Select(city => city.Id)
                    .ToList();

                foreach (var cityId in aiCityIds)
                {
                    _ = services.Ai.RunSingleCityDecision(2, cityId);
                }

                _ = services.Turn.ResolvePendingCommands(services.Resolver);
                services.Turn.AdvanceMonth();
                _ = services.Turn.ApplyMonthlyEconomy();

                if (world.PendingCommands.Count != 0)
                {
                    ok = false;
                    detail = $"pendingCommands={world.PendingCommands.Count}";
                    break;
                }

                foreach (var city in world.Cities)
                {
                    if (city.Gold < 0 || city.Food < 0 || city.Troops < 0)
                    {
                        ok = false;
                        detail = $"negative resource in city {city.Id}";
                        break;
                    }
                }

                if (!ok)
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            ok = false;
            detail = ex.GetType().Name;
        }

        Assert(ok, "AI multi-month soak", detail);
    }
}
