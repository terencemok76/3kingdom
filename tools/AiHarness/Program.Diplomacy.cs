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
    private static void RunAiAttackTreatyTest()
    {
        foreach (var status in new[] { DiplomacyStatusType.Alliance, DiplomacyStatusType.Truce, DiplomacyStatusType.Neutral })
        {
            var world = TestHelpers.World();
            world.Cities.Add(TestHelpers.City(1, "StrongCity", 1, 2000, 5000, 9000, new[] { 101 }, new[] { 2 }));
            world.Cities.Add(TestHelpers.City(2, "WeakCity", 2, 1000, 1000, 300, new[] { 201 }, new[] { 1 }));
            world.Officers.Add(TestHelpers.Officer(101, "Attacker", 1));
            world.Officers.Add(TestHelpers.Officer(201, "Neighbor", 2));
            world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, new[] { 101 }));
            world.Factions.Add(TestHelpers.Faction(2, "Neighbor", false, 201, new[] { 201 }));
            var relation = new DiplomacyRelationData { FactionAId = 1, FactionBId = 2, Status = status, RemainingMonths = 12, RelationScore = 100 };
            world.DiplomacyRelations.Add(relation);

            _ = CreateServices(world).Ai.RunSingleCityDecision(1, 1);

            var attacked = world.PendingCommands.Any(command => command.Type == CommandType.Attack && command.TargetCityId == 2);
            Assert(attacked == (status == DiplomacyStatusType.Neutral), "AI respects attack treaties", $"status={status}, attacked={attacked}");
            if (status != DiplomacyStatusType.Neutral)
                Assert(relation.Status == status && relation.RemainingMonths == 12, "AI preserves treaty", $"status={status}");
        }
    }

    private static void RunDefensivePactTests()
    {
        RunBalanceOfPowerTests();
        foreach (var scenario in new[] { "shared", "aligned", "hostile", "protected", "no envoy" })
        {
            var world = TestHelpers.World(month: 2);
            int[] rear = scenario == "no envoy" ? [] : [102];
            world.Cities.Add(TestHelpers.City(1, "Rear", 1, 900, 900, 1400, rear, [2]));
            world.Cities.Add(TestHelpers.City(2, "Border", 1, 2000, 5000, 9000, [101], [1, 3]));
            world.Cities.Add(TestHelpers.City(3, "Threat", 2, 900, 900, 2000, [201], [2, 4, 5, 6, 7]));
            for (var id = 4; id <= 6; id++)
                world.Cities.Add(TestHelpers.City(id, "Interior", 2, 900, 900, 1000, [], [3]));
            world.Cities.Add(TestHelpers.City(7, "Partner", 3, 900, 900, 1000, [301], [3]));
            foreach (var city in world.Cities)
                foreach (var id in city.OfficerIds)
                    world.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", city.Id, charm: 90));
            world.Factions.Add(TestHelpers.Faction(1, "Small", false, 101, rear.Append(101).ToArray()));
            world.Factions.Add(TestHelpers.Faction(2, "Large", false, 201, [201]));
            world.Factions.Add(TestHelpers.Faction(3, "Third", false, 301, [301]));
            if (scenario is "aligned" or "protected")
                world.DiplomacyRelations.Add(new DiplomacyRelationData { FactionAId = scenario == "aligned" ? 2 : 1,
                    FactionBId = scenario == "aligned" ? 3 : 2, Status = DiplomacyStatusType.Alliance, RemainingMonths = 4 });
            if (scenario == "hostile")
                world.DiplomacyRelations.Add(new DiplomacyRelationData { FactionAId = 1, FactionBId = 3, RelationScore = -20 });

            var services = CreateServices(world);
            services.Ai.RunSingleCityDecision(1, 1);
            var proposals = world.PendingCommands.Where(c => c.Type == CommandType.Diplomacy &&
                c.DiplomacyActionType is DiplomacyActionType.Alliance or DiplomacyActionType.Truce).ToList();
            var alliance = scenario == "shared";
            Assert(scenario is "protected" or "no envoy" ? proposals.Count == 0 :
                proposals.Count == 1 && proposals[0].OfficerIds.SequenceEqual(new[] { 102 }) &&
                proposals[0].TargetFactionId == (alliance ? 3 : 2) && proposals[0].DurationMonths == (alliance ? 4 : 3) &&
                proposals[0].DiplomacyActionType == (alliance ? DiplomacyActionType.Alliance : DiplomacyActionType.Truce) &&
                (world.GetDiplomacyRelation(1, proposals[0].TargetFactionId)?.RemainingMonths ?? 0) == 0,
                $"Rear city diplomacy {scenario}", string.Join(",", proposals.Select(c => $"{c.DiplomacyActionType}/{c.TargetFactionId}/{c.DurationMonths}")));
            if (scenario is not ("aligned" or "no envoy")) continue;
            services.Ai.RunSingleCityDecision(1, 2);
            if (scenario == "no envoy")
            {
                // The ruler can lead an attack but cannot serve as an envoy.
                Assert(world.PendingCommands.Any(c => c.SourceCityId == 2 && c.Type == CommandType.Attack && c.TargetCityId == 3),
                    "Border can attack without a pending truce", scenario);
                continue;
            }
            Assert(!world.PendingCommands.Any(c => c.SourceCityId == 2 &&
                ((c.Type == CommandType.Attack && c.TargetCityId == 3) ||
                 (c.Type == CommandType.Diplomacy && c.TargetFactionId == 2))),
                "Border respects pending truce", scenario);
        }
    }

    private static void RunAiDefensiveDiplomacyTruceTest()
    {
        var world = TestHelpers.World();
        world.UpsertCityIntel(1, 2, 3);
        world.Cities.Add(TestHelpers.City(1, "AiBorderCity", 1, 900, 900, 1400, new[] { 101, 102 }, new[] { 2 }));
        world.Cities.Add(TestHelpers.City(2, "ThreatCity", 2, 1000, 1000, 2300, new[] { 201 }, new[] { 1 }));
        world.Officers.Add(TestHelpers.Officer(101, "AiRuler", 1, charm: 80, intelligence: 72));
        world.Officers.Add(TestHelpers.Officer(102, "Diplomat", 1, charm: 92, intelligence: 78));
        world.Officers.Add(TestHelpers.Officer(201, "Enemy", 2, combat: 85));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "Enemy", false, 201, new[] { 201 }));
        var services = CreateServices(world);

        _ = services.Ai.RunSingleCityDecision(1, 1);

        var pending = world.PendingCommands.SingleOrDefault(command =>
            command.Type == CommandType.Diplomacy &&
            command.DiplomacyActionType == DiplomacyActionType.Truce &&
            command.ActorFactionId == 1 &&
            command.TargetFactionId == 2);
        Assert(pending != null, "AI defensive diplomacy truce", $"pending={(pending != null ? 1 : 0)}");
    }

    private static void RunAiDiplomacyGiftTest()
    {
        var world = TestHelpers.World();
        // Keep food in the no-trade range regardless of monthly merchant availability.
        world.Cities.Add(TestHelpers.City(1, "AiRichCity", 1, 800, 2000, 900, new[] { 101, 102 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "OtherCity", 2, 1000, 1000, 1100, new[] { 201 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "AiRuler", 1, charm: 80, intelligence: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Diplomat", 1, charm: 95, intelligence: 82));
        world.Officers.Add(TestHelpers.Officer(201, "Other", 2));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "Other", false, 201, new[] { 201 }));
        var services = CreateServices(world);

        _ = services.Ai.RunSingleCityDecision(1, 1);

        var pending = world.PendingCommands.SingleOrDefault(command =>
            command.Type == CommandType.Diplomacy &&
            command.DiplomacyActionType == DiplomacyActionType.Gift &&
            command.ActorFactionId == 1 &&
            command.TargetFactionId == 2 &&
            command.GoldToSend == 200);
        Assert(pending != null, "AI diplomacy gift baseline", $"pending={(pending != null ? 1 : 0)}");
    }

    private static void RunAiDiplomacyAllianceTest()
    {
        var world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(1, "AiCity", 1, 450, 700, 900, new[] { 101, 102 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "FriendlyOtherCity", 2, 1000, 1000, 1000, new[] { 201 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "AiRuler", 1, charm: 80, intelligence: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Diplomat", 1, charm: 94, intelligence: 84));
        world.Officers.Add(TestHelpers.Officer(201, "OtherRuler", 2, charm: 75));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "Other", false, 201, new[] { 201 }));
        world.DiplomacyRelations.Add(new DiplomacyRelationData
        {
            FactionAId = 1,
            FactionBId = 2,
            Status = DiplomacyStatusType.Neutral,
            RemainingMonths = 0,
            TrustFromAToB = 55,
            RelationScore = 36
        });
        var services = CreateServices(world);

        _ = services.Ai.RunSingleCityDecision(1, 1);

        var pending = world.PendingCommands.SingleOrDefault(command =>
            command.Type == CommandType.Diplomacy &&
            command.DiplomacyActionType == DiplomacyActionType.Alliance &&
            command.ActorFactionId == 1 &&
            command.TargetFactionId == 2);
        Assert(pending != null, "AI diplomacy alliance baseline", $"pending={(pending != null ? 1 : 0)}");
    }

    private static void RunAiDiplomacyDemandTest()
    {
        var world = TestHelpers.World();
        world.UpsertCityIntel(1, 2, 3);
        // With no border, a 6,400 troop lead gives threat 55, below the surrender threshold.
        world.Cities.Add(TestHelpers.City(1, "AiCity", 1, 700, 2000, 7200, new[] { 101, 102 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "WeakTargetCity", 2, 900, 900, 800, new[] { 201 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "AiRuler", 1, charm: 80, intelligence: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Diplomat", 1, charm: 95, intelligence: 84));
        world.Officers.Add(TestHelpers.Officer(201, "WeakRuler", 2, charm: 65));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "WeakTarget", false, 201, new[] { 201 }));
        var services = CreateServices(world);

        _ = services.Ai.RunSingleCityDecision(1, 1);

        var pending = world.PendingCommands.SingleOrDefault(command =>
            command.Type == CommandType.Diplomacy &&
            command.DiplomacyActionType == DiplomacyActionType.Demand &&
            command.ActorFactionId == 1 &&
            command.TargetFactionId == 2 &&
            command.GoldToSend == 200);
        Assert(pending != null, "AI diplomacy demand baseline", $"pending={(pending != null ? 1 : 0)}");
    }

    private static void RunAiDiplomacyBreakPactTest()
    {
        var world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(1, "AiCity", 1, 450, 700, 2600, new[] { 101, 102 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "FormerAllyCity", 2, 900, 900, 900, new[] { 201 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "AiRuler", 1, charm: 80, intelligence: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Diplomat", 1, charm: 94, intelligence: 84));
        world.Officers.Add(TestHelpers.Officer(201, "FormerAllyRuler", 2, charm: 75));
        world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "FormerAlly", false, 201, new[] { 201 }));
        world.DiplomacyRelations.Add(new DiplomacyRelationData
        {
            FactionAId = 1,
            FactionBId = 2,
            Status = DiplomacyStatusType.Alliance,
            RemainingMonths = 4,
            TrustFromAToB = 35,
            RelationScore = 0
        });
        var services = CreateServices(world);

        _ = services.Ai.RunSingleCityDecision(1, 1);

        var pending = world.PendingCommands.SingleOrDefault(command =>
            command.Type == CommandType.Diplomacy &&
            command.DiplomacyActionType == DiplomacyActionType.BreakPact &&
            command.ActorFactionId == 1 &&
            command.TargetFactionId == 2);
        Assert(pending != null, "AI diplomacy break pact baseline", $"pending={(pending != null ? 1 : 0)}");
    }

    private static void RunDiplomacyDemandScheduleTest()
    {
        var world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 600, 700, 900, new[] { 101, 102 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "TargetCity", 2, 900, 800, 1000, new[] { 201 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "Ruler", 1, charm: 80, intelligence: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Envoy", 1, charm: 92, intelligence: 78));
        world.Officers.Add(TestHelpers.Officer(201, "TargetRuler", 2, charm: 70));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "Target", false, 201, new[] { 201 }));
        var services = CreateServices(world);

        var result = services.Resolver.Execute(new CommandRequest
        {
            Type = CommandType.Diplomacy,
            ActorFactionId = 1,
            SourceCityId = 1,
            TargetFactionId = 2,
            DiplomacyActionType = DiplomacyActionType.Demand,
            GoldToSend = 200,
            FoodToSend = 300,
            HorsesToSend = 40,
            OfficerIds = new List<int> { 102 }
        });

        var pending = world.PendingCommands.SingleOrDefault(command =>
            command.Type == CommandType.Diplomacy &&
            command.DiplomacyActionType == DiplomacyActionType.Demand &&
            command.ActorFactionId == 1 &&
            command.TargetFactionId == 2 &&
            command.GoldToSend == 200 &&
            command.FoodToSend == 300 &&
            command.HorsesToSend == 40);
        Assert(result.Success, "Diplomacy demand schedules", $"success={result.Success}");
        Assert(pending != null, "Diplomacy demand pending command", $"pending={(pending != null ? 1 : 0)}");
    }

    private static void RunDiplomacyGiftScheduleTest()
    {
        var world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 1200, 2200, 900, new[] { 101, 102 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "TargetCity", 2, 900, 800, 1000, new[] { 201 }, Array.Empty<int>()));
        world.GetCity(1)!.Horses = 120;
        world.Officers.Add(TestHelpers.Officer(101, "Ruler", 1, charm: 80, intelligence: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Envoy", 1, charm: 92, intelligence: 78));
        world.Officers.Add(TestHelpers.Officer(201, "TargetRuler", 2, charm: 70));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "Target", false, 201, new[] { 201 }));
        var services = CreateServices(world);

        var result = services.Resolver.Execute(new CommandRequest
        {
            Type = CommandType.Diplomacy,
            ActorFactionId = 1,
            SourceCityId = 1,
            TargetFactionId = 2,
            DiplomacyActionType = DiplomacyActionType.Gift,
            GoldToSend = 200,
            FoodToSend = 500,
            HorsesToSend = 30,
            OfficerIds = new List<int> { 102 }
        });

        var sourceCity = world.GetCity(1)!;
        var pending = world.PendingCommands.SingleOrDefault(command =>
            command.Type == CommandType.Diplomacy &&
            command.DiplomacyActionType == DiplomacyActionType.Gift &&
            command.ActorFactionId == 1 &&
            command.TargetFactionId == 2 &&
            command.GoldToSend == 200 &&
            command.FoodToSend == 500 &&
            command.HorsesToSend == 30);
        Assert(result.Success, "Diplomacy gift schedules", $"success={result.Success}");
        Assert(pending != null, "Diplomacy gift pending command", $"pending={(pending != null ? 1 : 0)}");
        Assert(sourceCity.Gold == 1000 && sourceCity.Food == 1700 && sourceCity.Horses == 90, "Diplomacy gift reserves resources", $"gold={sourceCity.Gold}, food={sourceCity.Food}, horses={sourceCity.Horses}");
    }

    private static void RunDiplomacyBreakPactResolutionTest()
    {
        var world = TestHelpers.World();
        world.Cities.Add(TestHelpers.City(1, "PlayerCity", 1, 600, 700, 900, new[] { 101, 102 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "TargetCity", 2, 900, 800, 1000, new[] { 201 }, Array.Empty<int>()));
        world.Officers.Add(TestHelpers.Officer(101, "Ruler", 1, charm: 80, intelligence: 70));
        world.Officers.Add(TestHelpers.Officer(102, "Envoy", 1, charm: 92, intelligence: 78));
        world.Officers.Add(TestHelpers.Officer(201, "TargetRuler", 2, charm: 70));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "Target", false, 201, new[] { 201 }));
        world.DiplomacyRelations.Add(new DiplomacyRelationData
        {
            FactionAId = 1,
            FactionBId = 2,
            Status = DiplomacyStatusType.Alliance,
            RemainingMonths = 4,
            RelationScore = 40
        });
        var services = CreateServices(world);

        var scheduled = services.Resolver.Execute(new CommandRequest
        {
            Type = CommandType.Diplomacy,
            ActorFactionId = 1,
            SourceCityId = 1,
            TargetFactionId = 2,
            DiplomacyActionType = DiplomacyActionType.BreakPact,
            OfficerIds = new List<int> { 102 }
        });
        var resolved = services.Turn.ResolvePendingCommands(services.Resolver).Single();
        var relation = world.GetDiplomacyRelation(1, 2)!;

        Assert(scheduled.Success, "Diplomacy break pact schedules", $"success={scheduled.Success}");
        Assert(resolved.Success, "Diplomacy break pact resolves", $"success={resolved.Success}");
        Assert(relation.Status == DiplomacyStatusType.Neutral && relation.RemainingMonths == 0, "Diplomacy break pact clears treaty", $"status={relation.Status}, months={relation.RemainingMonths}");
    }
}
