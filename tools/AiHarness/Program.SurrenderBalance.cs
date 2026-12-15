using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunSurrenderBalanceTests()
    {
        foreach (var actor in new[] { 1, 2 })
        {
            var target = 3 - actor;
            var world = TestHelpers.World(month: 11);
            var home = TestHelpers.City(1, "Home", actor, 1000, 3000, 20000, [101, 102], [2]);
            var border = TestHelpers.City(2, "Border", actor, 1000, 3000, 1500, [103], [1]);
            var capital = TestHelpers.City(3, "Capital", target, 1000, 3000, 1000, [201], [4]);
            var second = TestHelpers.City(4, "Second", target, 1000, 3000, 500, [202], [3]);
            world.Cities.AddRange([home, border, capital, second]);
            foreach (var c in world.Cities)
                foreach (var id in c.OfficerIds) world.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", c.Id));
            world.Factions.Add(TestHelpers.Faction(actor, "Actor", actor == 1, 101, [101, 102, 103]));
            world.Factions.Add(TestHelpers.Faction(target, "Target", false, 201, [201, 202]));
            // Choose a refusal roll independently of the process-specific hash salt.
            world.RandomSeed = Enumerable.Range(1, 1000).First(seed => new Random(HashCode.Combine(seed, 701)).Next(100) >= 90);
            var services = CreateServices(world);
            CommandResult Send(int source = 1, int officer = 102) => services.Resolver.Execute(new CommandRequest
            {
                ActorFactionId = actor, SourceCityId = source, TargetFactionId = target,
                Type = CommandType.Diplomacy, DiplomacyActionType = DiplomacyActionType.Surrender, OfficerIds = [officer]
            });
            var remote = Send();
            Assert(!remote.Success && remote.MessageZhHant.Contains("接壤") && !remote.MessageEn.Contains("1500"),
                "Distant strength alone cannot force surrender or reveal troop counts", remote.MessageEn);
            border.ConnectedCityIds.AddRange([3, 4]);
            capital.ConnectedCityIds.Add(2);
            second.ConnectedCityIds.Add(2);
            Assert(!CommandResolver.IsSurrenderEligible(world, actor, target),
                "Two border links count the same garrison once and equality is insufficient", $"actor={actor}");
            border.InfantryTroops = 2000;
            world.GetOfficer(201)!.Ambition = 86;
            Assert(!CommandResolver.IsSurrenderEligible(world, actor, target), "Ambitious ruler retains two-city protection", $"actor={actor}");
            world.GetOfficer(201)!.Ambition = 50;
            var first = Send();
            var duplicate = Send(2, 103);
            Assert(first.Success && !duplicate.Success && duplicate.MessageZhHant.Contains("已向") && world.PendingCommands.Count == 1,
                "One envoy per faction pair", duplicate.MessageEn);
            if (!first.Success) continue;
            var pending = world.PendingCommands.Single();
            var withdrawn = System.Text.Json.JsonSerializer.Deserialize<WorldState>(System.Text.Json.JsonSerializer.Serialize(world))!;
            withdrawn.GetCity(2)!.InfantryTroops = 1000;
            var cancelled = CreateServices(withdrawn).Resolver.ResolvePendingCommand(withdrawn.PendingCommands.Single());
            Assert(!cancelled.Success && cancelled.MessageZhHant.Contains("接壤"), "Month-end rechecks local pressure", cancelled.MessageEn);
            var refusal = services.Resolver.ResolvePendingCommand(pending);
            world.PendingCommands.Clear();
            Assert(!refusal.Success && refusal.MessageZhHant.Contains("201 年 2 月") && !CommandResolver.IsSurrenderEligible(world, actor, target),
                "November refusal reports February retry", refusal.MessageZhHant);
            var copy = System.Text.Json.JsonSerializer.Deserialize<WorldState>(System.Text.Json.JsonSerializer.Serialize(world))!;
            copy.Year++;
            copy.Month = 1;
            var preview = CreateServices(copy).Resolver.GetSurrenderScheduleBlock(copy, actor, target);
            Assert(preview?.MessageZhHant.Contains("201 年 2 月") == true,
                "Preview supplies the next available month", preview?.MessageZhHant ?? "no block");
            var relation = copy.GetDiplomacyRelation(actor, target)!;
            Assert(!CommandResolver.IsSurrenderEligible(copy, actor, target) &&
                (actor == 1 ? relation.NextSurrenderFromBToA : relation.NextSurrenderFromAToB) == 0,
                "Directional cooldown persists across year and serialization", $"actor={actor}");
            copy.Month++;
            Assert(CommandResolver.IsSurrenderEligible(copy, actor, target) &&
                services.Resolver.GetSurrenderScheduleBlock(copy, actor, target) == null,
                "Surrender available after three months", $"actor={actor}");
            copy.RandomSeed = Enumerable.Range(1, 1000).First(seed => new Random(HashCode.Combine(seed, 701)).Next(100) < 10);
            var retry = CreateServices(copy);
            var scheduled = retry.Resolver.Execute(new CommandRequest
            {
                ActorFactionId = actor, SourceCityId = 1, TargetFactionId = target,
                Type = CommandType.Diplomacy, DiplomacyActionType = DiplomacyActionType.Surrender, OfficerIds = [102]
            });
            Assert(scheduled.Success && retry.Resolver.ResolvePendingCommand(copy.PendingCommands.Single()).Success &&
                copy.GetFaction(target)!.SurrenderedToFactionId == actor && copy.Cities.All(c => c.OwnerFactionId == actor),
                "Eligible retry can still transfer the faction", scheduled.MessageEn);
        }
    }
}
