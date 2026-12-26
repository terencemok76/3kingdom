using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class RulerStanceRules
{
    internal static FactionMissions.Route Step(RulerStance choice, int stage) =>
        FactionMissions.Routes.Single(r => r.Stance == choice && r.Stage == stage);

    internal static bool Pending(WorldState world, int viewer) =>
        world.CustomStance == null && world.Mode == CampaignMode.Historical &&
        world.StoryId == StoryContent.Current.Scenario &&
        StoryRules.Chapters.Any(c => c.Id == StoryRules.Proclamation && c.Year == world.Year && c.Month == world.Month) &&
        StoryRules.Find(world, viewer, StoryRules.Proclamation)?.Seen == true &&
        world.GetPendingSuccession(viewer) == null && world.GetFaction(viewer) is { IsPlayer: true } player &&
        world.GetOfficer(player.RulerOfficerId) is { IsCustomRuler: true } ruler &&
        player.OfficerIds.Contains(ruler.Id) && ruler.IsAliveIn(world.Year) &&
        MainCityRules.FindMainCity(world, viewer) != null;

    internal static bool Available(WorldState world, RulerStance choice) => choice switch
    {
        RulerStance.Neutral or RulerStance.Independent => true,
        RulerStance.Court or RulerStance.Yellow => world.Cities.Any(c => c.OwnerFactionId == StoryContent.Current.Rules.CourtFaction) &&
            world.Cities.Any(c => c.OwnerFactionId == StoryContent.Current.Rules.RebelFaction),
        _ => false
    };

    internal static bool Choose(WorldState world, int viewer, RulerStance choice)
    {
        if (!Pending(world, viewer) || !Available(world, choice)) return false;
        var home = MainCityRules.FindMainCity(world, viewer)!;
        world.CustomStance = new(choice, viewer, world.GetFaction(viewer)!.RulerOfficerId, home.Id, world.Year, world.Month);
        ImperialCourtRules.AdjustFavor(world, viewer, ImperialCourtRules.StanceFavor(choice));
        if (choice is RulerStance.Court or RulerStance.Yellow)
        {
            int delta = choice == RulerStance.Court ? 10 : -10;
            Adjust(2, delta);
            Adjust(4, -delta);
        }
        QuestRules.StartTask(world, viewer, home.Id, Step(choice, 1).Task);
        return true;

        void Adjust(int faction, int delta)
        {
            var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(world, viewer, faction);
            relation.RelationScore = Math.Clamp(relation.RelationScore + delta, -100, 100);
            relation.LastUpdatedYear = world.Year;
            relation.LastUpdatedMonth = world.Month;
        }
    }

    internal static int Enemy(string? metric) => metric switch
    {
        "against_yellow" => StoryContent.Current.Rules.RebelFaction,
        "against_court" => StoryContent.Current.Rules.CourtFaction,
        _ => 0
    };

    internal static void Advance(WorldState world)
    {
        if (world.CustomStance is not { } decision) return;
        var first = Step(decision.Choice, 1);
        var second = Step(decision.Choice, 2);
        if (world.Quests.Any(q => q.FactionId == decision.FactionId && q.Id == second.Task.Id)) return;
        if (world.Quests.FirstOrDefault(q => q.Id == first.Task.Id && q.FactionId == decision.FactionId)
            is not { Status: QuestStatus.Completed } prior || !FactionMissions.Valid(world, prior, first) ||
            world.GetCity(prior.CityId)?.OwnerFactionId != decision.FactionId) return;
        QuestRules.StartTask(world, decision.FactionId, prior.CityId, second.Task);
    }
}
