using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class QuestRules
{
    internal const int TrackLimit = 3;
    internal sealed record Task(string Id, string Category, int Months, int Reward, string? Requires = null,
        int Target = 3, string? Metric = null);
    internal static readonly Task[] Originals =
    {
        new("farm", "realm", 6, 120),
        new("defense", "realm", 6, 120, "farm"),
        new("officers", "officer", 8, 150),
        new("expand", "realm", 12, 200),
        new("victory", "battle", 12, 180),
        new("ye_fields", "history", 3, 80, Metric: "farm"),
        new("luoyang_walls", "history", 3, 80, Metric: "defense")
    };

    internal static Task[] Catalog { get; set; } = Originals;
    internal static int Date(WorldState world) => world.Year * 12 + world.Month - 1;

    internal static void StartTask(WorldState world, int faction, int city, Task task)
    {
        if (world.Quests.Any(q => q.Id == task.Id && q.FactionId == faction)) return;
        var q = new QuestProgress { Id = task.Id, FactionId = faction, CityId = city,
            Status = QuestStatus.Active, Reward = task.Reward, Deadline = Date(world) + task.Months };
        q.Baseline = q.Current = Measure(world, q);
        q.Goal = Math.Min(100, q.Current + task.Target);
        world.Quests.Add(q);
    }
    internal static void Prepare(WorldState world)
    {
        var player = world.Factions.FirstOrDefault(f => f.IsPlayer);
        if (player == null) return;
        int id = player.Id;
        var home = MainCityRules.FindMainCity(world, id);
        if (home == null) return;
        foreach (var task in Catalog)
        {
            if (StoryLinks.Source(task.Id) != null) continue;
            var q = world.Quests.FirstOrDefault(q => q.Id == task.Id && q.FactionId == id);
            if (q == null)
            {
                q = new QuestProgress { Id = task.Id, FactionId = id, Reward = task.Reward };
                world.Quests.Add(q);
            }
            if (q.Status is not (QuestStatus.Available or QuestStatus.Locked)) continue;
            q.CityId = home.Id;
            q.Status = task.Requires == null || world.Quests.Any(p => p.Id == task.Requires &&
                p.FactionId == id && p.Status == QuestStatus.Completed) ? QuestStatus.Available : QuestStatus.Locked;
            q.Baseline = q.Current = Measure(world, q);
            q.Goal = task.Id switch
            {
                "farm" or "defense" => Math.Min(100, q.Current + 5),
                "victory" => 1,
                _ => q.Current + 1
            };
        }
    }

    private static int Measure(WorldState world, QuestProgress q) => (Catalog.FirstOrDefault(t => t.Id == q.Id)?.Metric ?? q.Id) switch
    {
        "farm" => world.GetCity(q.CityId)?.Farm ?? 0,
        "defense" => world.GetCity(q.CityId)?.Defense ?? 0,
        "officers" => world.GetFaction(q.FactionId)?.OfficerIds.Count ?? 0,
        "expand" => world.Cities.Count(c => c.OwnerFactionId == q.FactionId),
        "victory" => q.Status == QuestStatus.Active && world.BattleReports.Any(r => r.Id > q.LastReportId &&
            !r.IncompleteSettlement && BattleReportPlayerRules.IsPlayerInvolved(r, q.FactionId) &&
            BattleReportPlayerRules.DidPlayerWin(r, q.FactionId) == true) ? 1 : 0,
        _ => 0
    };

    internal static QuestStatus Display(WorldState world, QuestProgress q) =>
        q.Status == QuestStatus.Active && q.Deadline - Date(world) <= 1 ? QuestStatus.Urgent : q.Status;

    private static bool Owned(WorldState world, QuestProgress q) => world.Quests.Contains(q) &&
        world.GetFaction(q.FactionId)?.IsPlayer == true;

    internal static bool Accept(WorldState world, QuestProgress q)
    {
        Prepare(world);
        if (!Owned(world, q) || q.Status != QuestStatus.Available ||
            world.GetCity(q.CityId)?.OwnerFactionId != q.FactionId ||
            StoryLinks.Source(q.Id) != null || Catalog.FirstOrDefault(t => t.Id == q.Id) is not { } task) return false;
        q.Status = QuestStatus.Active;
        q.Deadline = Date(world) + task.Months;
        q.LastReportId = world.BattleReports.Select(r => r.Id).DefaultIfEmpty().Max();
        q.Seen = true;
        return true;
    }

    internal static bool ToggleTrack(WorldState world, QuestProgress q)
    {
        if (!Owned(world, q) || q.Status != QuestStatus.Active || (!q.Tracked &&
            world.Quests.Count(p => p.FactionId == q.FactionId && p.Tracked) >= TrackLimit)) return false;
        q.Tracked = !q.Tracked;
        return true;
    }

    internal static void Abandon(WorldState world, QuestProgress q)
    {
        if (!Owned(world, q) || q.Status != QuestStatus.Active) return;
        q.Status = QuestStatus.Abandoned;
        q.Tracked = false;
    }

    internal static void Update(WorldState world, bool settle)
    {
        foreach (var q in world.Quests)
        {
            if (q.Status != QuestStatus.Active) continue;
            var source = StoryLinks.Source(q.Id);
            if (source == null && q.Id.StartsWith("task_custom_", StringComparison.Ordinal))
            {
                q.Status = QuestStatus.Expired;
                q.Tracked = false;
                continue;
            }
            if (source == null && !Owned(world, q)) continue;
            if (source != null && !settle && !Owned(world, q)) continue;
            var city = world.GetCity(q.CityId);
            if (city?.OwnerFactionId != q.FactionId ||
                (source != null && !StoryLinks.StillEligible(world, q, source))) q.Status = QuestStatus.Expired;
            else
            {
                q.Current = Measure(world, q);
                if (!settle) continue;
                if (Date(world) <= q.Deadline && q.Current >= q.Goal)
                {
                    q.Status = QuestStatus.Completed;
                    city.Gold += q.Reward;
                }
                else if (Date(world) >= q.Deadline) q.Status = QuestStatus.Failed;
                else continue;
            }
            q.Tracked = q.Seen = false;
        }
        Prepare(world);
    }
}
