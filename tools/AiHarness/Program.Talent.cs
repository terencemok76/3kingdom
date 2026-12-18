using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunTalentTests()
    {
        static WorldState Setup()
        {
            var w = TestHelpers.World(201, 2);
            w.Cities.Add(TestHelpers.City(1, "Seat", 1, 3000, 2500, 3000, [101], []));
            w.Officers.Add(TestHelpers.Officer(101, "Ruler", 1));
            w.Factions.Add(TestHelpers.Faction(1, "AI", false, 101, [101]));
            w.Factions[0].DomesticPolicy = DomesticPolicy.Balanced;
            return w;
        }

        foreach (var civil in new[] { true, false })
        {
            var w = Setup();
            var lord = w.Officers[0];
            lord.Politics = civil ? 45 : 90;
            lord.Leadership = civil ? 90 : 45;
            var scholar = TestHelpers.Officer(201, "Administrator", 1, strength: 45, charm: 70, combat: 45);
            scholar.Politics = 95;
            var general = TestHelpers.Officer(202, "Commander", 1, strength: 94, charm: 70, combat: 94);
            general.Leadership = 94;
            w.Officers.AddRange([scholar, general]);
            var services = CreateServices(w);
            services.Ai.RunSingleCityDecision(1, 1);
            var hire = w.PendingCommands.SingleOrDefault(c => c.Type == CommandType.HireOfficer);
            Assert(hire?.TargetOfficerId == (civil ? 201 : 202), "Recruit to fill the missing specialty", $"civil={civil}, target={hire?.TargetOfficerId}");
            var budget = CityBudget.Calculate(w, w.Cities[0], FactionPolicyRules.Resolve(w, 1));
            Assert(budget.FreeGold == w.Cities[0].Gold - 200 - hire?.GoldToSend, "Set aside pending hire payment", $"free={budget.FreeGold}");
        }

        var world = Setup();
        var svc = CreateServices(world);
        svc.Ai.RunSingleCityDecision(1, 1);
        Assert(world.PendingCommands.Any(c => c.Type == CommandType.Search), "Quarterly search for understaffed city", "one officer");
        svc.Turn.ResolvePendingCommands(svc.Resolver);
        Assert(world.Officers[0].StrategistExperience >= 8, "Search earns normal experience at resolution", "no free progression");

        foreach (var urgent in new[] { false, true })
        {
            world = Setup();
            var city = world.Cities[0];
            city.Defense = urgent ? 20 : 55;
            city.Farm = 1;
            city.DisasterPrevention = 80;
            var expert = world.Officers[0];
            OfficerProgressionRules.AwardInternalAffairsExperience(expert, InternalAffairsJobType.Farm, 180);
            var junior = TestHelpers.Officer(102, "Junior", 1);
            world.Officers.Add(junior);
            world.Factions[0].OfficerIds.Add(102);
            city.OfficerIds.Add(102);
            svc = CreateServices(world);
            svc.Ai.RunSingleCityDecision(1, 1);
            var job = world.InternalAffairsSchedules.FirstOrDefault();
            Assert(job?.JobType == InternalAffairsJobType.Farm && job.OfficerId == (urgent ? 101 : 102),
                "Choose experienced staff during emergencies, train peers otherwise", $"urgent={urgent}, assigned={job?.OfficerId}");
            svc.Resolver.ResolveInternalAffairsSchedules();
            Assert(junior.FarmExperience == (urgent ? 0 : 40), "Civil experience follows work", $"xp={junior.FarmExperience}");
        }
    }
}
