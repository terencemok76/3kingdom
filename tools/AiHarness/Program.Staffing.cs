using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunStaffingTests()
    {
        TestCityDivision();
        static WorldState Setup()
        {
            var w = TestHelpers.World(201, 1);
            w.Cities.Add(TestHelpers.City(1, "Base", 1, 3000, 3000, 2400, [101, 102, 103, 104, 105], [2]));
            w.Cities.Add(TestHelpers.City(2, "Captured", 1, 2000, 300, 400, [], [1, 3]));
            w.Cities.Add(TestHelpers.City(3, "Enemy", 2, 1000, 1000, 300, [301], [2]));
            w.GetCity(2)!.Capture(1, 200, 12);
            foreach (var city in w.Cities)
            {
                city.Defense = 55;
                foreach (var id in city.OfficerIds) w.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", city.Id));
            }
            w.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101, 102, 103, 104, 105]));
            w.Factions.Add(TestHelpers.Faction(2, "Enemy", false, 301, [301]));
            var f = w.Factions[0];
            f.ChancellorOfficerId = 102;
            f.ChiefStrategistOfficerId = 103;
            f.DomesticPolicy = DomesticPolicy.Balanced;
            OfficerAppointmentRules.AddAppointment(w.GetOfficer(104)!, OfficerAppointmentRules.Governor);
            return w;
        }

        var w = Setup();
        var services = CreateServices(w);
        var ai = services.Ai;
        ai.RunFactionAppointmentDecisions(1);
        ai.RunFactionAppointmentDecisions(1);
        ai.RunSingleCityDecision(1, 1);
        var move = w.PendingCommands.SingleOrDefault(c => c.Type == CommandType.Move);
        Assert(move is { SourceCityId: 1, TargetCityId: 2, TroopsToSend: 600, FoodToSend: 200 } &&
            move.OfficerIds.SequenceEqual(new[] { 105 }), "One relief order protects office holders", "600 troops, 200 food");
        Assert(w.GetOfficer(105)!.CityId == 1 && GetCityPrefectOfficerId(w, 2) == 0 &&
            !w.InternalAffairsSchedules.Any(s => s.OfficerId == 105), "No teleport or double assignment", "before arrival");
        // This test asserts delivery of all 600 escorts. Isolate the unambushed route as in the staging test.
        if (move != null)
            w.RandomSeed = Enumerable.Range(1, 500).First(seed =>
            {
                w.RandomSeed = seed;
                return !CaravanRoadRiskRules.Resolve(w, w.GetCity(1)!, w.GetCity(2)!,
                    move.TroopAllocation, move.FoodToSend + move.GoldToSend).EncounteredBandits;
            });
        services.Turn.ResolvePendingCommands(services.Resolver);
        services.Turn.AdvanceMonth();
        ai.RunFactionAppointmentDecisions(1);
        Assert(GetCityPrefectOfficerId(w, 2) == 105 && w.GetCity(2)!.Troops >= 1000 &&
            GetCityPrefectOfficerId(w, 1) == 104, "Governor after arrival", "both cities staffed");

        w = Setup();
        w.PendingCommands.Add(new PendingCommandData { Type = CommandType.Move, ActorFactionId = 1,
            SourceCityId = 4, TargetCityId = 2, IsTraveling = true, TroopsToSend = 500, FoodToSend = 125, OfficerIds = [105] });
        services = CreateServices(w);
        services.Ai.RunFactionAppointmentDecisions(1);
        Assert(w.PendingCommands.Any(c => c.Type == CommandType.Move && c.SourceCityId == 1 &&
            c.TroopsToSend == 100 && c.FoodToSend == 75 && c.OfficerIds.Count == 0),
            "Only send missing supplies", "officer and escort in transit");
        w.GetCity(1)!.OfficerIds.Remove(104);
        w.GetCity(1)!.OfficerIds.Remove(102);
        w.GetCity(1)!.OfficerIds.Remove(103);
        services.Ai.RunFactionAppointmentDecisions(1);
        Assert(GetCityPrefectOfficerId(w, 1) == 0, "Traveling officer cannot govern relay", "105 in transit");

        w = Setup();
        foreach (var id in new[] { 201, 202 })
        {
            w.GetCity(2)!.OfficerIds.Add(id);
            w.Factions[0].OfficerIds.Add(id);
            w.Officers.Add(TestHelpers.Officer(id, $"Local{id}", 2));
        }
        services = CreateServices(w);
        services.Ai.RunFactionAppointmentDecisions(1);
        Assert(w.PendingCommands.Any(c => c.Type == CommandType.Move && c.TargetCityId == 2 &&
            c.OfficerIds.Count == 0 && c.TroopsToSend == 600 && c.FoodToSend == 200),
            "Staffed conquest still needs its garrison", "no extra officer");

        foreach (var reason in new[] { "player", "cut road", "busy" })
        {
            w = Setup();
            if (reason == "player") w.Factions[0].IsPlayer = true;
            if (reason == "cut road") w.GetCity(1)!.ConnectedCityIds.Clear();
            services = CreateServices(w);
            if (reason == "busy") services.Resolver.ScheduleInternalAffairs(1, 1, 105, InternalAffairsJobType.Farm, 2);
            services.Ai.RunFactionAppointmentDecisions(1);
            Assert(!w.PendingCommands.Any(c => c.Type == CommandType.Move && (reason != "busy" || c.OfficerIds.Count > 0)),
                "Respect staffing constraints", reason);
        }

        foreach (var job in new[] { InternalAffairsJobType.Defend, InternalAffairsJobType.Construction })
        {
            w = Setup();
            var city = w.GetCity(2)!;
            city.InfantryTroops = 1100;
            city.Food = 2000;
            city.Stone = city.Wood = city.Metal = 200;
            city.GranaryLevel = 1;
            city.GranaryHealth = 70;
            if (job == InternalAffairsJobType.Defend) city.Defense = 15;
            city.OfficerIds.Add(201);
            w.Factions[0].OfficerIds.Add(201);
            w.Officers.Add(TestHelpers.Officer(201, "Resident", 2));
            services = CreateServices(w);
            services.Ai.RunFactionAppointmentDecisions(1);
            services.Ai.RunSingleCityDecision(1, 2);
            Assert(w.InternalAffairsSchedules.Any(s => s.CityId == 2 && s.OfficerId == 201 && s.TotalMonths == 1 &&
                s.JobType == job && (job != InternalAffairsJobType.Construction || s.ConstructionProjectType == ConstructionProjectType.Granary)),
                "Lone officer stabilizes captured city", job.ToString());
            Assert(!w.PendingCommands.Any(c => c.SourceCityId == 2 &&
                c.Type is CommandType.Attack or CommandType.Spy or CommandType.Move),
                "Consolidating city retains staff and stores", job.ToString());
            services.Resolver.ResolveInternalAffairsSchedules();
            Assert(job == InternalAffairsJobType.Defend ? city.Defense > 15 : city.GranaryHealth > 70,
                "Recovery work takes effect at settlement", $"defense={city.Defense}, granary={city.GranaryHealth}");
        }

        w = Setup();
        var front = w.GetCity(2)!;
        front.LastConquerorFactionId = 0;
        front.InfantryTroops = 3500;
        front.Food = 3000;
        front.OfficerIds.Add(201);
        w.Factions[0].OfficerIds.Add(201);
        w.Officers.Add(TestHelpers.Officer(201, "Prefect", 2));
        w.UpsertCityIntel(1, 3, 4);
        services = CreateServices(w);
        services.Ai.RunFactionAppointmentDecisions(1);
        services.Ai.RunSingleCityDecision(1, 2);
        Assert(w.PendingCommands.Any(c => c.Type == CommandType.Move && c.TargetCityId == 2 && c.OfficerIds.Contains(105)) &&
            !w.PendingCommands.Any(c => c.Type == CommandType.Attack), "Wait for the second officer before attacking", "lone prefect");
        services.Turn.ResolvePendingCommands(services.Resolver);
        services.Turn.AdvanceMonth();
        services.Ai.RunFactionAppointmentDecisions(1);
        services.Ai.RunSingleCityDecision(1, 2);
        Assert(w.PendingCommands.Any(c => c.Type == CommandType.Attack && c.TargetCityId == 3 &&
            c.OfficerIds.SequenceEqual(new[] { 105 })), "Keep governor at home and attack after arrival", "105 leads army");
    }
}
