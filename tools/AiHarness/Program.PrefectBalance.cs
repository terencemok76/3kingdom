using ThreeKingdom.Core;
using ThreeKingdom.Data;
using D = ThreeKingdom.Data.CityDevelopmentDirection;
using Policy = ThreeKingdom.Data.DomesticPolicy;

namespace AiHarness;

internal static partial class Program
{
    private static readonly string[] Industries = ["Seat", "Mine", "Workshop", "Pasture", "Farm", "Hub", "Market", "Front"];

    private static WorldState PrefectWorld(int seed, bool stress)
    {
        var rng = new Random(seed);
        var f = new FactionData { Id = 1, IsPlayer = true, RulerOfficerId = 100, OfficerIds = [100] };
        var w = new WorldState { Year = 190, Month = 1, RandomSeed = seed, StorySeed = seed,
            InteractiveBattlesEnabled = false, Factions = [f, new FactionData { Id = 2, RulerOfficerId = 101 }] };
        w.Officers.Add(new OfficerData { Id = 100, CityId = 1, Loyalty = 100 });
        w.Officers.Add(new OfficerData { Id = 101, CityId = 9, Loyalty = 100 });
        w.Factions[1].OfficerIds.Add(101);
        int[][] roads = [[5,6,7], [6], [6,8], [6], [1,6], [1,2,3,4,5,7], [1,6], [3,9]];
        for (int i = 1; i <= Industries.Length; i++)
        {
            var c = new CityData { Id = i, OwnerFactionId = 1, Name = Industries[i-1], ConnectedCityIds = roads[i-1].ToList(),
                Gold = rng.Next(1200, 2200), Food = rng.Next(2600, 4300), Population = 70000,
                InfantryTroops = rng.Next(1300, 2200), Farm = rng.Next(45, 65), Commercial = rng.Next(45, 65),
                Defense = rng.Next(50, 70), DisasterPrevention = 55, Loyalty = rng.Next(72, 88),
                Wood = 130, Metal = 90, Stone = 90, FoodStorageCapacity = 6000,
                PrefectAuthorizationType = PrefectAuthorizationType.Full, OfficerIds = [i] };
            var o = new OfficerData { Id = i, CityId = i, Name = "Governor" + i, Loyalty = 100,
                Politics = rng.Next(50, 91), Intelligence = rng.Next(50, 91), Leadership = rng.Next(50, 91),
                Charm = rng.Next(50, 91), ActionPersonality = (OfficerActionPersonality)rng.Next(7) };
            OfficerAppointmentRules.AddAppointment(o, OfficerAppointmentRules.Governor);
            f.OfficerIds.Add(i);
            w.Officers.Add(o);
            switch (i)
            {
                case 1: c.OfficerIds.Add(100); break;
                case 2:
                    c.ResourceDepotLevel = 2;
                    c.ResourceDeposits.Add(new() { Type = StrategicResourceType.Metal, MonthlyYield = 20,
                        RemainingReserve = 1600, MaxReserve = 1600 });
                    break;
                case 3: c.Metal = 0; c.SiegeWorkshopLevel = 2; break;
                case 4: c.Horses = 340; c.HorsePastureLevel = 3; c.HorseStorageCapacity = 500; break;
                case 5: c.Farm = 81; c.Food = 5500; c.GranaryLevel = 3; break;
                case 7: c.Commercial = 81; c.MarketLevel = 1; c.Gold = 4000; break;
                case 8: c.Defense = 48; c.InfantryTroops = stress ? 8800 : 4000; break;
            }
            w.Cities.Add(c);
        }
        w.Cities.Add(new CityData { Id = 9, OwnerFactionId = 2, OfficerIds = [101], ConnectedCityIds = [8],
            Food = 3000, Gold = 2000, Loyalty = 80, Defense = 65, Population = 50000 });
        return w;
    }

