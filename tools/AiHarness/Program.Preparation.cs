using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunPreparationTests()
    {
        static WorldState Setup(bool visible = true)
        {
            var w = TestHelpers.World(201, 1);
            w.Cities.Add(TestHelpers.City(1, "Front", 1, 3000, 400, 2200, [101], [2, 3]));
            w.Cities.Add(TestHelpers.City(2, "Target", 2, 500, 500, 1600, [201], [1]));
            w.Cities.Add(TestHelpers.City(3, "Rear", 1, 2000, 4000, 1800, [103], [1]));
            w.Officers.Add(TestHelpers.Officer(101, "Lord", 1));
            w.Officers.Add(TestHelpers.Officer(201, "Enemy", 2));
            w.Officers.Add(TestHelpers.Officer(103, "Advisor", 3, intelligence: 99));
            w.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101, 103]));
            w.Factions.Add(TestHelpers.Faction(2, "Enemy", false, 201, [201]));
            w.Factions[0].DomesticPolicy = DomesticPolicy.Balanced;
            if (visible) w.UpsertCityIntel(1, 2, 4);
            return w;
        }

        var world = Setup();
        // This case asserts exact delivery. Bandit losses are covered by the caravan suite.
        world.GetCity(1)!.Defense = world.GetCity(3)!.Defense = CaravanRoadRiskRules.DefenseSafetyThreshold;
        var services = CreateServices(world);
        var faction = world.Factions[0];
        services.Ai.RunFactionAppointmentDecisions(1);
        Assert(faction.Preparation is { SourceCityId: 1, TargetCityId: 2, TargetOwnerId: 2 },
            "Choose a staging city and objective", "2200 vs 1600");
        services.Ai.RunSingleCityDecision(1, 3);
        var move = world.PendingCommands.SingleOrDefault(c => c.Type == CommandType.Move);
        Assert(move is { SourceCityId: 3, TargetCityId: 1, TroopsToSend: 800, FoodToSend: > 100 },
            "Concentrate troops and grain despite smaller donor", $"{move?.TroopsToSend} troops {move?.FoodToSend} food");
        services.Ai.RunSingleCityDecision(1, 1);
        Assert(!world.PendingCommands.Any(c => c.Type == CommandType.Attack), "Wait for delivery", "not yet supplied");
        // The staging post borders an enemy. Exercise the no-ambush branch for this exact cargo.
        if (move != null)
            world.RandomSeed = Enumerable.Range(1, 500).First(seed =>
            {
                world.RandomSeed = seed;
                return !CaravanRoadRiskRules.Resolve(world, world.GetCity(3)!, world.GetCity(1)!,
                    move.TroopAllocation, move.FoodToSend + move.GoldToSend).EncounteredBandits;
            });
        services.Turn.ResolvePendingCommands(services.Resolver);
        services.Turn.AdvanceMonth();
        Assert(world.Cities[0].Troops >= 3000 && world.Cities[2].Troops >= 1000 && world.Cities[0].Food >= 500,
            "Real shipment arrives with garrison intact", $"{world.Cities[0].Troops} / {world.Cities[0].Food}");
        services.Ai.RunFactionAppointmentDecisions(1);
        services.Ai.RunSingleCityDecision(1, 1);
        Assert(faction.Preparation == null && world.PendingCommands.Any(c => c.Type == CommandType.Attack && c.TargetCityId == 2),
            "Launch after delivery and retire plan", $"troops={world.Cities[0].Troops}");

        world = Setup(false);
        world.Cities[0].Food = 3000;
        world.Cities[0].Troops = world.Cities[0].InfantryTroops = 1700;
        services = CreateServices(world);
        services.Ai.RunFactionAppointmentDecisions(1);
        services.Ai.RunSingleCityDecision(1, 1);
        Assert(world.PendingCommands.Any(c => c.Type == CommandType.Spy && c.TargetCityId == 2 &&
            c.SpyActionType == SpyActionType.Reconnaissance), "Scout below ordinary threshold", "1700 troops");

        world = Setup();
        world.Cities[0].Food = 3000;
        services = CreateServices(world);
        services.Ai.RunFactionAppointmentDecisions(1);
        services.Ai.RunSingleCityDecision(1, 1);
        Assert(world.PendingCommands.Any(c => c.Type == CommandType.Recruit && c.SourceCityId == 1),
            "Recruit beyond ordinary target", "2200 troops");

        world = Setup();
        services = CreateServices(world);
        services.Ai.RunFactionAppointmentDecisions(1);
        world.PendingCommands.Add(new PendingCommandData { Type = CommandType.Move, ActorFactionId = 1,
            SourceCityId = 4, TargetCityId = 1, TroopsToSend = 700, FoodToSend = 200, IsTraveling = true });
        services.Ai.RunSingleCityDecision(1, 3);
        move = world.PendingCommands.FirstOrDefault(c => c.Type == CommandType.Move && c.SourceCityId == 3);
        Assert(move is { TroopsToSend: 102, FoodToSend: 50 }, "Subtract expected deliveries",
            $"{move?.TroopsToSend} troops {move?.FoodToSend} food");

        world = Setup();
        world.Cities[1].Defense = 80;
        world.Cities[2].SiegeWorkshopLevel = 1;
        world.Cities[2].RamCount = 1;
        services = CreateServices(world);
        services.Ai.RunFactionAppointmentDecisions(1);
        world.Factions[0].ChiefStrategistOfficerId = 103;
        services.Ai.RunSingleCityDecision(1, 3);
        Assert(world.PendingCommands.Any(c => c.Type == CommandType.Move && c.TargetCityId == 1 &&
            c.SiegeEngineAllocation.Ram == 1), "Dispatch ram against known walls", "defense 80");

        foreach (var strength in new[] { 100, 9000 })
        {
            world = Setup(false);
            world.Cities[1].InfantryTroops = strength;
            world.Cities[1].Defense = strength == 100 ? 10 : 99;
            world.Cities[2].SiegeWorkshopLevel = 1;
            world.Cities[2].RamCount = 1;
            services = CreateServices(world);
            services.Ai.RunFactionAppointmentDecisions(1);
            world.Factions[0].ChiefStrategistOfficerId = 103;
            services.Ai.RunSingleCityDecision(1, 3);
            Assert(world.Factions[0].Preparation?.TargetCityId == 2 && world.PendingCommands.Any(c =>
                c.Type == CommandType.Move && c.TroopsToSend == 800 && c.SiegeEngineAllocation.Ram == 0),
                "Ignore hidden strength and walls", $"hidden={strength}");
        }
        world = Setup();
        world.Cities[2].InfantryTroops = 1000;
        world.Cities[2].Food = 500;
        services = CreateServices(world);
        services.Ai.RunFactionAppointmentDecisions(1);
        services.Ai.RunSingleCityDecision(1, 3);
        Assert(!world.PendingCommands.Any(c => c.Type == CommandType.Move), "Keep donor reserves", "1000 troops, 500 food");

        world = Setup();
        world.Factions[0].IsPlayer = true;
        services = CreateServices(world);
        services.Ai.RunFactionAppointmentDecisions(1);
        Assert(world.Factions[0].Preparation == null, "Leave player orders manual", "player");

        foreach (var reason in new[] { "truce", "owner", "road", "expiry", "overwhelming" })
        {
            world = Setup();
            services = CreateServices(world);
            services.Ai.RunFactionAppointmentDecisions(1);
            switch (reason)
            {
                case "truce":
                    var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(world, 1, 2);
                    relation.Status = DiplomacyStatusType.Truce;
                    relation.RemainingMonths = 2;
                    break;
                case "owner": world.Cities[1].OwnerFactionId = 0; break;
                case "road": world.Cities[0].ConnectedCityIds.Remove(2); break;
                case "expiry": world.Month += 5; break;
                case "overwhelming": world.Cities[1].InfantryTroops = 9000; break;
            }
            services.Ai.RunFactionAppointmentDecisions(1);
            Assert(world.Factions[0].Preparation == null, "Cancel without immediate restart", reason);
        }
    }
}
