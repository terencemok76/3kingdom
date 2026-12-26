using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// The March chapter is shared. Its assignments are keyed by identity, never by a translated name.
internal static class ExpeditionOrders
{
    internal sealed record Route(int Faction, string Id, string Metric, int Target, int Months,
        RulerStance? Stance = null, StoryEventStatus? Guard = null, bool Resistance = false)
    {
        internal QuestRules.Task Task => new(Id, Resistance ? "history" : "court", Months,
            Resistance ? 180 : 0, Target: Target, Metric: Metric, Difficulty: Resistance ? 3 : 4);
    }

    internal static readonly Route[] Routes =
    {
        new(1, "order_youzhou", "horses", 40, 8),
        new(2, "order_garrison", "troops", 800, 8, Guard: StoryEventStatus.Accepted),
        new(2, "order_relief", "officers", 1, 8, Guard: StoryEventStatus.Declined),
        new(3, "order_changsha", "troops", 600, 8),
        new(4, "resist_han", "against_court", 1, 12, Resistance: true),
        new(5, "order_bingzhou", "horses", 60, 9),
        new(6, "order_west", "against_yellow", 1, 12),
        new(7, "order_patrol", "victory", 1, 10),
        new(8, "order_liang", "troops", 500, 8),
        new(9, "order_xuzhou", "officers", 1, 8),
        new(10, "order_east", "horses", 30, 7),
        new(0, "order_loyal", "horses", 30, 8, RulerStance.Court),
        new(0, "resist_supply", "troops", 400, 8, RulerStance.Yellow, Resistance: true),
        new(0, "order_neutral", "troops", 300, 6, RulerStance.Neutral),
        new(0, "order_independent", "victory", 1, 10, RulerStance.Independent)
    };

    internal static Route? For(string id) => Routes.FirstOrDefault(r => r.Id == id);

    internal static void Collect(WorldState world)
    {
        if (world.Mode != CampaignMode.Historical || world.StoryId != "yellow_turban_rebellion" ||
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
            if (!FactionMissions.Routes.Any(r => r.Faction == player.Id && r.Ruler == ruler.Id)) return;
            var decision = world.StoryEvents.FirstOrDefault(e => e.StoryId == world.StoryId &&
                e.EventId == "luoyang_guard" && e.FactionId == player.Id && e.RulerId == ruler.Id &&
                e.Year == chapter.Year && e.Month == chapter.Month)?.Status;
            route = Routes.SingleOrDefault(r => r.Faction == player.Id && (r.Guard == null || r.Guard == decision));
        }
        if (route == null) return;
        if (route.Resistance) QuestRules.StartTask(world, player.Id, home.Id, route.Task);
        else
        {
            int target = route.Guard == null ? home.Id : world.StoryEvents.Single(e => e.EventId == "luoyang_guard" &&
                e.StoryId == world.StoryId && e.FactionId == player.Id).CityId;
            if (world.GetCity(target)?.OwnerFactionId == player.Id)
                EdictRules.IssueOrder(world, player.Id, route.Id, target);
        }
    }
}
