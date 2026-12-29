using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestMilitaryFronts()
    {
        static WorldState Scenario()
        {
            var w = TestHelpers.World(201, 1);
            w.Cities.AddRange([
                TestHelpers.City(3, "Rear", 1, 3000, 3000, 2500, [13], [1]),
                TestHelpers.City(1, "Main", 1, 3000, 4000, 4000, [11], [2, 3, 4]),
                TestHelpers.City(2, "Target", 2, 2000, 3000, 900, [21], [1]),
                TestHelpers.City(4, "Wing", 1, 3000, 3000, 2200, [14], [1, 5]),
                TestHelpers.City(5, "Enemy", 2, 2000, 3000, 1200, [25], [4])]);
            foreach (var c in w.Cities)
                foreach (var id in c.OfficerIds) w.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", c.Id));
            w.GetOfficer(11)!.Ambition = 90;
            w.Factions.AddRange([TestHelpers.Faction(1, "AI", false, 11, [11, 13, 14]),
                TestHelpers.Faction(2, "Player", true, 21, [21, 25])]);
            w.UpsertCityIntel(1, 2, 5);
            AiNationalPlanning.Review(w, w.GetFaction(1)!);
            return w;
        }
        static int Attack(WorldState w)
        {
            CreateServices(w).Ai.RunSingleCityDecision(1, 1);
            return w.PendingCommands.FirstOrDefault(p => p.ActorFactionId == 1 && p.SourceCityId == 1 &&
                p.Type == CommandType.Attack)?.TargetCityId ?? 0;
        }
        static WorldState SecondFront(bool scout, bool exposed)
        {
            var w = Scenario();
            w.PendingCommands.Add(new() { ActorFactionId = 1, SourceCityId = 4, TargetCityId = 5, Type = CommandType.Attack });
            if (!scout) w.CityIntelRecords.Clear();
            if (exposed) w.GetCity(4)!.Food = 100;
            return w;
        }
        TestStrategicMemory(Scenario, Attack);
        TestSiegeAssessment(Scenario, Attack);
        TestJointOffensive(Scenario);
        var w = Scenario();
        Assert(AiFronts.CityOrder(w, 1).First() == 1 && Attack(w) == 2, "BA4 main effort gets first decision", "");
        Assert(Attack(SecondFront(true, false)) == 2 && Attack(SecondFront(false, false)) == 0 &&
            Attack(SecondFront(true, true)) == 0, "BA4 second front needs intel and supplied border", "");
        w = Scenario();
        var home = w.GetCity(1)!;
        home.Food = 650;
        var game = CreateServices(w);
        game.Ai.RunFactionAppointmentDecisions(1);
        Assert(w.GetFaction(1)!.Preparation is { SourceCityId: 1, TargetCityId: 2 } && Attack(w) == 0,
            "BA4 wait for two months of provisions even with ample troops", "");
        // The main city's full decision can acquire food. Isolate the donor's 50-unit shortfall.
        w = Scenario();
        home = w.GetCity(1)!;
        home.Food = 650;
        game = CreateServices(w);
        game.Ai.RunFactionAppointmentDecisions(1);
        game.Ai.RunSingleCityDecision(1, 3);
        Assert(w.PendingCommands.Any(p => p.Type == CommandType.Move && p.TargetCityId == 1 && p.FoodToSend == 50),
            "BA4 ship only staging food gap", $"food={home.Food},prep={w.GetFaction(1)!.Preparation?.TargetCityId}, " +
                string.Join(",", w.PendingCommands.Select(p => $"{p.Type}/{p.SourceCityId}->{p.TargetCityId}/{p.FoodToSend}/{p.TroopsToSend}/{p.OfficerIds.Count}")));
        static WorldState Flanks(bool scout, int troops)
        {
            var map = Scenario();
            var city = map.GetCity(1)!;
            foreach (var id in new[] { 6, 7 })
            {
                city.ConnectedCityIds.Add(id);
                map.Cities.Add(TestHelpers.City(id, "Flank", 2, 2000, 2000, troops, [], [1]));
                if (scout) map.UpsertCityIntel(1, id, 3);
            }
            return map;
        }
        Assert(Attack(Flanks(true, 3000)) == 0 && Attack(Flanks(false, 3000)) == 2 &&
            Attack(Flanks(false, 30000)) == 2, "BA4 two visible flanks combine, hidden numbers do not leak", "");
        w = Scenario();
        w.GetCity(1)!.ConnectedCityIds.Add(5);
        w.GetCity(5)!.ConnectedCityIds.Add(1);
        w.GetCity(5)!.InfantryTroops = 400;
        w.GetCity(5)!.Defense = 15;
        w.UpsertCityIntel(1, 5, 2);
        Assert(Attack(w) == 5, "BA4 seize scouted weak point over normal objective", "");
        w = Scenario();
        w.BattleReports.Add(new() { Year = 200, Month = 12, SourceCityId = 1, TargetCityId = 2,
            AttackerFactionId = 1, DefenderFactionId = 2, WinnerFactionId = 2, AttackerCommittedTroops = 2000,
            AttackerLostTroops = 1200 });
        Assert(AiFronts.RestMonths(w, w.GetCity(1)!) == 2 && Attack(w) == 0 &&
            AiFronts.RestMonths(w, w.GetCity(4)!) == 0, "BA4 defeat across December rests only its source", "");
        // Settle the non-combat orders issued during rest before the next decision.
        var recovery = CreateServices(w);
        for (int i = 0; i < 2; i++)
        {
            recovery.Turn.ResolvePendingCommands(recovery.Resolver);
            recovery.Turn.AdvanceMonth();
            recovery.Turn.ApplyMonthlyEconomy();
        }
        AiNationalPlanning.Review(w, w.GetFaction(1)!);
        Assert(AiFronts.RestMonths(w, w.GetCity(1)!) == 0 && Attack(w) == 2,
            "BA4 return to operations after heavy loss", $"month={w.Month}, orders={string.Join(',', w.PendingCommands.Select(p => p.Type))}, jobs={w.InternalAffairsSchedules.Count}");
        w = Scenario();
        var battle = new ActiveBattleCampaignData { Id = 1, Stage = CampaignStage.CityBattle,
            SourceCityId = 5, TargetCityId = 4, AttackerFactionId = 2, DefenderFactionId = 1 };
        battle.Teams.Add(new() { OfficerId = 25, FactionId = 2, Side = CampaignBattleSide.Attacker, ActiveTroops = 2000 });
        battle.Teams.Add(new() { OfficerId = 14, FactionId = 1, Side = CampaignBattleSide.Defender, ActiveTroops = 1400 });
        w.ActiveBattleCampaigns.Add(battle);
        Assert(AiFronts.UnderPressure(w, 1) && Attack(w) == 0 && battle.Reinforcements.Count == 1 &&
            AiFronts.Incoming(battle, CampaignBattleSide.Defender) == 1100 && w.GetCity(1)!.Troops == 2900,
            "BA4 send real relief before attacking and retain defenders", "");
        var before = w.GetCity(3)!.Troops;
        CreateServices(w).Ai.RunSingleCityDecision(1, 3);
        Assert(!AiFronts.UnderPressure(w, 1) && battle.Reinforcements.Count == 1 && w.GetCity(3)!.Troops == before,
            "BA4 no second relief when inbound troops cover the gap", "");
        if (battle.Reinforcements.FirstOrDefault() is { } order)
        {
            order.Status = ReinforcementStatus.Reserve;
            var unit = order.Teams.First();
            unit.Location = CampaignTeamLocation.Field;
            battle.Teams.Add(unit);
            Assert(AiFronts.Incoming(battle, CampaignBattleSide.Defender) == 0 &&
                AiFronts.Strength(battle, CampaignBattleSide.Defender) == 2500,
                "BA4 partial reinforcement deployment counted once", "");
        }
        w = Scenario();
        battle.Reinforcements.Clear();
        battle.Teams.RemoveAll(t => t.OfficerId == 11);
        w.ActiveBattleCampaigns.Add(battle);
        w.GetCity(1)!.Food = 500;
        Assert(Attack(w) == 0 && battle.Reinforcements.Count == 0, "BA4 no relief from depleted stores", "");
        w = Scenario();
        w.GetCity(1)!.InfantryTroops = 1700;
        w.ActiveBattleCampaigns.Add(battle);
        Assert(Attack(w) == 0 && battle.Reinforcements.Count == 0, "BA4 retain home garrison when besieged elsewhere", "");
        w = Scenario();
        w.PendingCommands.Add(new() { ActorFactionId = 2, SourceCityId = 2, TargetCityId = 1, Type = CommandType.Attack });
        Assert(Attack(w) == 2, "BA4 never read opposing private attacks", "");
    }
}
