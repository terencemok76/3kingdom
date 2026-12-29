using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static WorldState BalanceWorld(string data, LocalizationService locale, string side, int seed, int story = 1)
    {
        var scenario = Path.Combine(data, "scenarios");
        var w = WorldRepository.LoadScenarioFiles(Path.Combine(scenario, $"story{story}_scenario.json"),
            Path.Combine(data, "person", "officer_data.json"), Path.Combine(scenario, "map_locations.json"),
            Path.Combine(scenario, "map_roads.json"), locale, CampaignMode.Historical);
        w.RandomSeed = seed;
        w.StorySeed = seed;
        w.InteractiveBattlesEnabled = false;
        bool custom = !int.TryParse(side, out int id);
        if (custom)
        {
            var pool = w.Officers.Where(o => o.DisplacedRulerFactionId == 0 && FreeOfficerMovement.IsFreeOfficer(w, o))
                .Select(o => o.Id).Order().ToArray();
            new Random(seed).Shuffle(pool);
            var start = new CustomRulerStart("青川", false, 30, true, 8, 70, 70, 70, 70, 70, 70,
                pool.Take(4).ToArray(), 500, []);
            if (start.Apply(w) is { } error) throw new InvalidOperationException(error);
            id = w.Factions.Single(f => f.IsPlayer).Id;
        }
        foreach (var f in w.Factions) f.IsPlayer = f.Id == id;
        OpeningDeployment.ResolveAi(w);
        return w;
    }

    private static void RunMissionBalance(int samples, bool relief)
    {
        if (samples < 1) throw new ArgumentOutOfRangeException(nameof(samples));
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var folder = Directory.CreateDirectory(Path.Combine(data, "..", "tmpbuild", "mission-ae-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
        Console.WriteLine(folder.FullName);
        using var months = new StreamWriter(Path.Combine(folder.FullName, "months.csv"));
        using var tasks = new StreamWriter(Path.Combine(folder.FullName, "missions.csv"));
        months.WriteLine("seed,side,mode,step,ruler,manual,other,holdings,seat,owner,loyalty,food,streak,status,reliefGold,reports");
        tasks.WriteLine("seed,side,mode,id,issued,ended,status,city,assigned,original,transfers,baseline,goal,current,deadline,paid,score,prestige,recipient");
        string[] sides = Enumerable.Range(1, 10).Select(i => i.ToString()).Concat(Enum.GetNames<RulerStance>()).ToArray();
        string[] modes = relief ? ["early", "relief"] : ["control", "early", "relay"];
        for (int i = 0; i < samples; i++)
        foreach (string side in sides)
        {
            int seed = 16101 + i;
            foreach (string mode in modes) Run(seed, side, mode);
            months.Flush();
            tasks.Flush();
            Console.WriteLine($"AE {seed} {side} OK");
        }
        Console.WriteLine($"MISSION BALANCE PASS {samples * sides.Length * modes.Length} runs");

        void Run(int seed, string side, string mode)
        {
            string prefix = $"{seed},{side},{mode},";
            var w = BalanceWorld(data, locale, side, seed);
            var player = w.Factions.Single(f => f.IsPlayer);
            int id = player.Id;
            bool custom = !int.TryParse(side, out _);
            var (turn, resolver, ai) = CreateServices(w);
            QuestRules.Prepare(w);
            var issued = new Dictionary<string, (int Step, int City, int Goal, int Baseline, int Deadline, int Report, int Reward)>();
            var ended = new Dictionary<string, (int Step, QuestStatus Status, int Recipient, int Assigned, int Transfers)>();
            IEnumerable<QuestProgress> Missions() => w.Quests.Where(q => q.FactionId == id && FactionMissions.For(q.Id) != null);
            QuestProgress? Stability() => Missions().SingleOrDefault(q => FactionMissions.For(q.Id)!.Successor);
            void SettleSuccession()
            {
                if (w.GetPendingSuccession(id) is not { } pending) return;
                int heir = pending.CandidateOfficerIds.FirstOrDefault(n => player.OfficerIds.Contains(n) &&
                    w.GetOfficer(n) is { CaptiveFactionId: <= 0 } o && o.IsAliveIn(w.Year));
                if (heir > 0 && !resolver.ResolvePlayerSuccession(id, heir).Success)
                    throw new InvalidOperationException(prefix + "succession");
            }
            for (int step = 1; step <= 60; step++)
            {
                int prior = player.RulerOfficerId;
                int spent = 0;
                if (mode == "relief" && Stability() is { Status: QuestStatus.Active } mission &&
                    w.GetCity(mission.CityId) is { Loyalty: < 70, Gold: >= 100 } target && target.OwnerFactionId == id)
                {
                    foreach (int officer in target.OfficerIds.Order())
                    {
                        int gold = target.Gold;
                        if (!resolver.ExecuteCivilRelief(id, target.Id, officer, 100, 0).Success) continue;
                        spent = gold - target.Gold;
                        if (spent != 100) throw new InvalidOperationException(prefix + "relief cost");
                        break;
                    }
                }
                foreach (var f in w.Factions.ToArray())
                {
                    ai.RunFactionAppointmentDecisions(f.Id);
                    foreach (var c in w.Cities.Where(c => c.OwnerFactionId == f.Id).ToArray())
                        ai.RunSingleCityDecision(f.Id, c.Id);
                }
                turn.ResolvePendingCommands(resolver);
                SettleSuccession();
                turn.AdvanceMonth();
                SettleSuccession();
                // The quest check precedes monthly production and consumption.
                int seat = Stability()?.CityId ?? 0;
                var town = w.GetCity(seat);
                int owner = town?.OwnerFactionId ?? 0, loyalty = town?.Loyalty ?? 0, food = town?.Food ?? 0;
                turn.ApplyMonthlyEconomy();
                while (StoryRules.Pending(w, id) is { } chapter) StoryRules.Finish(w, id, chapter);
                if (custom && RulerStanceRules.Pending(w, id)) RulerStanceRules.Choose(w, id, Enum.Parse<RulerStance>(side));
                foreach (var e in w.StoryEvents.Where(e => e.FactionId == id && e.Status == StoryEventStatus.Pending).ToArray())
                {
                    var plan = StoryEventRules.Plan(w, e, out var route);
                    StoryEventRules.Resolve(w, e, plan.Accept, plan.Choice, conversation: route);
                }
                int other = player.RulerOfficerId != prior ? 1 : 0;
                int manual = 0;
                if (step == 1 && mode != "control" || mode == "relay" && step is 3 or 5)
                {
                    foreach (int heir in player.OfficerIds.Order().ToArray())
                        if (resolver.ResolvePlayerRulerChange(id, heir).Success) { manual = 1; break; }
                }
                var stable = Stability();
                months.WriteLine(prefix + $"{step},{player.RulerOfficerId},{manual},{other},{w.Cities.Count(c => c.OwnerFactionId == id)},{seat},{owner},{loyalty},{food},{stable?.Current},{stable?.Status},{spent},{w.BattleReports.Count}");
                foreach (var q in Missions())
                {
                    issued.TryAdd(q.Id, (step, q.CityId, q.Goal, q.Baseline, q.Deadline, q.LastReportId, q.Reward));
                    var first = issued[q.Id];
                    if (first != (first.Step, q.CityId, q.Goal, q.Baseline, q.Deadline, q.LastReportId, q.Reward) ||
                        q.Status == QuestStatus.Active && q.AssignedRulerId != player.RulerOfficerId && w.GetPendingSuccession(id) == null ||
                        Missions().Count(x => x.Id == q.Id) != 1)
                        throw new InvalidOperationException(prefix + step + " mission reset " + q.Id);
                    if (q.Status == QuestStatus.Active) continue;
                    ended.TryAdd(q.Id, (step, q.Status, q.RewardedRulerId, q.AssignedRulerId, q.HandoverCount));
                    var last = ended[q.Id];
                    if (last != (last.Step, q.Status, q.RewardedRulerId, q.AssignedRulerId, q.HandoverCount) ||
                        (q.Status == QuestStatus.Completed ? q.RewardedRulerId != q.AssignedRulerId ||
                            (q.ScoreEarned, q.PrestigeEarned) != QuestAchievements.Bonus(q) :
                            q.ScoreEarned != 0 || q.PrestigeEarned != 0 || q.RewardedRulerId != 0))
                        throw new InvalidOperationException(prefix + "invalid reward " + q.Id);
                }
            }
            foreach (var q in Missions())
                tasks.WriteLine(prefix + $"{q.Id},{issued[q.Id].Step},{ended.GetValueOrDefault(q.Id).Step},{q.Status},{q.CityId},{q.AssignedRulerId},{q.OriginalRulerId},{q.HandoverCount},{q.Baseline},{q.Goal},{q.Current},{q.Deadline},{(q.Status == QuestStatus.Completed ? q.Reward : 0)},{q.ScoreEarned},{q.PrestigeEarned},{q.RewardedRulerId}");
        }
    }
}
