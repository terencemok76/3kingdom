using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class FactionMissions
{
    internal sealed record Route(string Chapter, int Faction, int Ruler, QuestRules.Task Task,
        RulerStance? Stance = null, int Stage = 0);
    // Zero identifies a newly created ruler, never an unmatched historical successor.
    internal static readonly Route[] Routes =
    {
        new(StoryRules.Proclamation, 1, 142, new("levies", "history", 8, 140, Target: 600, Metric: "troops", Difficulty: 2)),
        new(StoryRules.Proclamation, 2, 127, new("suppress", "history", 12, 220, Target: 1, Metric: "against_yellow", Difficulty: 3)),
        new(StoryRules.Proclamation, 3, 43, new("vanguard", "history", 10, 180, Target: 1, Metric: "victory", Difficulty: 3)),
        new(StoryRules.Proclamation, 4, 66, new("yellow_realm", "history", 12, 200, Target: 1, Metric: "expand", Difficulty: 3)),
        new(StoryRules.Proclamation, 5, 202, new("frontier", "history", 6, 120, Target: 6, Metric: "defense", Difficulty: 2)),
        new(StoryRules.Proclamation, 6, 62, new("muster", "history", 9, 160, Target: 800, Metric: "troops", Difficulty: 2)),
        new(StoryRules.Proclamation, 7, 65, new("remounts", "history", 8, 130, Target: 50, Metric: "horses", Difficulty: 2)),
        new(StoryRules.Proclamation, 8, 75, new("caravan", "history", 6, 120, Target: 5, Metric: "commerce", Difficulty: 2)),
        new(StoryRules.Proclamation, 9, 193, new("harvest", "history", 6, 120, Target: 6, Metric: "farm", Difficulty: 2)),
        new(StoryRules.Proclamation, 10, 195, new("recruit_talent", "history", 9, 150, Target: 1, Metric: "officers", Difficulty: 2)),
        new(StoryRules.Proclamation, 0, 0, new("foothold", "history", 9, 150, Target: 1, Metric: "officers", Difficulty: 2)),
        new(StoryRules.Proclamation, 0, 0, new("han_muster", "history", 8, 120, Target: 500, Metric: "troops", Difficulty: 2), RulerStance.Court, 1),
        new(StoryRules.Proclamation, 0, 0, new("han_victory", "history", 15, 250, Target: 1, Metric: "against_yellow", Difficulty: 3), RulerStance.Court, 2),
        new(StoryRules.Proclamation, 0, 0, new("yellow_grain", "history", 6, 120, Target: 5, Metric: "farm", Difficulty: 2), RulerStance.Yellow, 1),
        new(StoryRules.Proclamation, 0, 0, new("yellow_victory", "history", 15, 250, Target: 1, Metric: "against_court", Difficulty: 3), RulerStance.Yellow, 2),
        new(StoryRules.Proclamation, 0, 0, new("neutral_walls", "history", 6, 100, Target: 5, Metric: "defense", Difficulty: 2), RulerStance.Neutral, 1),
        new(StoryRules.Proclamation, 0, 0, new("neutral_fields", "history", 8, 150, Target: 6, Metric: "farm", Difficulty: 2), RulerStance.Neutral, 2),
        new(StoryRules.Proclamation, 0, 0, new("independent_market", "history", 6, 120, Target: 5, Metric: "commerce", Difficulty: 2), RulerStance.Independent, 1),
        new(StoryRules.Proclamation, 0, 0, new("independent_expand", "history", 12, 210, Target: 1, Metric: "expand", Difficulty: 3), RulerStance.Independent, 2)
    };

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
