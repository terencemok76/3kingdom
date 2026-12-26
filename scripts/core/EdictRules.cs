using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class EdictRules
{
    internal const string Grain = "imperial_grain";
    private static StoryContent.Edicts Policy => StoryContent.Current.Edicts;
    internal static bool IsOrder(string key) => key == Grain || DynamicEdicts.Spec(key) != null ||
        ExpeditionOrders.For(key) is { Resistance: false };
    internal static int PendingCount(WorldState world, int id) =>
        world.ImperialCourt?.Edicts.Count(e => e.FactionId == id && e.Status == EdictStatus.Pending) ?? 0;

    internal static string Message(LocalizationService t, ImperialEdict e) =>
        t.T(e.Status == EdictStatus.Expired && e.PrestigeChange == 0 ? "edict.void" : "edict." + e.Status);

    internal static ImperialEdict? Find(WorldState world, int id, string key = Grain) =>
        world.ImperialCourt?.Edicts.FirstOrDefault(e => e.FactionId == id && e.Id == key);

    internal static bool Eligible(WorldState world, int id) =>
        world.GetFaction(id) is { IsPlayer: true } faction &&
        !(world.StoryId == StoryContent.Current.Scenario && id == StoryContent.Current.Rules.RebelFaction) &&
        !(world.CustomStance is { Choice: RulerStance.Yellow } stance && stance.FactionId == id) &&
        CourtOfficeRules.RewardCity(world, faction) != null;

    // A single introductory order, independent of historical chapter choices.
    internal static bool Issue(WorldState world, int id)
    {
        if (world.StoryId != StoryContent.Current.Scenario || QuestRules.Date(world) < Policy.GrainYear * 12 + Policy.GrainMonth - 1 ||
            Find(world, id) != null || !Eligible(world, id) ||
            world.ImperialCourt!.Edicts.Any(e => e.FactionId == id && DynamicEdicts.Key(e.Id) == DynamicEdicts.Aid &&
                e.Status is EdictStatus.Pending or EdictStatus.Accepted)) return false;
        return IssueOrder(world, id, Grain, 0);
    }

    internal static bool IssueOrder(WorldState world, int id, string key, int cityId, int protector = 0)
    {
        if (!IsOrder(key) || Find(world, id, key) != null || !Eligible(world, id)) return false;
        int now = QuestRules.Date(world);
        int months = world.EdictReplyMonths.TryGetValue(DynamicEdicts.Key(key), out int reply) ? reply : Policy.ReplyMonths;
        world.ImperialCourt!.Edicts.Add(new(key, id, world.GetFaction(id)!.RulerOfficerId, now, now + months)
            { CityId = cityId, ProtectorId = protector });
        return true;
    }

    private static bool ValidTarget(WorldState world, ImperialEdict e)
    {
        if (e.Id == Grain) return true;
        if (DynamicEdicts.Spec(e.Id) != null) return DynamicEdicts.StillNeeded(world, e);
        if (ExpeditionOrders.For(e.Id) is not { Resistance: false } route ||
            world.Mode != CampaignMode.Historical || StoryRules.Find(world, e.FactionId, StoryRules.Expedition) == null ||
            world.GetCity(e.CityId)?.OwnerFactionId != e.FactionId) return false;
        int enemy = RulerStanceRules.Enemy(route.Metric);
        return enemy == 0 || world.Cities.Any(c => c.OwnerFactionId == enemy);
    }

    internal static bool CanReply(WorldState world, ImperialEdict e) =>
        e.Status == EdictStatus.Pending && ReferenceEquals(Find(world, e.FactionId, e.Id), e) && ValidTarget(world, e) &&
        QuestRules.Date(world) >= e.Issued && QuestRules.Date(world) <= e.ReplyBy &&
        Eligible(world, e.FactionId) && world.GetFaction(e.FactionId)!.RulerOfficerId == e.RulerId &&
        !world.Quests.Any(q => q.FactionId == e.FactionId && q.Id == e.Id);

    internal static bool Reply(WorldState world, ImperialEdict e, bool accept)
    {
        if (!CanReply(world, e)) return false;
        if (accept)
        {
            int city = e.CityId > 0 ? e.CityId : CourtOfficeRules.RewardCity(world, world.GetFaction(e.FactionId)!)!.Id;
            QuestRules.StartTask(world, e.FactionId, city, QuestRules.Spec(e.Id)!);
            e.Status = EdictStatus.Accepted;
            ImperialCourtRules.AdjustFavor(world, e.FactionId, Policy.AcceptFavor);
        }
        else Penalize(world, e, EdictStatus.Declined, e.RulerId);
        return true;
    }

    private static void Penalize(WorldState world, ImperialEdict e, EdictStatus status, int ruler)
    {
        e.Status = status;
        e.PrestigeRulerId = ruler;
        e.PrestigeChange = status == EdictStatus.Failed ? Policy.FailedPrestige : Policy.DeclinedPrestige;
        ImperialCourtRules.AdjustFavor(world, e.FactionId, status == EdictStatus.Failed ? Policy.FailedFavor : Policy.DeclinedFavor);
    }

    internal static void CreditGrain(WorldState world, int id, int food)
    {
        if (food <= 0) return;
        if (DynamicEdicts.Delivery(world, id) is { } delivery)
        {
            int amount = Math.Min(food, delivery.Goal - delivery.Current);
            delivery.Current += amount;
            return;
        }
        if (Find(world, id)?.Status != EdictStatus.Accepted) return;
        var quest = world.Quests.FirstOrDefault(q => q.Id == Grain && q.FactionId == id && q.Status == QuestStatus.Active);
        if (quest != null && QuestRules.Date(world) < quest.Deadline)
            quest.Current = Math.Min(quest.Goal, quest.Current + food);
    }

    internal static void Settle(WorldState world)
    {
        if (world.ImperialCourt is not { } court) return;
        foreach (var e in court.Edicts)
        {
            var faction = world.GetFaction(e.FactionId);
            if (e.Status == EdictStatus.Pending)
            {
                if (faction?.RulerOfficerId != e.RulerId || court.Emperor == null || world.GetCity(court.SeatCityId) == null ||
                    !ValidTarget(world, e))
                    e.Status = EdictStatus.Expired;
                else if (QuestRules.Date(world) > e.ReplyBy)
                    Penalize(world, e, EdictStatus.Expired, e.RulerId);
                continue;
            }
            if (e.Status != EdictStatus.Accepted || faction == null) continue;
            var q = world.Quests.FirstOrDefault(q => q.FactionId == e.FactionId && q.Id == e.Id);
            if (q?.Status == QuestStatus.Completed)
            {
                e.Status = EdictStatus.Completed;
                ImperialCourtRules.AdjustFavor(world, e.FactionId, Policy.CompletedFavor);
                var s = court.Standings[e.FactionId];
                court.Standings[e.FactionId] = s with { Merit = (int)Math.Min(int.MaxValue, (long)s.Merit + Policy.CompletedMerit) };
            }
            else if (q?.Status is QuestStatus.Failed or QuestStatus.Expired)
                Penalize(world, e, EdictStatus.Failed, faction.RulerOfficerId);
        }
    }
}
