using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// The March chapter is shared. Its assignments are keyed by identity, never by a translated name.
internal static class ExpeditionOrders
{
    internal sealed record Route(int Faction, string Id, string Metric, int Target, int Months,
        RulerStance? Stance = null, StoryEventStatus? Guard = null, bool Resistance = false,
        int Reward = 0, int Difficulty = 4)
    {
        internal QuestRules.Task Task => new(Id, Resistance ? "history" : "court", Months,
            Reward, Target: Target, Metric: Metric, Difficulty: Difficulty);
    }

    internal static readonly Route[] Routes = StoryContent.Current.Edicts.Orders;

    internal static Route? For(string id) => Routes.FirstOrDefault(r => r.Id == id);

    internal static void Collect(WorldState world)
    {
        if (world.Mode != CampaignMode.Historical || world.StoryId != StoryContent.Current.Scenario ||
            world.Factions.FirstOrDefault(f => f.IsPlayer) is not { } player ||
            StoryRules.Find(world, player.Id, StoryRules.Expedition) is not { } chapter ||
            chapter.Year != world.Year || chapter.Month != world.Month ||
            world.GetPendingSuccession(player.Id) != null ||
            MainCityRules.FindMainCity(world, player.Id) is not { } home ||
            world.GetOfficer(player.RulerOfficerId) is not { } ruler || !ruler.IsAliveIn(world.Year) ||
            !player.OfficerIds.Contains(ruler.Id)) return;
        if (world.Quests.Any(q => q.FactionId == player.Id && For(q.Id) != null) ||
            world.ImperialCourt?.Edicts.Any(e => e.FactionId == player.Id && For(e.Id) != null) == true) return;

        Route? route;
        if (ruler.IsCustomRuler)
        {
            if (world.CustomStance is not { } stance || stance.FactionId != player.Id || stance.RulerId != ruler.Id) return;
            route = Routes.SingleOrDefault(r => r.Stance == stance.Choice);
        }
        else
        {
            var guard = StoryEventRules.Events.FirstOrDefault(d => d.Key.EventId == StoryContent.Current.Rules.ExpeditionDecision);
            bool inherits = guard != null && guard.Key.FactionId == player.Id && StoryEventRules.Follows(guard.Key);
            if (!inherits && !FactionMissions.Routes.Any(r => r.Faction == player.Id && r.Ruler == ruler.Id)) return;
            var decision = world.StoryEvents.FirstOrDefault(e => e.StoryId == world.StoryId &&
                e.EventId == StoryContent.Current.Rules.ExpeditionDecision && e.FactionId == player.Id && e.RulerId == ruler.Id &&
                StoryEventRules.RouteChoice(e.ChoiceId) == null && e.OutcomeSuccess != false && e.Year == chapter.Year && e.Month == chapter.Month)?.Status;
            route = Routes.SingleOrDefault(r => r.Faction == player.Id && (r.Guard == null || r.Guard == decision));
        }
        if (route == null) return;
        if (route.Resistance) QuestRules.StartTask(world, player.Id, home.Id, route.Task);
        else
        {
            int target = route.Guard == null ? home.Id : world.StoryEvents.First(e => e.EventId == StoryContent.Current.Rules.ExpeditionDecision &&
                e.StoryId == world.StoryId && e.FactionId == player.Id && e.RulerId == ruler.Id &&
                e.Year == chapter.Year && e.Month == chapter.Month).CityId;
            if (world.GetCity(target)?.OwnerFactionId == player.Id)
                EdictRules.IssueOrder(world, player.Id, route.Id, target);
        }
    }
}
