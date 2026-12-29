using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunStrategyBalance(int samples, int months, bool siege, bool longRun = false, int firstSeed = 1)
    {
        if (samples < 1 || months < 1) throw new ArgumentOutOfRangeException();
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var dir = Path.Combine(data, "scenarios");
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var folder = Directory.CreateDirectory(Path.Combine(data, "..", "tmpbuild",
            $"strategy-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Environment.ProcessId}")).FullName;
        Console.WriteLine(folder);
        File.WriteAllText(Path.Combine(folder, ".gdignore"), "");
        using var csv = new StreamWriter(Path.Combine(folder, "months.csv"));
        csv.WriteLine("mode,seed,month,side,cities,troops,gold,food,emptyFood,emptyGold,policy,objective,paused,regroup,credit,lowLoyalty");
        using var annual = new StreamWriter(Path.Combine(folder, "annual.csv")) { AutoFlush = true };
        void Log(string line) { Console.WriteLine(line); annual.WriteLine(line); }
        Log("mode,seed,month,alive,smallSurvivors,leader,largest,attacks,conquests,neutralGains,alliances,truces,shared,emptyFood,emptyGold,cityMonths,paused,regroup,plans,losses,signedAlliances,signedTruces,resting,reconAfterLoss,blindRetries,battles,captures,contested,enemyCaptures,unifiedMonth,jointBattles,jointCaptures,threeCities,jointRams,jointCatapults,jointLadders,jointCarts,jointWorkers");
        using var front = longRun ? new StreamWriter(Path.Combine(folder, "fronts.csv")) : null;
        front?.WriteLine("seed,month,alive,leader,largest,neutral,changes,contested,captured,joint,jointWon,edges,pacts,hidden,noStaff,lowTroops,lowFunds,ready,unified");
        for (int seed = firstSeed; seed < checked(firstSeed + samples); seed++)
        foreach (var mode in siege ? new[] { "siege" } : new[] { "control", "memory" })
        {
            var w = WorldRepository.LoadScenarioFiles(Path.Combine(dir, "story1_scenario.json"),
                Path.Combine(data, "person", "officer_data.json"), Path.Combine(dir, "map_locations.json"),
                Path.Combine(dir, "map_roads.json"), locale, CampaignMode.Historical);
            w.RandomSeed = seed;
            w.StorySeed = seed;
            foreach (var f in w.Factions) f.IsPlayer = false;
            w.InteractiveBattlesEnabled = false;
            OpeningDeployment.ResolveAi(w);
            var (turn, resolver, ai) = CreateServices(w);
            var sides = w.Factions.Select(f => f.Id).ToArray();
            int Size(int id) => w.Cities.Count(c => c.OwnerFactionId == id);
            var small = sides.Where(id => Size(id) is 1 or 2).ToArray();
            int attacks = 0, conquests = 0, neutral = 0, allies = 0, truces = 0, shared = 0;
            int food = 0, gold = 0, exposure = 0, paused = 0, regroup = 0, plans = 0;
            int losses = 0, signed = 0, ceasefires = 0, resting = 0;
            var history = new List<AiDefeat>();
            int recon = 0, blind = 0;
            int battles = 0, captures = 0, contested = 0, enemyCaptures = 0, unifiedMonth = 0;
            int joint = 0, jointWins = 0, three = 0;
            int rams = 0, catapults = 0, ladders = 0, carts = 0, workers = 0;
            for (int step = 0; step <= months; step++)
            {
                int changes = 0, priorBattles = contested, priorWins = enemyCaptures, priorJoint = joint, priorJointWins = jointWins;
                if (step > 0)
                {
                    var before = w.Cities.ToDictionary(c => c.Id, c => c.OwnerFactionId);
                    foreach (var f in w.Factions.ToArray())
                    {
                        if (Size(f.Id) == 0) continue;
                        ai.RunFactionAppointmentDecisions(f.Id);
                        if (AiNationalPlanning.Current(w, f) is { } p)
                        {
                            plans++;
                            if (p.Reviewed != QuestRules.Date(w)) throw new InvalidOperationException("Stale review");
                            if (f.AvoidedTargets.Count > 0) paused++;
                            if (p.RegroupUntil > QuestRules.Date(w)) regroup++;
                        }
                        foreach (int city in AiFronts.CityOrder(w, f.Id))
                        {
                            bool rest = AiNationalPlanning.Current(w, f) != null && AiFronts.RestMonths(w, w.GetCity(city)!) > 0;
                            if (rest) resting++;
                            ai.RunSingleCityDecision(f.Id, city);
                            if (rest && w.PendingCommands.Any(c => c.SourceCityId == city && c.Type == CommandType.Attack))
                                throw new InvalidOperationException($"Rest violated {seed}/{step}/{city}");
                        }
                    }
                    var balance = new BalanceOfPower(w);
                    foreach (var c in w.PendingCommands)
                    {
                        if (c.Type == CommandType.Attack) attacks++;
                        if (c.Type == CommandType.Attack && c.JointSourceCount >= 2)
                        {
                            if (c.BattleSupport.Ram) rams++;
                            if (c.BattleSupport.Catapult) catapults++;
                            if (c.BattleSupport.Ladder) ladders++;
                            if (c.BattleSupport.SupplyCart) carts++;
                            if (c.BattleSupport.EngineerTeamCount > 0) workers++;
                        }
                        if ((c.Type == CommandType.Attack || c.Type == CommandType.Spy && c.SpyActionType == SpyActionType.Reconnaissance)
                            && w.GetCity(c.TargetCityId) is { } target && history.Any(x => x.Actor == c.ActorFactionId &&
                            x.Target == target.Id && x.Defender == target.OwnerFactionId && QuestRules.Date(w) - x.Date < 6))
                        {
                            if (c.Type == CommandType.Spy) recon++;
                            else if (!w.CanFactionViewCity(c.ActorFactionId, target.Id)) blind++;
                        }
                        if (c.Type != CommandType.Diplomacy) continue;
                        if (c.DiplomacyActionType == DiplomacyActionType.Truce) truces++;
                        if (c.DiplomacyActionType != DiplomacyActionType.Alliance) continue;
                        allies++;
                        if (balance.AllianceIncentive(c.ActorFactionId, c.TargetFactionId).Bonus > 0) shared++;
                    }
                    var active = w.DiplomacyRelations.Where(r => r.RemainingMonths > 0)
                        .Select(r => (r.FactionAId, r.FactionBId, r.Status)).ToHashSet();
                    foreach (var result in turn.ResolvePendingCommands(resolver))
                    {
                        if (result.AutoCapturedCity is not bool won) continue;
                        battles++;
                        if (result.AutoSources >= 2) { joint++; if (won) jointWins++; }
                        if (result.AutoSources >= 3) three++;
                        if (won) captures++;
                        if (result.AutoDefenderId <= 0) continue;
                        contested++;
                        if (won) enemyCaptures++;
                    }
                    foreach (var r in w.DiplomacyRelations.Where(r => r.RemainingMonths > 0 &&
                        !active.Contains((r.FactionAId, r.FactionBId, r.Status))))
                    {
                        if (r.Status == DiplomacyStatusType.Alliance) signed++;
                        if (r.Status == DiplomacyStatusType.Truce) ceasefires++;
                    }
                    history.AddRange(w.RecentAutoDefeats.Where(x => x.Date == QuestRules.Date(w)));
                    losses = history.Count;
                    // Reproduce the previous quick-resolution path without changing game settings.
                    if (mode == "control") w.RecentAutoDefeats.Clear();
                    turn.AdvanceMonth();
                    turn.ApplyMonthlyEconomy();
                    if (longRun) changes = w.Cities.Count(c => before[c.Id] != c.OwnerFactionId);
                    if (unifiedMonth == 0 && sides.Any(id => Size(id) == w.Cities.Count)) unifiedMonth = step;
                    foreach (var c in w.Cities.Where(c => c.OwnerFactionId > 0))
                    {
                        if (c.Troops < 0 || c.Food < 0 || c.Gold < 0 || w.GetFaction(c.OwnerFactionId) == null)
                            throw new InvalidOperationException($"Invalid city {seed}/{step}/{c.Id}");
                        if (before[c.Id] == 0) neutral++;
                        else if (before[c.Id] != c.OwnerFactionId) conquests++;
                        exposure++;
                        if (c.Food == 0) food++;
                        if (c.Gold == 0) gold++;
                    }
                }
                foreach (var f in w.Factions)
                {
                    var cities = w.Cities.Where(c => c.OwnerFactionId == f.Id).ToArray();
                    csv.WriteLine(string.Join(",", mode, seed, step, f.Id, cities.Length, cities.Sum(c => c.Troops),
                        cities.Sum(c => c.Gold), cities.Sum(c => c.Food), cities.Count(c => c.Food == 0),
                        cities.Count(c => c.Gold == 0), f.NationalPlan?.Domestic, f.NationalPlan?.Objective,
                        f.AvoidedTargets.Count, f.NationalPlan?.RegroupUntil, f.DiplomaticCredit, cities.Count(c => c.Loyalty < 55)));
                }
                if (front != null)
                {
                    WriteFronts(front, w, seed, step, changes, contested - priorBattles, enemyCaptures - priorWins,
                        joint - priorJoint, jointWins - priorJointWins, unifiedMonth);
                }
                if (step % 12 != 0 && step != months && !(longRun && unifiedMonth > 0)) continue;
                int leader = sides.OrderByDescending(Size).First();
                Log(string.Join(",", mode, seed, step, sides.Count(id => Size(id) > 0),
                    small.Count(id => Size(id) > 0), leader, Size(leader), attacks, conquests, neutral,
                    allies, truces, shared, food, gold, exposure, paused, regroup, plans, losses, signed, ceasefires, resting, recon, blind,
                    battles, captures, contested, enemyCaptures, unifiedMonth, joint, jointWins, three,
                    rams, catapults, ladders, carts, workers));
                csv.Flush();
                front?.Flush();
                if (longRun && unifiedMonth > 0) break;
            }
        }
    }

    // Record each directed enemy border once. Categories are mutually exclusive
    // screening indicators, not a replay of a commander's private decision.
    private static void WriteFronts(StreamWriter output, WorldState w, int seed, int month, int changes,
        int battles, int captures, int joint, int jointWins, int unified)
    {
        var owners = w.Cities.Where(c => c.OwnerFactionId > 0).GroupBy(c => c.OwnerFactionId)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToArray();
        int edges = 0, pacts = 0, hidden = 0, vacant = 0, weak = 0, poor = 0, ready = 0;
        foreach (var side in owners)
        {
            var policy = FactionPolicyRules.Resolve(w, side.Key);
            foreach (var c in side)
            foreach (int id in c.ConnectedCityIds.Distinct())
            {
                var other = w.GetCity(id);
                if (other == null || other.OwnerFactionId <= 0 || other.OwnerFactionId == side.Key) continue;
                edges++;
                if (w.GetDiplomacyRelation(side.Key, other.OwnerFactionId) is
                    { RemainingMonths: > 0, Status: DiplomacyStatusType.Truce or DiplomacyStatusType.Alliance }) pacts++;
                else if (!w.CanFactionViewCity(side.Key, id)) hidden++;
                else if (!c.OfficerIds.Any(o => w.GetOfficer(o) is { CaptiveFactionId: 0 } officer && officer.IsAliveIn(w.Year))) vacant++;
                else if (c.Troops - c.Troops / 2 < policy.Garrison) weak++;
                else if (c.Gold < policy.GoldReserve || c.Food < AiFronts.FoodNeeded(policy, c.Troops)) poor++;
                else ready++;
            }
        }
        output.WriteLine(string.Join(",", seed, month, owners.Length, owners.First().Key, owners.First().Count(),
            w.Cities.Count(c => c.OwnerFactionId == 0), changes, battles, captures, joint, jointWins,
            edges, pacts, hidden, vacant, weak, poor, ready, unified));
    }
}
