using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class FactionMissions
{
    internal sealed record Route(string Chapter, int Faction, int Ruler, QuestRules.Task Task,
        RulerStance? Stance = null, int Stage = 0);
    // Zero identifies a newly created ruler, never an unmatched historical successor.
    internal static readonly Route[] Routes = StoryContent.Current.Missions;

    internal static Route? For(string id) => Routes.FirstOrDefault(r => r.Task.Id == id);

    private static bool Matches(WorldState world, int faction, Route route)
    {
        if (world.Mode != CampaignMode.Historical || world.GetFaction(faction) is not { IsPlayer: true } owner ||
            world.GetOfficer(owner.RulerOfficerId) is not { } leader || !leader.IsAliveIn(world.Year) ||
            !owner.OfficerIds.Contains(leader.Id)) return false;
        return route.Faction == 0 ? leader.IsCustomRuler :
            route.Faction == faction && route.Ruler == leader.Id && !leader.IsCustomRuler;
    }

    internal static bool Valid(WorldState world, QuestProgress q, Route route) =>
        Matches(world, q.FactionId, route) && StoryRules.Find(world, q.FactionId, route.Chapter) != null &&
        (route.Stance == null || world.CustomStance is { } decision && decision.Choice == route.Stance &&
            decision.FactionId == q.FactionId && decision.RulerId == q.AssignedRulerId && decision.CityId == q.CityId) &&
        world.GetFaction(q.FactionId)?.RulerOfficerId == q.AssignedRulerId;

    // Trigger on unlock, independently of the UI finishing or skipping a chapter.
    internal static void Collect(WorldState world)
    {
        if (world.Mode != CampaignMode.Historical || world.Factions.FirstOrDefault(f => f.IsPlayer) is not { } player ||
            world.GetPendingSuccession(player.Id) != null || MainCityRules.FindMainCity(world, player.Id) is not { } home) return;
        foreach (var route in Routes)
            if (route.Stance == null && StoryRules.Find(world, player.Id, route.Chapter) is { } p && p.Year == world.Year &&
                p.Month == world.Month && Matches(world, player.Id, route))
                QuestRules.StartTask(world, player.Id, home.Id, route.Task);
    }
}
