using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestCityDivision()
    {
        var w = TestHelpers.World(201, 1);
        var capital = TestHelpers.City(1, "Capital", 1, 4000, 4000, 2200, [11, 12, 13, 14, 15, 16], [2, 3, 4]);
        var frontier = TestHelpers.City(2, "Front", 1, 1000, 250, 900, [21], [1, 5]);
        var farm = TestHelpers.City(3, "Farm", 1, 3000, 3500, 2300, [31, 32], [1]);
        var works = TestHelpers.City(4, "Works", 1, 3000, 3500, 2300, [41, 42], [1]);
        var rival = TestHelpers.City(5, "Rival", 2, 2000, 3000, 3000, [51], [2]);
        w.Cities.AddRange([capital, frontier, farm, works, rival]);
        foreach (var c in w.Cities)
        {
            c.Defense = 70;
            c.DisasterPrevention = 80;
            foreach (int id in c.OfficerIds) w.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", c.Id));
        }
        capital.Commercial = 35;
        farm.GranaryLevel = 1;
        farm.Commercial = 45;
        works.ResourceDeposits.Add(new() { Type = StrategicResourceType.Metal, MonthlyYield = 10, RemainingReserve = 500 });
        var f = TestHelpers.Faction(1, "AI", false, 11, w.Officers.Where(o => o.CityId != 5).Select(o => o.Id));
        w.Factions.AddRange([f, TestHelpers.Faction(2, "Rival", true, 51, [51])]);
        f.ChancellorOfficerId = 12;
        f.ChiefStrategistOfficerId = 13;
        OfficerAppointmentRules.AddAppointment(w.GetOfficer(14)!, OfficerAppointmentRules.Governor);
        w.GetOfficer(15)!.Politics = 90;
        w.GetOfficer(16)!.Leadership = 100;
        w.GetOfficer(16)!.Strength = 100;
        w.GetOfficer(31)!.CommercialRank = 4;
        w.GetOfficer(32)!.FarmRank = 3;
        w.GetOfficer(42)!.ConstructionRank = 3;
        var services = CreateServices(w);
        w.PendingCommands.Add(new() { Type = CommandType.Move, ActorFactionId = 1, SourceCityId = 4,
            IsTraveling = true, TargetCityId = 2, TroopsToSend = 100, FoodToSend = 50 });
        services.Ai.RunFactionAppointmentDecisions(1);
        Assert(AiCityDivision.For(w, capital) is { Capital: true, Hub: true, Objective: true, Role: AiCityRole.Commerce } &&
            AiCityDivision.For(w, frontier) is { Front: true, Role: AiCityRole.Military } &&
            AiCityDivision.For(w, farm)?.Role == AiCityRole.Agriculture &&
            AiCityDivision.For(w, works)?.Role == AiCityRole.Production &&
            AiCityDivision.For(w, rival) == null, "BA3 national priority, hub, four roles, player excluded", "");
        Assert(GetCityPrefectOfficerId(w, 3) == 32 && GetCityPrefectOfficerId(w, 4) == 42 &&
            GetCityPrefectOfficerId(w, 1) == 14, "BA3 match specialists to vacancies and retain incumbent", "");
        services.Ai.RunFactionAppointmentDecisions(1);
        var moves = w.PendingCommands.Where(p => p.Type == CommandType.Move && p.SourceCityId == 1).ToArray();
        Assert(moves.Length == 1 && moves[0].TargetCityId == 2 && moves[0].OfficerIds.SequenceEqual([16]) &&
            moves[0].TroopsToSend == 400 && moves[0].FoodToSend == 200 && w.GetOfficer(16)!.CityId == 1,
            "BA3 one military specialist and only missing cargo", string.Join(", ", moves.Select(m =>
                $"{string.Join('/', m.OfficerIds)} to {m.TargetCityId} troops={m.TroopsToSend} food={m.FoodToSend}")));
        w.PendingCommands.RemoveAll(p => p.IsTraveling);
        services.Turn.ResolvePendingCommands(services.Resolver);
        // Extraction finishes in one settlement. Verify the inventory and the depleted deposit.
        int mined = 500 - works.ResourceDeposits.Single().RemainingReserve;
        Assert(farm.DevelopmentDirection == CityDevelopmentDirection.Agriculture &&
            works.DevelopmentDirection == CityDevelopmentDirection.Resources && mined > 0 && works.Metal == mined,
            "BA3 delegated prefect follows local production role",
            $"{farm.DevelopmentDirection}/{works.DevelopmentDirection}, mined={mined}, stock={works.Metal}");
        Assert(w.GetOfficer(16)!.CityId == 2 && w.GetOfficer(15)!.CityId == 1 &&
            capital.Troops >= 1200 && frontier.Troops == 1300, "BA3 actual arrival and donor protection", "");
        services.Turn.AdvanceMonth();
        services.Ai.RunFactionAppointmentDecisions(1);
        Assert(!w.PendingCommands.Any(p => p.OfficerIds.Contains(16)), "BA3 no immediate reassignment", "");
        services.Ai.RunSingleCityDecision(1, 3);
        Assert(w.InternalAffairsSchedules.Any(s => s.CityId == 3 && s.JobType == InternalAffairsJobType.Farm),
            "BA3 farm specialty changes scheduled work", string.Join(",", w.InternalAffairsSchedules.Select(s => s.JobType)));
        var before = farm.Farm;
        services.Resolver.ResolveInternalAffairsSchedules();
        Assert(farm.Farm > before, "BA3 agricultural work settles", $"{before} -> {farm.Farm}");
        var former = AiCityDivision.For(w, frontier);
        rival.OwnerFactionId = 0;
        Assert(former?.Front == true && AiCityDivision.For(w, frontier)?.Front == false,
            "BA3 vacant neighbor is not an enemy front", "");
        farm.Food = 200;
        farm.MarketLevel = 4;
        Assert(AiCityDivision.For(w, farm)?.Role == AiCityRole.Commerce &&
            CityDevelopmentDirectionRules.Choose(w, farm) == CityDevelopmentDirection.Agriculture,
            "BA3 local famine overrides commercial specialty", "");
        f.DomesticPolicy = DomesticPolicy.Defense;
        Assert(AiCityDivision.For(w, capital) == null, "BA3 explicit policy opt-out", "");
    }
}
