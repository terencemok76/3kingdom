using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class FactionMissions
{
    internal sealed record Route(string Chapter, int Faction, int Ruler, QuestRules.Task Task,
        RulerStance? Stance = null, int Stage = 0, bool FollowRuler = false)
    {
        internal bool Successor => Task.Metric == "stability";
    }
    // Zero identifies a newly created ruler, never an unmatched historical successor.
    internal static Route[] Routes => StoryContent.Current.Missions;

    internal static Route? For(string id) => Routes.FirstOrDefault(r => r.Task.Id == id);

    private static bool Matches(WorldState world, int faction, Route route)
    {
        if (world.Mode != CampaignMode.Historical || world.StoryId != StoryContent.Current.Scenario ||
            world.GetFaction(faction) is not { IsPlayer: true } owner ||
            world.GetOfficer(owner.RulerOfficerId) is not { CaptiveFactionId: <= 0 } leader || !leader.IsAliveIn(world.Year) ||
            !owner.OfficerIds.Contains(leader.Id)) return false;
        if (route.Successor) return true;
        if (route.Faction == 0)
            return leader.IsCustomRuler || route.FollowRuler &&
                (world.GetOfficer(owner.MissionFounderId)?.IsCustomRuler == true || world.CustomStance?.FactionId == faction);
        return route.Faction == faction && (route.FollowRuler || route.Ruler == leader.Id) && !leader.IsCustomRuler;
    }

    internal static bool Valid(WorldState world, QuestProgress q, Route route) =>
        Matches(world, q.FactionId, route) && StoryRules.Find(world, q.FactionId, route.Chapter) != null &&
        (route.Stance == null || world.CustomStance is { } decision && decision.Choice == route.Stance &&
            decision.FactionId == q.FactionId && (route.FollowRuler || decision.RulerId == q.AssignedRulerId) &&
            decision.CityId == q.CityId) &&
        (route.FollowRuler || world.GetFaction(q.FactionId)?.RulerOfficerId == q.AssignedRulerId);

    internal static void OnSuccession(WorldState world, FactionData player, int previous, string cause = "death")
    {
        if (player.IsPlayer && previous > 0 && previous != player.RulerOfficerId)
        {
            player.FormerRulers.Add(previous);
            world.History?.Changes.Add(new(world.Year * 12 + world.Month, previous, player.RulerOfficerId,
                cause, ReignTotals.Capture(world, player), world.BattleReports.Count, world.History.QuickBattles.Count));
        }
        if (!player.IsPlayer || world.Mode != CampaignMode.Historical) return;
        if (player.MissionFounderId == 0) player.MissionFounderId = previous;
        Collect(world);
    }

    internal static void Transfer(WorldState world, QuestProgress q)
    {
        var owner = world.GetFaction(q.FactionId);
        if (owner == null || owner.RulerOfficerId == q.AssignedRulerId) return;
        if (q.OriginalRulerId == 0) q.OriginalRulerId = q.AssignedRulerId;
        q.AssignedRulerId = owner.RulerOfficerId;
        q.HandoverCount++;
        q.Seen = false;
    }

    // Trigger on unlock, independently of the UI finishing or skipping a chapter.
    internal static void Collect(WorldState world)
    {
        if (world.Mode != CampaignMode.Historical || world.Factions.FirstOrDefault(f => f.IsPlayer) is not { } player ||
            world.GetPendingSuccession(player.Id) != null || MainCityRules.FindMainCity(world, player.Id) is not { } home) return;
        if (player.MissionFounderId == 0)
            player.MissionFounderId = Routes.FirstOrDefault(r => r.Faction == player.Id && r.FollowRuler)?.Ruler ??
                (world.CustomStance?.FactionId == player.Id ? world.CustomStance.RulerId : player.RulerOfficerId);
        foreach (var route in Routes)
        {
            if (StoryRules.Find(world, player.Id, route.Chapter) is not { } p || !Matches(world, player.Id, route)) continue;
            var existing = world.Quests.FirstOrDefault(q => q.FactionId == player.Id && q.Id == route.Task.Id);
            if (existing != null)
            {
                if (existing.Status == QuestStatus.Active && route.FollowRuler && Valid(world, existing, route) &&
                    world.GetCity(existing.CityId)?.OwnerFactionId == player.Id) Transfer(world, existing);
                continue;
            }
            if (route.Stance != null) continue;
            if (route.Successor)
            {
                if (player.MissionFounderId <= 0 || player.RulerOfficerId == player.MissionFounderId) continue;
            }
            else if (p.Year != world.Year || p.Month != world.Month) continue;
            QuestRules.StartTask(world, player.Id, home.Id, route.Task);
        }
    }
}
