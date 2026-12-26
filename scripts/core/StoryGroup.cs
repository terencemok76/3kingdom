using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using Definition = ThreeKingdom.Core.StoryEventRules.Definition;

namespace ThreeKingdom.Core;

internal sealed record StoryGroup(string Id = "", int Priority = 0, int MonthlyLimit = 0,
    bool Exclusive = false, int Weight = 0)
{
    internal bool Named => !string.IsNullOrEmpty(Id);
    internal bool Valid() => Id is { Length: <= 32 } && Id.All(c => char.IsLetterOrDigit(c) || c is '_' or '-') &&
        Priority is >= 0 and <= 1000 && MonthlyLimit is >= 0 and <= 100 && Weight is >= 0 and <= 1000 &&
        (Named || MonthlyLimit == 0 && !Exclusive && Weight == 0);

    internal string Describe(bool zh)
    {
        string label = Named ? (zh ? "群組 " : "Group ") + Id + "    " : "";
        label += (zh ? "優先權 " : "Priority ") + Priority;
        if (MonthlyLimit > 0) label += zh ? $"    每月最多 {MonthlyLimit} 件" : $"    Monthly cap {MonthlyLimit}";
        if (Exclusive) label += zh ? "    整局互斥" : "    Exclusive";
        if (Weight > 0) label += zh ? $"    抽選權重 {Weight}" : $"    Weight {Weight}";
        return label;
    }

    internal IEnumerable<Definition> Members(int faction) => StoryEventRules.Events.Where(d =>
        Named && d.Key.FactionId == faction && d.Group?.Id == Id);

    // Derive locks and quota usage from issued records, including refusals and expiry.
    internal (int Limit, int Used, bool Locked, string? Winner) Status(WorldState world, int faction)
    {
        var members = Members(faction).ToDictionary(d => d.Key.EventId, d => d.Group!);
        int limit = members.Values.Where(g => g.MonthlyLimit > 0).Select(g => g.MonthlyLimit).DefaultIfEmpty().Min();
        bool locked = members.Values.Any(g => g.Exclusive);
        var history = world.StoryEvents.Where(e => e.StoryId == world.StoryId && e.FactionId == faction &&
            members.ContainsKey(e.EventId)).ToArray();
        return (limit, history.Count(e => e.Year == world.Year && e.Month == world.Month),
            locked, locked ? history.FirstOrDefault()?.EventId : null);
    }

    internal static void Issue(WorldState world, List<(Definition Definition, StoryEventRecord Entry)> candidates)
    {
        var accepted = new List<(int Priority, int Order, StoryEventRecord Entry)>();
        foreach (var batch in candidates.Select((c, i) => (c.Definition, c.Entry, Order: i))
            .GroupBy(c => (c.Entry.FactionId, c.Definition.Group?.Id)))
        {
            var rule = batch.First().Definition.Group;
            if (rule?.Named != true)
            {
                foreach (var c in batch) accepted.Add((c.Definition.Group?.Priority ?? 0, c.Order, c.Entry));
                continue;
            }
            var (limit, used, locked, winner) = rule.Status(world, batch.Key.FactionId);
            int remaining = limit == 0 ? int.MaxValue : limit - used;
            foreach (var tier in batch.Where(c => winner == null || c.Entry.EventId == winner)
                .GroupBy(c => c.Definition.Group!.Priority).OrderByDescending(t => t.Key))
            {
                if (remaining <= 0) break;
                var pool = tier.ToList();
                bool draw = pool.Any(c => c.Definition.Group!.Weight > 0);
                if (draw) pool = pool.OrderBy(c => c.Entry.EventId, StringComparer.Ordinal).ToList();
                int slot = 0;
                while (remaining > 0 && pool.Count > 0)
                {
                    int index = 0;
                    if (draw && pool.Count > 1)
                    {
                        int total = pool.Sum(c => Math.Max(1, c.Definition.Group!.Weight));
                        int roll = StoryOdds.Roll(world, pool[0].Entry,
                            $"group/{rule.Id}/{QuestRules.Date(world)}/{slot++}", total);
                        while ((roll -= Math.Max(1, pool[index].Definition.Group!.Weight)) > 0) index++;
                    }
                    var pick = pool[index];
                    pool.RemoveAt(index);
                    accepted.Add((tier.Key, pick.Order, pick.Entry));
                    winner ??= pick.Entry.EventId;
                    remaining--;
                    if (locked) { remaining = 0; break; }
                }
            }
            if (locked && winner != null)
                foreach (var d in rule.Members(batch.Key.FactionId))
                    if (d.Key.EventId != winner) world.StoryTimers.Remove(d.Key.EventId);
        }
        foreach (var c in accepted.OrderByDescending(c => c.Priority).ThenBy(c => c.Order))
        {
            world.StoryTimers.Remove(c.Entry.EventId);
            world.StoryEvents.Add(c.Entry);
        }
    }
}
