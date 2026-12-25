using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class OpeningDeployment
{
    private sealed record Plan(string Id, int Faction, int Ruler, int Seat, int First, int Second, int Infantry);
    private static readonly Plan[] Plans =
    {
        new("yellow_turban", 4, 66, 5, 15, 16, 300),
        new("imperial", 2, 127, 10, 9, 10, 400)
    };

    internal static IEnumerable<OpeningDecision> Choices(WorldState world, int factionId)
    {
        var plan = Plans.FirstOrDefault(p => p.Faction == factionId);
        if (plan == null || world.Mode != CampaignMode.Historical || world.StoryId != "yellow_turban_rebellion" ||
            world.Year != 184 || world.Month != 1 ||
            world.OpeningDecisions.Any(d => d.StoryId == world.StoryId && d.EventId == plan.Id) ||
            world.GetFaction(factionId) is not { } faction || faction.RulerOfficerId != plan.Ruler ||
            !faction.OfficerIds.Contains(plan.Ruler) || world.GetOfficer(plan.Ruler) is not { } ruler ||
            !ruler.IsAliveIn(world.Year) || ruler.CityId != plan.Seat ||
            world.GetCity(plan.Seat) is not { } seat || seat.OwnerFactionId != factionId ||
            !seat.OfficerIds.Contains(plan.Ruler)) yield break;

        yield return new(world.StoryId, plan.Id, 1, factionId, plan.Ruler, 0, 0, 0, 0);
        foreach (int target in new[] { plan.First, plan.Second })
        {
            int source = target == plan.Seat ? plan.First : plan.Seat;
            int cost = plan.Infantry / 2;
            if (world.GetCity(source) is not { } from || from.OwnerFactionId != factionId ||
                world.GetCity(target)?.OwnerFactionId != factionId || from.InfantryTroops < plan.Infantry ||
                from.Food < cost) continue;
            yield return new(world.StoryId, plan.Id, 1, factionId, plan.Ruler, source, target, plan.Infantry, cost);
        }
    }

    internal static bool TryApply(WorldState world, OpeningDecision choice)
    {
        if (!Choices(world, choice.FactionId).Contains(choice)) return false;
        if (choice.Infantry > 0)
        {
            var source = world.GetCity(choice.FromCityId)!;
            source.RemoveTroops(TroopType.Infantry, choice.Infantry);
            source.Food -= choice.FoodCost;
            world.GetCity(choice.ToCityId)!.AddTroops(TroopType.Infantry, choice.Infantry);
        }
        world.OpeningDecisions.Add(choice);
        return true;
    }

    internal static void ResolveAi(WorldState world)
    {
        foreach (var plan in Plans)
        {
            if (world.GetFaction(plan.Faction)?.IsPlayer != false) continue;
            // Prefer the more exposed front. Keep the original deployment on a tie.
            int Exposure(int id) => world.GetCity(id)!.ConnectedCityIds.Count(neighbor =>
                world.GetCity(neighbor) is { OwnerFactionId: > 0 } other && other.OwnerFactionId != plan.Faction);
            var choice = Choices(world, plan.Faction).OrderByDescending(d => d.Infantry == 0 ? 0 :
                Exposure(d.ToCityId) - Exposure(d.FromCityId)).FirstOrDefault();
            if (choice != null) TryApply(world, choice);
        }
    }
}
