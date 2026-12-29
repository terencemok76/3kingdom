using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunExpansionTests()
    {
        TestMilitaryFronts();
        static WorldState Setup(int troops = 4000, int defenders = 800, bool visible = true)
        {
            var world = TestHelpers.World(year: 201, month: 1);
            world.Cities.Add(TestHelpers.City(1, "Base", 1, 3000, 4000, troops, [101], [2]));
            world.Cities.Add(TestHelpers.City(2, "Target", 2, 500, 500, defenders, [201], [1]));
            world.Officers.Add(TestHelpers.Officer(101, "Lord", 1));
            world.Officers.Add(TestHelpers.Officer(201, "Other", 2));
            world.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101]));
            world.Factions.Add(TestHelpers.Faction(2, "Other", false, 201, [201]));
            world.Factions[0].DomesticPolicy = DomesticPolicy.Balanced;
            if (visible) world.UpsertCityIntel(1, 2, 4);
            return world;
        }

        static PendingCommandData? Attack(WorldState world)
        {
            CreateServices(world).Ai.RunSingleCityDecision(1, 1);
            return world.PendingCommands.SingleOrDefault(c => c.Type == CommandType.Attack && c.SourceCityId == 1);
        }

        var bold = Setup(3000, 1600);
        var cautious = Setup(3000, 1600);
        foreach (var scenario in new[] { bold, cautious })
        {
            scenario.Factions[0].DomesticPolicy = DomesticPolicy.Auto;
            scenario.Officers[0].Ambition = 55;
        }
        bold.Officers[0].ActionPersonality = OfficerActionPersonality.Bold;
        cautious.Officers[0].ActionPersonality = OfficerActionPersonality.Conservative;
        Assert(Attack(bold) != null && Attack(cautious) == null, "BA1 same frontier different real attack orders", "");
        var world = Setup(3000, 1900);
        Assert(Attack(world) == null, "Do not count troops staying at home", "3000 cannot send 2201");
        world = Setup(3000, 1600);
        Assert(Attack(world)?.TroopsToSend == 1901 && world.Cities[0].Troops == 1099,
            "Increase dispatch for a known target within reserve", $"remaining={world.Cities[0].Troops}");
        world = Setup();
        world.Cities[0].Gold = 99;
        Assert(Attack(world) == null, "Wait for gold", "99 gold");
        world = Setup();
        world.Cities[0].Food = 499;
        Assert(Attack(world) == null, "Wait for supplies", "499 food");
        foreach (var style in new[] { DomesticPolicy.Expansion, DomesticPolicy.Defense })
        {
            world = Setup();
            world.Factions[0].DomesticPolicy = style;
            world.Cities[0].Capture(1, 200, 12);
            Assert(Attack(world) == null, $"Consolidation across new year {style}", "January");
            world = Setup();
            world.Factions[0].DomesticPolicy = style;
            world.Cities[0].Capture(1, 200, 11);
            Assert((Attack(world) != null) == (style == DomesticPolicy.Expansion),
                $"Policy controls consolidation {style}", "two months since capture");
        }
        foreach (var hiddenTroops in new[] { 100, 9000 })
        {
            world = Setup(4000, hiddenTroops, false);
            world.Cities[0].ConnectedCityIds.Add(3);
            world.Cities.Add(TestHelpers.City(3, "Unknown", 2, 0, 0, 1000, [], [1]));
            Assert(Attack(world)?.TargetCityId == 2, "Unknown armies cannot break a tie", $"hidden={hiddenTroops}");
        }
        world = Setup(4000, 1000, false);
        world.Cities[0].ConnectedCityIds.Add(3);
        world.Cities[1].ConnectedCityIds.Add(4);
        world.Cities.Add(TestHelpers.City(3, "Safe", 2, 0, 0, 1000, [], [1]));
        world.Cities.Add(TestHelpers.City(4, "Rear", 2, 0, 0, 1000, [], [2]));
        Assert(Attack(world)?.TargetCityId == 3, "Prefer fewer exposed roads", "two unknown targets");
        world = Setup();
        world.Cities[0].ConnectedCityIds.Add(3);
        world.Cities.Add(TestHelpers.City(3, "Flank", 2, 500, 500, 6000, [], [1]));
        world.UpsertCityIntel(1, 3, 4);
        Assert(Attack(world) == null, "Protect the exposed flank", "6000 troops on a second road");
        world = Setup();
        world.Cities[0].OfficerIds.Add(102);
        world.Factions[0].OfficerIds.Add(102);
        world.Officers.Add(TestHelpers.Officer(102, "Prefect", 1));
        OfficerAppointmentRules.AddAppointment(world.GetOfficer(102)!, OfficerAppointmentRules.Governor);
        Assert(Attack(world)?.OfficerIds.SequenceEqual(new[] { 101 }) == true, "Leave a governor behind", "spare officer available");
        world = Setup(2000, 300);
        world.Cities[0].InfantryTroops = 1900;
        world.Cities[0].EngineerTroops = 100;
        world.Cities[0].SupplyCartCount = 1;
        var supported = Attack(world);
        Assert(supported != null && !supported.BattleSupport.SupplyCart && world.Cities[0].Troops == 1000, "Count support personnel against reserve",
            $"remaining={world.Cities[0].Troops}");
        world = Setup(3000, 800);
        world.Cities[0].InfantryTroops = 150;
        world.Cities[0].SpearmanTroops = 2850;
        Assert(Attack(world)?.TroopsToSend == 1500, "Use the larger troop pool when officers are scarce", "150 infantry and 2850 spearmen");
        foreach (var style in new[] { DomesticPolicy.Expansion, DomesticPolicy.Defense })
        {
            world = Setup();
            world.Factions[0].DomesticPolicy = style;
            world.Cities.Add(TestHelpers.City(3, "Rear", 1, 2000, 2000, 2400, [103], [4]));
            world.Cities.Add(TestHelpers.City(4, "Other front", 1, 2000, 2000, 2400, [104], [3, 5]));
            world.Cities.Add(TestHelpers.City(5, "Far target", 2, 0, 0, 500, [], [4]));
            foreach (var id in new[] { 103, 104 })
            {
                world.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", id - 100));
                world.Factions[0].OfficerIds.Add(id);
            }
            world.PendingCommands.Add(new PendingCommandData { Type = CommandType.Attack, ActorFactionId = 1,
                SourceCityId = 4, TargetCityId = 5 });
            if (style == DomesticPolicy.Expansion)
            {
                world.Cities[0].ConnectedCityIds.Add(5);
                world.Cities[4].ConnectedCityIds.Add(1);
                world.UpsertCityIntel(1, 5, 4);
            }
            var attack = Attack(world);
            Assert(style == DomesticPolicy.Expansion ? attack?.TargetCityId == 2 : attack == null,
                $"Concurrent fronts {style}", "three equipped cities and one committed front");
        }
    }
}
