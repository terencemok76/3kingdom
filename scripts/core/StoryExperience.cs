using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryExperience
{
    internal static StoryPreferences Options(WorldState w) =>
        w.Mode == CampaignMode.Historical ? w.StoryOptions : StoryPreferences.Full;

    internal static bool Allows(WorldState w, int faction, string id)
    {
        if (w.GetFaction(faction)?.IsPlayer != true) return true;
        var options = Options(w);
        return EdictRules.IsOrder(id) ? options.Edicts :
            FactionMissions.For(id) != null ? options.Missions : options.Requests;
    }

    internal static void Apply(WorldState w, StoryPreferences options)
    {
        if (w.Mode != CampaignMode.Historical || w.Factions.FirstOrDefault(f => f.IsPlayer) is not { } player) return;
        w.StoryOptions = options;
        int now = QuestRules.Date(w);
        foreach (var q in w.Quests.Where(q => q.FactionId == player.Id &&
            q.Status is QuestStatus.Active or QuestStatus.Available or QuestStatus.Locked && !Allows(w, player.Id, q.Id)).ToArray())
        {
            if (StoryLinks.Source(q.Id) is { } source)
            {
                // A story that continues while requests are off cannot also pay a quest reward later.
                if (w.StoryEvents.LastOrDefault(e => e.EventId == source && e.FactionId == player.Id &&
                    e.CityId == q.CityId && e.Status == StoryEventStatus.Accepted) is { } entry &&
                    QuestRules.Spec(q.Id) is { } task)
                    Follow(w, entry, task, q.Goal);
            }
            else if (q.Status == QuestStatus.Active) w.PausedQuests.Add(new(q, now));
            w.Quests.Remove(q);
        }
        if (w.ImperialCourt is { } court)
        {
            if (!options.Edicts)
                foreach (var e in court.Edicts.Where(e => e.FactionId == player.Id &&
                    e.Status is EdictStatus.Pending or EdictStatus.Accepted).ToArray())
                {
                    w.PausedEdicts.Add(new(e, now));
                    court.Edicts.Remove(e);
                }
            else
                foreach (var p in w.PausedEdicts.Where(p => p.Order.FactionId == player.Id).ToArray())
                {
                    court.Edicts.Add(p.Order with { ReplyBy = p.Order.ReplyBy + now - p.Month });
                    w.PausedEdicts.Remove(p);
                }
        }
        foreach (var p in w.PausedQuests.Where(p => p.Quest.FactionId == player.Id && Allows(w, player.Id, p.Quest.Id)).ToArray())
        {
            var q = p.Quest;
            q.Deadline += now - p.Month;
            if (q.LastStabilityMonth > 0) q.LastStabilityMonth += now - p.Month;
            w.Quests.Add(q);
            w.PausedQuests.Remove(p);
        }
        QuestRules.Update(w, false);
    }

    internal static void Automate(WorldState w, int player)
    {
        var options = Options(w);
        if (options.Scenes && options.Decisions || w.GetPendingSuccession(player) != null) return;
        while (StoryRules.Pending(w, player) is { } chapter) StoryRules.Finish(w, player, chapter);
        if (options.Decisions) return;
        if (RulerStanceRules.Pending(w, player)) RulerStanceRules.Choose(w, player, RulerStance.Neutral);
        while (StoryEventRules.Pending(w, player) is { } entry)
        {
            var plan = StoryEventRules.Plan(w, entry, out var route);
            if (!StoryEventRules.Resolve(w, entry, plan.Accept, plan.Choice, conversation: route) &&
                !StoryEventRules.Resolve(w, entry, false)) break;
        }
    }

    internal static void Follow(WorldState w, StoryEventRecord entry, QuestRules.Task task, int? goal = null)
    {
        if (w.GetCity(entry.CityId) is not { } city || task.Metric is not ("farm" or "defense") ||
            Development(w, entry, task.Id) != null) return;
        int baseline = task.Metric == "farm" ? city.Farm : city.Defense;
        w.StoryDevelopments.Add(new(entry.EventId, entry.Occurrence, entry.FactionId, city.Id, task.Id,
            task.Metric, goal ?? Math.Min(100, baseline + task.Target)));
    }

    internal static StoryDevelopment? Development(WorldState w, StoryEventRecord prior, string? link) =>
        w.StoryDevelopments.FirstOrDefault(d => d.Source == prior.EventId && d.Occurrence == prior.Occurrence &&
            d.Faction == prior.FactionId && d.City == prior.CityId && d.Link == link);

    internal static bool Improved(WorldState w, StoryDevelopment d) =>
        d.Outcome ?? (w.GetCity(d.City) is { } city && (d.Metric == "farm" ? city.Farm : city.Defense) >= d.Goal);
}