    private static void RunPrefectBalance(int samples)
    {
        if (samples <= 0) throw new ArgumentOutOfRangeException(nameof(samples));
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var dir = Directory.CreateDirectory(Path.Combine(GetLocalizationDirectoryPath(), "..", "..", "tmpbuild",
            "prefect-aq-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
        Console.WriteLine(dir.FullName);
        StreamWriter Csv(string name, string columns)
        {
            var file = new StreamWriter(Path.Combine(dir.FullName, name + ".csv"));
            file.WriteLine("seed,stress,scenario,mode,year," + columns);
            return file;
        }
        using var years = Csv("years", "policy,focus,baseline,target,value,pct,closed,shipments,arrivals,traveling,losses,empty,poor,distinctSum,shortages,activeDirections");
        using var ratings = Csv("ratings", "city,personality,months,productive,blocked,grade,farm,trade,defense,projects,extraction,deliveries");
        using var months = Csv("months", "month,city,direction,productive,food,gold,loyalty,troops,metal,stone,wood,blocked");
        using var moves = Csv("moves", "month,source,target,legs,gold,food,wood,metal,stone,horses,rams");
        int runs = 0, totalShips = 0, totalGoals = 0, distinct = 0;
        var totals = new Dictionary<(string Mode, bool Stress), (int Short, int Poor, int Diversity, int Goals, int Hit, int Excellent, int Ships)>();
        Policy[] policies = [Policy.Recovery, Policy.Prosperity, Policy.Defense, Policy.Expansion, Policy.Balanced];
        for (int i = 0; i < samples; i++)
        foreach (bool stress in new[] { false, true })
        foreach (var scenario in policies.Append(Policy.Auto))
        foreach (string mode in new[] { "local", "plan", "coop" })
        {
            int seed = 71601 + i;
            var w = PrefectWorld(seed, stress);
            var f = w.Factions[0];
            var turn = new TurnManager();
            turn.Initialize(w);
            var resolver = new CommandResolver();
            resolver.Initialize(turn, new CombatResolver(), locale);
            var towns = w.Cities.Where(c => c.OwnerFactionId == 1).ToArray();
            var pending = new HashSet<PendingCommandData>();
            for (int y = 0; y < 5; y++)
            {
                int sent = 0, lost = 0, arrived = 0, empty = 0, poor = 0, variety = 0, previous = pending.Count;
                int shortages = 0, activeDirections = 0;
                string key = $"{seed},{stress},{scenario},{mode},{w.Year},";
                void Check(bool ok, string rule)
                {
                    if (!ok) throw new InvalidOperationException(key + w.Month + " " + rule);
                }
                Policy policy = scenario == Policy.Auto ? policies[y] : scenario;
                var focus = towns[new[] { 0, 7, 2, 5, 1 }[y]];
                void SetPlan()
                {
                    if (mode == "local")
                    {
                        Check(resolver.ExecuteSetFactionPolicy(1, focus.Id, policy, ForeignPolicy.Neutral).Success, "policy");
                        return;
                    }
                    var session = AnnualCouncil.Prepare(w, 1, w.Month != 1);
                    Check(session != null && AnnualCouncil.Adopt(w, session, focus.Id, policy, ForeignPolicy.Neutral, 0, resolver), "adopt");
                }
                SetPlan();
                for (int m = 1; m <= 12; m++)
                {
                    if (scenario == Policy.Auto && m == 7)
                    {
                        policy = policies[(y + 2) % policies.Length];
                        focus = towns[(focus.Id + 2) % towns.Length];
                        SetPlan();
                    }
                    // Fixed annual shortages are external shocks, never part of the shipment accounting.
                    if (stress && m == 2)
                    {
                        towns[7].Food = 180;
                        towns[2].Gold = 60;
                        towns[2].Metal = 0;
                        towns[7].Stone = 0;
                        towns[7].Defense = 46;
                    }
                    resolver.ResolveInternalAffairsSchedules();
                    bool NewAid(PendingCommandData p) => p.Type == CommandType.Move && !p.IsTraveling &&
                        p.GovernorId > 0 && p.RepairAidProject == ConstructionProjectType.None;
                    // The paired control suppresses only new AO orders, after domestic work and before any debit.
                    if (mode == "plan") w.PendingCommands.RemoveAll(p => NewAid(p));
                    var used = new HashSet<int>();
                    var emergency = new HashSet<int>();
                    foreach (var p in w.PendingCommands.Where(NewAid))
                    {
                        bool receivingGold = p.GoldToSend > 0 && emergency.Remove(p.TargetCityId);
                        Check(mode == "coop" && used.Add(p.SourceCityId) && (used.Add(p.TargetCityId) || receivingGold),
                            "duplicate assignment");
                        var dest = w.GetCity(p.TargetCityId)!;
                        int deficit = TurnManager.MonthlyTroopUpkeep(dest.Troops) - dest.Food;
                        if (deficit > 0 && p.FoodToSend >= deficit && p.RouteCityIds.Count == 0 &&
                            w.GetCity(p.SourceCityId)!.Gold < 100) emergency.Add(p.SourceCityId);
                        Check(pending.Add(p), "duplicate order");
                        sent++;
                        moves.WriteLine($"{key}{m},{p.SourceCityId},{p.TargetCityId},{Math.Max(1,p.RouteCityIds.Count-1)},{p.GoldToSend},{p.FoodToSend},{p.WoodToSend},{p.MetalToSend},{p.StoneToSend},{p.HorsesToSend},{p.SiegeEngineAllocation.Ram}");
                    }
                    foreach (var p in turn.GetPendingCommandsExceptAttackInResolutionOrder())
                    {
                        if (!pending.Contains(p)) { resolver.ResolvePendingCommand(p); continue; }
                        var a = w.GetCity(p.SourceCityId)!;
                        var b = w.GetCity(p.TargetCityId)!;
                        int[] Stock() => [a.Gold+b.Gold,a.Food+b.Food,a.Wood+b.Wood,a.Metal+b.Metal,a.Stone+b.Stone,a.Horses+b.Horses,a.RamCount+b.RamCount];
                        int[] Cargo() => [p.GoldToSend,p.FoodToSend,p.WoodToSend,p.MetalToSend,p.StoneToSend,p.HorsesToSend,p.SiegeEngineAllocation.Ram];
                        var before = Stock();
                        var cargo = Cargo();
                        bool traveling = p.IsTraveling;
                        Check(resolver.ResolvePendingCommand(p).Success, "route");
                        var after = Stock();
                        var left = Cargo();
                        bool loss = false;
                        for (int k = 0; k < before.Length; k++)
                        {
                            int delta = after[k] + (p.IsTraveling ? left[k] : 0) - before[k] - (traveling ? cargo[k] : 0);
                            Check(delta <= 0 && delta >= -cargo[k], "cargo conservation");
                            Check(delta == 0 || b.Raided || p.RouteCityIds.Count > 2, "unexplained direct loss");
                            loss |= delta < 0;
                        }
                        if (loss) lost++;
                        if (!p.IsTraveling) { pending.Remove(p); arrived++; }
                    }
                    w.PendingCommands.RemoveAll(p => !p.IsTraveling);
                    var directions = new HashSet<D>();
                    var productive = new HashSet<D>();
                    foreach (var c in towns)
                    {
                        var row = f.Governance?.Records.SingleOrDefault(r => r.CityId == c.Id);
                        int output = row?.Productive.Contains(m) == true ? 1 : 0;
                        int block = row?.Blocked.Contains(m) == true ? 1 : 0;
                        Check(c.Food >= 0 && c.Gold >= 0 && c.Metal >= 0 && c.Wood >= 0 && c.Stone >= 0 &&
                            c.Horses >= 0 && c.RamCount >= 0 && c.Loyalty is >= 0 and <= 100, "invalid stock");
                        if (c.Food < TurnManager.MonthlyTroopUpkeep(c.Troops)) empty++;
                        if (c.Gold < 100) poor++;
                        directions.Add(c.DevelopmentDirection);
                        if (output > 0) productive.Add(c.DevelopmentDirection);
                        months.WriteLine($"{key}{m},{c.Name},{c.DevelopmentDirection},{output},{c.Food},{c.Gold},{c.Loyalty},{c.Troops},{c.Metal},{c.Stone},{c.Wood},{block}");
                    }
                    variety += directions.Count;
                    activeDirections += productive.Count;
                    turn.AdvanceMonth();
                    var economy = turn.ApplyMonthlyEconomy();
                    shortages += economy.PlayerCityEconomyReports.Count(r => r.FoodShortage > 0);
                }
                var archive = f.LastYearReview!;
                var goal = archive.ClosingGoal;
                Check(archive.Year == 190 + y && archive.Records.Count == towns.Length && (goal == null) == (mode == "local"), "year close");
                Check(sent + previous == arrived + pending.Count, "shipment count");
                if (goal != null)
                {
                    Check(goal.Plan.CityId == focus.Id && goal.Plan.Domestic == policy &&
                        goal.Plan.Version == (scenario == Policy.Auto ? 2 : 1), "policy continuity");
                    totalGoals++;
                }
                years.WriteLine($"{key}{policy},{focus.Name},{goal?.Plan.Baseline},{goal?.Plan.Target},{goal?.Value},{(goal == null ? -1 : Governance.Percent(goal))},{arrived},{sent},{archive.Records.Sum(r => r.Deliveries.Count)},{pending.Count},{lost},{empty},{poor},{variety},{shortages},{activeDirections}");
                foreach (var r in archive.Records)
                {
                    Check(r.Months.Count == 12 && r.Productive.Count <= 12 && r.Blocked.Count <= 12, "review months");
                    ratings.WriteLine($"{key}{w.GetCity(r.CityId)!.Name},{w.GetOfficer(r.OfficerId)!.ActionPersonality},{r.Months.Count},{r.Productive.Count},{r.Blocked.Count},{Governance.Assess(r)},{r.Farm},{r.Commerce},{r.Defense},{r.Projects},{r.Extracted.Values.Sum()},{r.Deliveries.Count}");
                }
                distinct += variety;
                totalShips += sent;
                var aggregate = totals.GetValueOrDefault((mode, stress));
                aggregate.Short += shortages;
                aggregate.Poor += poor;
                aggregate.Diversity += activeDirections;
                aggregate.Ships += sent;
                aggregate.Excellent += archive.Records.Count(r => Governance.Assess(r) == Governance.Rating.Excellent);
                if (goal != null && goal.Plan.Target > goal.Plan.Baseline)
                {
                    aggregate.Goals++;
                    if (Governance.Percent(goal) == 100) aggregate.Hit++;
                }
                totals[(mode, stress)] = aggregate;
            }
            runs++;
        }
        if (totalShips == 0 || totalGoals != samples * 120 || distinct < runs * 60 * 2)
            throw new InvalidOperationException($"Insufficient coverage {totalShips}/{totalGoals}/{distinct}");
        using var summary = new StreamWriter(Path.Combine(dir.FullName, "summary.csv"));
        summary.WriteLine("mode,stress,months,cityMonths,shortages,goldUnder100,productiveDirectionSum,goals,met,excellent,ratings,shipments");
        foreach (var (group, a) in totals)
        {
            var line = $"{group.Mode},{group.Stress},{samples*360},{samples*2880},{a.Short},{a.Poor},{a.Diversity},{a.Goals},{a.Hit},{a.Excellent},{samples*240},{a.Ships}";
            summary.WriteLine(line);
            Console.WriteLine(line);
        }
        foreach (bool stress in new[] { false, true })
        {
            var coop = totals[("coop", stress)];
            var plan = totals[("plan", stress)];
            if (coop.Short > plan.Short || coop.Poor > plan.Poor || stress && coop.Short >= plan.Short ||
                coop.Diversity < totals[("local", stress)].Diversity)
                throw new InvalidOperationException($"AQ supply or specialization regression stress={stress}");
        }
        Console.WriteLine($"AQ PASS runs={runs} years={runs*5} cityMonths={runs*480} plans={totalGoals} shipments={totalShips}");
    }
}
