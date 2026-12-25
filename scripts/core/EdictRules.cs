using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class EdictRules
{
    internal const string Grain = "imperial_grain";
    internal static QuestRules.Task Spec => QuestRules.Catalog.Single(t => t.Id == Grain);

    internal static string Message(LocalizationService t, ImperialEdict e) =>
        t.T(e.Status == EdictStatus.Expired && e.PrestigeChange == 0 ? "edict.void" : "edict." + e.Status);

    internal static ImperialEdict? Find(WorldState world, int id) =>
        world.ImperialCourt?.Edicts.FirstOrDefault(e => e.FactionId == id && e.Id == Grain);

    private static bool Eligible(WorldState world, int id) =>
        world.GetFaction(id) is { IsPlayer: true } faction &&
        !(world.StoryId == "yellow_turban_rebellion" && id == 4) &&
        !(world.CustomStance is { Choice: RulerStance.Yellow } stance && stance.FactionId == id) &&
        CourtOfficeRules.RewardCity(world, faction) != null;

    // A single introductory order, independent of historical chapter choices.
    internal static bool Issue(WorldState world, int id)
    {
        if (world.StoryId != "yellow_turban_rebellion" || QuestRules.Date(world) < 184 * 12 + 2 ||
            Find(world, id) != null || !Eligible(world, id)) return false;
        int now = QuestRules.Date(world);
        world.ImperialCourt!.Edicts.Add(new(Grain, id, world.GetFaction(id)!.RulerOfficerId, now, now + 1));
        return true;
    }

    internal static bool CanReply(WorldState world, ImperialEdict e) =>
        e.Status == EdictStatus.Pending && ReferenceEquals(Find(world, e.FactionId), e) &&
        QuestRules.Date(world) >= e.Issued && QuestRules.Date(world) <= e.ReplyBy &&
        Eligible(world, e.FactionId) && world.GetFaction(e.FactionId)!.RulerOfficerId == e.RulerId &&
        !world.Quests.Any(q => q.FactionId == e.FactionId && q.Id == e.Id);

    internal static bool Reply(WorldState world, ImperialEdict e, bool accept)
    {
        if (!CanReply(world, e)) return false;
        if (accept)
        {
            var city = CourtOfficeRules.RewardCity(world, world.GetFaction(e.FactionId)!)!;
            QuestRules.StartTask(world, e.FactionId, city.Id, Spec);
            e.Status = EdictStatus.Accepted;
            ImperialCourtRules.AdjustFavor(world, e.FactionId, 2);
        }
        else Penalize(world, e, EdictStatus.Declined, e.RulerId);
        return true;
    }

    private static void Penalize(WorldState world, ImperialEdict e, EdictStatus status, int ruler)
    {
        e.Status = status;
        e.PrestigeRulerId = ruler;
        e.PrestigeChange = status == EdictStatus.Failed ? -3 : -5;
        ImperialCourtRules.AdjustFavor(world, e.FactionId, status == EdictStatus.Failed ? -5 : -10);
    }

    internal static void CreditGrain(WorldState world, int id, int food)
    {
        if (food <= 0 || Find(world, id)?.Status != EdictStatus.Accepted) return;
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
                if (faction?.RulerOfficerId != e.RulerId || court.Emperor == null || world.GetCity(court.SeatCityId) == null)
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
                ImperialCourtRules.AdjustFavor(world, e.FactionId, 10);
                var s = court.Standings[e.FactionId];
                court.Standings[e.FactionId] = s with { Merit = (int)Math.Min(int.MaxValue, (long)s.Merit + 20) };
            }
            else if (q?.Status is QuestStatus.Failed or QuestStatus.Expired)
                Penalize(world, e, EdictStatus.Failed, faction.RulerOfficerId);
        }
    }
}
