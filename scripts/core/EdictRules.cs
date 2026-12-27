using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class EdictRules
{
    internal const string Grain = "imperial_grain";
    private static StoryContent.Edicts Policy => StoryContent.Current.Edicts;
    internal static bool IsOrder(string key) => key == Grain || EdictWorkshop.Custom(key) || DynamicEdicts.Spec(key) != null ||
        ExpeditionOrders.For(key) is { Resistance: false };
    internal static int PendingCount(WorldState world, int id) =>
        world.ImperialCourt?.Edicts.Count(e => e.FactionId == id && e.Status == EdictStatus.Pending) ?? 0;

    internal static string Message(LocalizationService t, ImperialEdict e)
    {
        if (e.Status == EdictStatus.Expired && e.PrestigeRulerId == 0) return t.T("edict.void");
        if (e.Design is not { } d || e.Status == EdictStatus.Pending) return t.T("edict." + e.Status);
        bool zh = t.IsTraditionalChinese;
        if (e.Status == EdictStatus.Accepted) return zh ? $"已奉詔，好感 +{d.AcceptFavor}" : $"Accepted, favor +{d.AcceptFavor}";
        if (e.Status == EdictStatus.Completed) return zh ?
            $"奉詔有功，好感 +{d.CompletedFavor}、功績 +{d.CompletedMerit}、金錢 +{d.Gold}、積分 +{e.ScoreReward}、聲望 +{e.PrestigeReward}" :
            $"Completed, favor +{d.CompletedFavor}, merit +{d.CompletedMerit}, gold +{d.Gold}, score +{e.ScoreReward}, prestige +{e.PrestigeReward}";
        int favor = e.Status == EdictStatus.Failed ? d.FailedFavor : d.DeclinedFavor;
        string state = e.Status switch
        {
            EdictStatus.Declined => zh ? "拒詔" : "Declined",
            EdictStatus.Expired => zh ? "逾期" : "Overdue",
            _ => zh ? "失敗" : "Failed"
        };
        return zh ? $"{state}，好感 {favor}、聲望 {e.PrestigeChange}" : $"{state}, favor {favor}, prestige {e.PrestigeChange}";
    }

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
        if (!StoryExperience.Options(world).Edicts || !IsOrder(key) || Find(world, id, key) != null || !Eligible(world, id)) return false;
        int now = QuestRules.Date(world);
        int months = world.EdictReplyMonths.TryGetValue(DynamicEdicts.Key(key), out int reply) ? reply : Policy.ReplyMonths;
        var design = EdictWorkshop.Find(DynamicEdicts.Key(key));
        if (EdictWorkshop.Custom(key) && design == null) return false;
        var bonus = design == null ? null : StoryContent.Current.Rewards[design.Difficulty - 1];
        months = design?.ReplyMonths ?? months;
        world.ImperialCourt!.Edicts.Add(new(key, id, world.GetFaction(id)!.RulerOfficerId, now, now + months)
            { CityId = cityId, ProtectorId = protector, Design = design, ScoreReward = bonus?.Score, PrestigeReward = bonus?.Prestige });
        return true;
    }

    private static bool ValidTarget(WorldState world, ImperialEdict e)
    {
        if (e.Id == Grain) return true;
        if (EdictWorkshop.Custom(e.Id)) return e.Design != null && world.GetCity(e.CityId)?.OwnerFactionId == e.FactionId;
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
            var task = e.Design is { } d ? EdictWorkshop.Task(d, e.Id) : QuestRules.Spec(e.Id)!;
            QuestRules.StartTask(world, e.FactionId, city, task);
            e.Status = EdictStatus.Accepted;
            ImperialCourtRules.AdjustFavor(world, e.FactionId, e.Design?.AcceptFavor ?? Policy.AcceptFavor);
        }
        else Penalize(world, e, EdictStatus.Declined, e.RulerId);
        return true;
    }

    private static void Penalize(WorldState world, ImperialEdict e, EdictStatus status, int ruler)
    {
        e.Status = status;
        e.PrestigeRulerId = ruler;
        e.PrestigeChange = status == EdictStatus.Failed ? e.Design?.FailedPrestige ?? Policy.FailedPrestige :
            e.Design?.DeclinedPrestige ?? Policy.DeclinedPrestige;
        ImperialCourtRules.AdjustFavor(world, e.FactionId, status == EdictStatus.Failed ?
            e.Design?.FailedFavor ?? Policy.FailedFavor : e.Design?.DeclinedFavor ?? Policy.DeclinedFavor);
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
                ImperialCourtRules.AdjustFavor(world, e.FactionId, e.Design?.CompletedFavor ?? Policy.CompletedFavor);
                var s = ImperialCourtRules.Standing(world, e.FactionId)!;
                int merit = e.Design?.CompletedMerit ?? Policy.CompletedMerit;
                court.Standings[e.FactionId] = s with { Merit = (int)Math.Min(int.MaxValue, (long)s.Merit + merit) };
            }
            else if (q?.Status is QuestStatus.Failed or QuestStatus.Expired)
                Penalize(world, e, EdictStatus.Failed, faction.RulerOfficerId);
        }
    }
}
