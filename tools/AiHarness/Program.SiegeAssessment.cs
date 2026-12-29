using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestSiegeAssessment(Func<WorldState> scenario, Func<WorldState, int> attack)
    {
        var w = scenario();
        var home = w.GetCity(1)!;
        var target = w.GetCity(2)!;
        target.InfantryTroops = 1800;
        target.Defense = 50;
        List<AttackOfficerDeploymentData> units = [new() { OfficerId = 11, TroopCount = 2000, TroopType = TroopType.Infantry }];
        int marginal = AiSiegeAssessment.Score(w, home, target, units);
        units[0].TroopCount = 3000;
        int favorable = AiSiegeAssessment.Score(w, home, target, units);
        Assert(marginal < 0 && favorable > 0 && target.Troops == 1800 && home.Troops == 4000 &&
            w.RecentAutoDefeats.Count == 0, "BA8 preview changes with strength and has no side effects", $"{marginal}/{favorable}");
        w.GetOfficer(21)!.Strength = 99;
        Assert(AiSiegeAssessment.Score(w, home, target, units) == favorable, "BA8 preview ignores private officer stats", "");
        w.CityIntelRecords.Clear();
        Assert(AiSiegeAssessment.Score(w, home, target, units) == 0, "BA8 no hidden garrison forecast", "");
        w.UpsertCityIntel(1, 2, 3);
        int chosen = attack(w);
        var order = w.PendingCommands.FirstOrDefault(c => c.Type == CommandType.Attack);
        Assert(chosen == 2 && order != null && order.TroopsToSend > 4000 * 2 / 3 &&
            order.TroopsToSend <= 3000 && home.Troops >= 1000, "BA8 concentrate while retaining garrison",
            $"sent={order?.TroopsToSend}, left={home.Troops}");
        w = scenario();
        target = w.GetCity(2)!;
        target.InfantryTroops = 1800;
        target.Defense = 50;
        for (int id = 6; id <= 9; id++) w.Cities.Add(TestHelpers.City(id, "Empty", 0, 0, 0, 0, [], []));
        Assert(attack(w) == 2 && w.PendingCommands.Single(c => c.Type == CommandType.Attack).TroopsToSend <= 4000 * 2 / 3,
            "BA8 open map maintains original cap", "");
        w = scenario();
        target = w.GetCity(2)!;
        target.InfantryTroops = 2400;
        target.Defense = 100;
        w.RecentAutoDefeats.Add(new(QuestRules.Date(w) - 3, 1, 1, 2, 2, false));
        Assert(attack(w) == 0, "BA8 defer projected failed repeat", "");

        var resolver = new CombatResolver();
        var field = TestHelpers.World();
        var a = TestHelpers.City(1, "A", 1, 500, 500, 1000, [], []);
        var b = TestHelpers.City(2, "B", 2, 500, 500, 1000, [], []);
        b.Defense = 0;
        var equal = resolver.Resolve(field, a, b, 1000, attackingAllocation: new() { Infantry = 1000 });
        Assert(!equal.AttackerWon && equal.AttackerLosses == equal.DefenderLosses,
            "BA8 equal formations do not get free pursuit", $"{equal.AttackerLosses}/{equal.DefenderLosses}");
        b.Defense = 100;
        var fortified = resolver.Resolve(field, a, b, 1000, attackingAllocation: new() { Spearman = 1000 },
            defendingAllocation: new() { Cavalry = 1000 });
        Assert(!fortified.AttackerWon, "BA8 counter alone cannot break a fortress", "");
        w = scenario();
        home = w.GetCity(1)!;
        home.Loyalty = 30;
        var game = CreateServices(w);
        game.Ai.RunSingleCityDecision(1, 1);
        var aid = w.PendingCommands.SingleOrDefault(c => c.Type == CommandType.CivilRelief);
        Assert(aid?.GoldToSend == 200 && home.Gold == 2800 && home.Loyalty == 30,
            "BA8 pay for civil recovery before launching a new assault", $"gold={home.Gold}");
        game.Turn.ResolvePendingCommands(game.Resolver);
        Assert(home.Loyalty == 50, "BA8 relief settles through normal rules", $"loyalty={home.Loyalty}");
        w = scenario();
        home = w.GetCity(1)!;
        home.Loyalty = 30;
        home.Gold = home.Food = 100;
        attack(w);
        Assert(!w.PendingCommands.Any(c => c.Type == CommandType.CivilRelief), "BA8 no relief from protected reserves", "");
    }
}
